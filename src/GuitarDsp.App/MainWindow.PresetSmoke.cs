using System.IO;
using System.Windows;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Storage;
using GuitarDsp.Core.Looping;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace GuitarDsp.App;

public partial class MainWindow
{
    // Explicit opt-in hardware check inside an isolated --smoke-test instance.
    // Every temporary preset is muted; the second renderer also generates zeros.
    internal async Task VerifyPresetAudioForSmokeAsync()
    {
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GUITARDSP_DATA_DIR")) || _engine!=null)
            throw new InvalidOperationException("Preset audio check requires an isolated stopped session.");
        string inputId=Environment.GetEnvironmentVariable("GUITARDSP_TEST_INPUT_ID") ?? WasapiEngine.Devices(DataFlow.Capture).First(d=>d.Name.Contains(Environment.GetEnvironmentVariable("GUITARDSP_TEST_INPUT") ?? "__required__",StringComparison.OrdinalIgnoreCase)).Id;
        string outputId=Environment.GetEnvironmentVariable("GUITARDSP_TEST_OUTPUT_ID") ?? WasapiEngine.Devices(DataFlow.Render).First(d=>d.Name.Contains(Environment.GetEnvironmentVariable("GUITARDSP_TEST_OUTPUT") ?? "__required__",StringComparison.OrdinalIgnoreCase)).Id;
        var oldTone=CurrentTone();var oldPresets=_state.Presets;string? oldName=_activePresetName;var oldSnapshot=_loadedPresetTone;
        var oldInput=InputBox.SelectedItem;var oldOutput=OutputBox.SelectedItem;var oldOutputs=OutputBox.ItemsSource;
        int oldChannel=ChannelBox.SelectedIndex,oldPeriod=BufferBox.SelectedIndex,oldReserve=SafetyBufferBox.SelectedIndex;
        bool oldLive=LiveResponseBox.IsChecked==true;
        var rows=new List<string>();
        bool withLooper=Environment.GetEnvironmentVariable("GUITARDSP_UI_LOOPER_AUDIO")=="1";
        string? oldLoopTestMuted=Environment.GetEnvironmentVariable("GUITARDSP_RECORDER_TEST_MUTED");
        if(withLooper)Environment.SetEnvironmentVariable("GUITARDSP_RECORDER_TEST_MUTED","1");
        void Ensure(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        try {
            InputBox.SelectedItem=InputBox.Items.Cast<DeviceChoice>().Single(d=>d.Id==inputId);
            OutputBox.SelectedItem=OutputBox.Items.Cast<DeviceChoice>().Single(d=>d.Id==outputId);
            ChannelBox.SelectedIndex=0;BufferBox.SelectedIndex=1;SafetyBufferBox.SelectedIndex=1;
            LiveResponseBox.IsChecked=Environment.GetEnvironmentVariable("GUITARDSP_UI_LIVE_RESPONSE")=="1";
            var a=PresetNavigation.Normalize(oldPresets.First(p=>p.Name.StartsWith("PACK 01",StringComparison.Ordinal)).Tone) with{Muted=true};
            var b=PresetNavigation.Normalize(oldPresets.First(p=>p.Name.StartsWith("PACK 03",StringComparison.Ordinal)).Tone) with{Muted=true,
                Pedals=new(Tuning:new(true,Response:DigitalTuningResponse.Fast))};
            b=PresetNavigation.Normalize(b);
            var c=b with{GainDb=b.GainDb==0?3:0,Effects=new(ChorusEnabled:true),Amp=new(BassDb:3)};
            string invalid=Path.Combine(_store.Root,"Models","preset-smoke-invalid.nam");File.WriteAllText(invalid,"{}");
            ReloadLibrary();
            _state.Presets=[new("01 A",a),new("02 B",b),new("03 C",c),new("04 Invalid",a with{Model=Path.GetFileName(invalid)})];ReloadPresets();
            await BeginPresetChange((PresetOption)PresetBox.Items[0]);Ensure(CurrentTone().Muted,"Unmuted test preset");
            using var enumerator=new MMDeviceEnumerator();using var input=enumerator.GetDevice(inputId);using var output=enumerator.GetDevice(outputId);
            using var formatClient=output.CreateAudioClient();
            if(withLooper){
                int loopRate=formatClient.MixFormat.SampleRate,otherRate=loopRate==48000?44100:48000;
                // A stale dropdown must not override the endpoint's current mix format.
                OutputBox.ItemsSource=OutputBox.Items.Cast<DeviceChoice>().Select(d=>d.Id==outputId?d with{SampleRate=otherRate}:d).ToArray();
                OutputBox.SelectedItem=OutputBox.Items.Cast<DeviceChoice>().Single(d=>d.Id==outputId);
                _looper=await Task.Run(()=>new FourTrackLooper(otherRate));await EnsureLoopOutputAsync();
                Ensure(_looper.SampleRate==loopRate && _loopOutput?.SampleRate==loopRate && _looper.State().Tracks.All(t=>t.Frames==0),"Empty session rate mismatch not recovered");
                rows.Add($"LOOPER empty session auto-adapted {otherRate}->{loopRate}; real endpoint rate used despite stale dropdown {((DeviceChoice)OutputBox.SelectedItem).SampleRate}");
                await _loopOutput!.DisposeAsync();_loopOutput=null;
                _looper=await Task.Run(()=>FourTrackLooper.FromSnapshot(new(otherRate,[new([],0),new([],0),new([],0),new(new float[(otherRate/4)*2],otherRate/4)],CycleFrames:otherRate/4)));
                _looper.Play(3);_looper.Render([],[],0);
            }
            var recorder=new WasapiRecorderBuilder().WithDevice(input).WithSharedMode().WithLowLatency().Build();
            var player=new WasapiPlayerBuilder().WithDevice(output).WithSharedMode().WithLowLatency().Build();
            long observedBytes=0;recorder.DataAvailable+=(ReadOnlySpan<byte> data,AudioClientBufferFlags flags,long pos,long qpc)=>Interlocked.Add(ref observedBytes,data.Length);
            try {
                recorder.StartRecording();player.Init(new PresetSmokeSilence(formatClient.MixFormat));player.Play();
                SetBusy(true);await StartMonitorAsync();SetBusy(false);
                if(withLooper){
                    Ensure(_looper!.SampleRate==formatClient.MixFormat.SampleRate && _looper.State().Tracks[3].Frames==formatClient.MixFormat.SampleRate/4 && _looper.State().Tracks[3].Playing && _looper.SourceAvailable,"Saved loop rate mismatch not recovered for capture/playback");
                    rows.Add($"LOOPER nonempty session auto-adapted; preserved fourth track {_looper.State().Tracks[3].Frames} frames, cycle {_looper.State().CycleFrames}, capture ready");
                }
                async Task CheckAudio(string step){
                    long before=Interlocked.Read(ref observedBytes);await Task.Delay(700);
                    Ensure(_engine!=null && _engine.FatalError==null,"Monitor not running after "+step);
                    var s=_engine!.GetStats();Ensure(s.CapturedFrames>0 && s.RenderedFrames>0 && s.OutputPeak==0 && CurrentTone().Muted,"Invalid/missing/mutable test output");
                    Ensure(Interlocked.Read(ref observedBytes)>before,"Second capture stopped across preset switch");
                    rows.Add($"{step}: {CurrentPresetText.Text}; {_monitorReport!.InputSampleRate}->{_monitorReport.SampleRate}->{_monitorReport.OutputSampleRate}; live {LiveResponseBox.IsChecked==true}; pitch samples {s.PitchWindowSamples}; captured {s.CapturedFrames}; rendered {s.RenderedFrames}; output {s.OutputPeak}; empty {s.RenderStarvations}; underflow {s.UnderflowFrames}; dropped {s.DroppedFrames}; second capture bytes {Interlocked.Read(ref observedBytes)}");
                }
                await CheckAudio("start A");var first=_engine;
                if(withLooper){Ensure(_looper!.BeginRecording(0,false),"Looper did not arm");await Task.Delay(700);_looper.EndRecording();await Task.Delay(120);Ensure(_looper.State().Tracks[0].Frames>0,"Looper did not capture wet silence");rows.Add($"LOOPER recorded wet silence: {_looper.State().Tracks[0].Frames} frames; missing {_looper.State().InputMissing}; dropped {_looper.State().InputDropped}");}
                var persistentLoopOutput=_loopOutput;long loopFramesBefore=_loopOutput?.RenderedFrames ?? 0;
                await NavigatePresetAsync(1);Ensure(_engine!=first && CurrentTone()==b,"AMP/IR/profile switch did not restart and apply B");
                if(withLooper)Ensure(_loopOutput==persistentLoopOutput && _loopOutput!.RenderedFrames>loopFramesBefore,"Preset replacement interrupted loop renderer");
                await CheckAudio("A to B restart");var second=_engine;
                if(withLooper){Ensure(_looper!.BeginRecording(1,true),"Second synchronized track did not arm");await Task.Delay(2000);Ensure(!_looper.RecordingRequested && _looper.State().Tracks[1].Frames==_looper.State().CycleFrames,"Synchronized track did not finalize");rows.Add($"LOOPER synchronized second track: {_looper.State().Tracks[1].Frames}; missing {_looper.State().InputMissing}; dropped {_looper.State().InputDropped}");}
                await NavigatePresetAsync(1);Ensure(_engine==second && CurrentTone()==c,"Controls-only preset restarted or missed values");
                await CheckAudio("B to C live controls");
                var beforeBrowse=CurrentTone();var browser=new ToneBrowserWindow("Presets durante monitor",_presetEntries,_activePresetName,ToneItemKind.Preset){Owner=this,Width=700,Height=620};
                try{browser.Show();await browser.ExerciseWhileStreamingForSmokeAsync();}finally{browser.Close();}
                Ensure(_engine==second && CurrentTone()==beforeBrowse,"Browsing changed active audio");await CheckAudio("browse categories and search while running");
                var browsingStats=_engine!.GetStats();Ensure(browsingStats.RenderStarvations==0 && browsingStats.UnderflowFrames==0 && browsingStats.DroppedFrames==0,"Browsing lost audio buffers");
                await NavigatePresetAsync(1);Ensure(_engine!=null && _engine!=second && CurrentTone()==c && _activePresetName=="03 C","Bad NAM failed to restore running C");
                await CheckAudio("invalid NAM rollback to C");
                await BeginPresetChange((PresetOption)PresetBox.Items[0]);Ensure(CurrentTone()==a,"Return to A failed");
                await CheckAudio("return A");
                if(withLooper){long rendered=_loopOutput!.RenderedFrames;var trackFrames=_looper!.State().Tracks[0].Frames;await StopMonitor(false);await Task.Delay(400);Ensure(_loopOutput.RenderedFrames>rendered && _looper.State().Tracks[0].Frames==trackFrames && _looper.State().Tracks[0].Playing,"Loop failed without monitor");rows.Add($"LOOPER renderer persisted across preset reloads and monitor stop: {_loopOutput.RenderedFrames} frames; error {_loopOutput.Error ?? "none"}");}
            } finally {player.Stop();recorder.StopRecording();player.Dispose();recorder.Dispose();}
            rows.Add("PASS muted UI preset restart/live controls/invalid NAM rollback with second shared capture/render; no audio saved.");
        } finally {
            await StopMonitor(false);
            if(withLooper){if(_loopOutput!=null){await _loopOutput.DisposeAsync();_loopOutput=null;}_looper=null;}
            Environment.SetEnvironmentVariable("GUITARDSP_RECORDER_TEST_MUTED",oldLoopTestMuted);
            _state.Presets=oldPresets;ReloadPresets();ApplyTone(oldTone);_activePresetName=oldName;_loadedPresetTone=oldSnapshot;
            InputBox.SelectedItem=oldInput;OutputBox.ItemsSource=oldOutputs;OutputBox.SelectedItem=oldOutput;ChannelBox.SelectedIndex=oldChannel;
            BufferBox.SelectedIndex=oldPeriod;SafetyBufferBox.SelectedIndex=oldReserve;LiveResponseBox.IsChecked=oldLive;Persist();UpdatePresetDisplay();
            string report=Environment.GetEnvironmentVariable("GUITARDSP_UI_PRESET_AUDIO_REPORT") ?? Path.Combine(_store.Root,"preset-audio-smoke.txt");
            File.WriteAllLines(report,rows);
        }
    }
    private sealed class PresetSmokeSilence(WaveFormat format):IWaveProvider
    {
        public WaveFormat WaveFormat=>format;
        public int Read(Span<byte> buffer){buffer.Clear();return buffer.Length;}
    }
}
