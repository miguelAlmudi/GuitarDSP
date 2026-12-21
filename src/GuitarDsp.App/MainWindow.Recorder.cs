using System.IO;
using System.Windows;
using Microsoft.Win32;
using GuitarDsp.Core.Audio;
using GuitarDsp.Core.Looping;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private FourTrackLooper? _looper;
    private LooperOutput? _loopOutput;
    private RecorderWindow? _recorderWindow;
    private bool _recorderBusy;
    private bool _recorderOutputBusy;
    private readonly SemaphoreSlim _recorderOutputGate=new(1,1);
    private Task _recorderFileTask=Task.CompletedTask;
    private readonly long[] _savedLoopRevision=new long[4];
    internal FourTrackLooper? RecorderSession=>_looper;
    internal bool RecorderBusy=>_recorderBusy || _recorderOutputBusy || _closing;
    internal bool RecorderCanCapture=>!_busy && _engine!=null && _monitorReport!=null && _looper?.SourceAvailable==true && MuteBox.IsChecked!=true && !(_tunerActive && TunerMuteBox.IsChecked==true);
    internal string RecorderOutputStatus=>_loopOutput?.Error ?? (_loopOutput==null?"Saída do looper parada":(_loopOutput.LowLatencyActive?"WASAPI compartilhado · período mínimo disponível":"WASAPI compartilhado padrão")+" · saída independente do AMP");
    private bool UnsavedLoops=>_looper?.RecordingRequested==true || _looper?.State().Tracks.Any(t=>t.Frames>0 && t.Revision!=_savedLoopRevision[t.Index])==true;
    private async void OpenRecorder(object sender,RoutedEventArgs e)=>await OpenRecorderAsync();
    private async Task OpenRecorderAsync()
    {
        if(RecorderBusy)return;
        _recorderBusy=true;
        try {
            if(_looper==null){int rate=48000;try{rate=SelectedLoopOutputRate();}catch{/* Keep file controls accessible; report the device error below. */}_looper=await Task.Run(()=>new FourTrackLooper(rate));}
            if(_closing)return;
            if(_recorderWindow==null)_recorderWindow=new RecorderWindow(this){Owner=this,Width=Math.Min(820,SystemParameters.WorkArea.Width-24),Height=Math.Min(790,SystemParameters.WorkArea.Height-24)};
            _recorderWindow.Show();_recorderWindow.Activate();
            // Show before opening WASAPI: a device failure must not hide saved tracks/file controls.
            try{await EnsureLoopOutputAsync();}catch(Exception ex){_recorderWindow.SetMessage("Saída indisponível: "+ex.Message);}
        }catch(Exception ex){ShowError(ex);}finally{_recorderBusy=false;}
    }
    private int SelectedLoopOutputRate()=>LooperOutput.ReadSampleRate((OutputBox.SelectedItem as DeviceChoice)?.Id ?? throw new InvalidOperationException("Selecione a saída dos fones."));
    private async Task EnsureLoopOutputAsync()
    {
        await _recorderOutputGate.WaitAsync();
        try{
            if(_looper==null || _closing)return;
            _recorderOutputBusy=true;AudioPanel.IsEnabled=false;StartButton.IsEnabled=false;_recorderWindow?.Refresh();
            var output=OutputBox.SelectedItem as DeviceChoice ?? throw new InvalidOperationException("Selecione a saída dos fones.");
            int rate=SelectedLoopOutputRate(); // Query the endpoint, not a stale dropdown snapshot.
            if(_loopOutput?.DeviceId==output.Id && _loopOutput.SampleRate==rate && _looper.SampleRate==rate && _loopOutput.Error==null){AttachLooperToMonitor();return;}
            _engine?.SetLooper(null);_looper.SetSourceAvailable(false);
            if(_loopOutput!=null){var previous=_loopOutput;_loopOutput=null;await previous.DisposeAsync();}
            _looper.Render([],[],0); // Finalize recording only after the renderer has stopped.
            if(_looper.SampleRate!=rate){
                var original=_looper;int previousRate=original.SampleRate;
                _recorderWindow?.SetMessage($"Adaptando pistas de {previousRate} para {rate} Hz…");
                var converted=await Task.Run(()=>original.ChangeSampleRate(rate));
                if(_closing)return;
                _looper=converted; // Original audio remains reachable until successful conversion.
                _recorderWindow?.SetMessage($"Sessão adaptada à saída: {previousRate} → {rate} Hz. Pistas e duração preservadas.");
            }
            if(_closing)return;
            _loopOutput=new LooperOutput(_looper,output.Id,Environment.GetEnvironmentVariable("GUITARDSP_RECORDER_TEST_MUTED")=="1");
            AttachLooperToMonitor();
        }catch{
            // A lost endpoint may have stopped rendering while a take was armed.
            // Detach/stop before finalizing so file controls can recover that audio.
            _engine?.SetLooper(null);_looper?.SetSourceAvailable(false);
            if(_loopOutput!=null){var failed=_loopOutput;_loopOutput=null;await failed.DisposeAsync();}
            _looper?.Render([],[],0);
            throw;
        }finally{
            _recorderOutputBusy=false;AudioPanel.IsEnabled=!_busy && _engine==null && !_closing;StartButton.IsEnabled=!_busy && !_closing;
            _recorderOutputGate.Release();
        }
    }
    private void AttachLooperToMonitor()
    {
        bool compatible=_engine!=null && _monitorReport!=null && _looper!=null && _loopOutput!=null && _loopOutput.Error==null &&
            _loopOutput.DeviceId==(OutputBox.SelectedItem as DeviceChoice)?.Id && _monitorReport.OutputSampleRate==_looper.SampleRate && _loopOutput.SampleRate==_looper.SampleRate;
        _looper?.SetSourceAvailable(compatible);_engine?.SetLooper(compatible?_looper:null);
    }
    internal async Task RecorderRecordAsync(int track,bool sync)
    {
        if(RecorderBusy || !RecorderCanCapture || _looper==null)return;
        try{await EnsureLoopOutputAsync();if(!_looper.BeginRecording(track,sync))throw new InvalidOperationException("Finalize a outra gravação ou limpe esta pista antes de gravar novamente.");}
        catch(Exception ex){_recorderWindow?.SetMessage(ex.Message);}
    }
    internal async Task RecorderPlayAsync(int? track=null)
    {
        if(RecorderBusy || _looper==null || _looper.RecordingRequested)return;
        try{await EnsureLoopOutputAsync();if(track.HasValue)_looper.Play(track.Value);else _looper.PlayAll();}
        catch(Exception ex){_recorderWindow?.SetMessage(ex.Message);}
    }
    internal void RecorderStopRecording(){if(!RecorderBusy)_looper?.EndRecording();}
    internal void RecorderStopAll(){if(!RecorderBusy)_looper?.StopAll();}
    internal void RecorderPause(int track){if(!RecorderBusy)_looper?.Pause(track);}
    internal void RecorderClear(int? track)
    {
        if(RecorderBusy || _looper==null)return;
        string text=track.HasValue?$"Apagar o áudio da pista {track.Value+1}?":"Apagar as quatro pistas desta sessão?";
        if(MessageBox.Show(_recorderWindow,text,"Limpar looper",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        if(track.HasValue)_looper.Clear(track.Value);else _looper.ClearAll();
    }
    internal async Task RecorderSaveAsync(int? track,bool mix=false)
    {
        if(RecorderBusy || _looper==null || _looper.RecordingRequested)return;
        var dialog=new SaveFileDialog{Filter=track.HasValue || mix?"Áudio WAV estéreo (*.wav)|*.wav":"Sessão GuitarDSP (*.gdloop)|*.gdloop",FileName=track.HasValue?$"GuitarDSP-pista-{track.Value+1}.wav":mix?"GuitarDSP-base.wav":"GuitarDSP-sessao.gdloop",AddExtension=true,OverwritePrompt=true};
        if(dialog.ShowDialog(_recorderWindow)!=true)return;
        _recorderBusy=true;var session=_looper;var revisions=session.State().Tracks.Select(t=>t.Revision).ToArray();
        try{
            _recorderFileTask=Task.Run(()=>{var snapshot=session.Snapshot();if(track.HasValue)LoopFiles.ExportTrack(dialog.FileName,snapshot,track.Value);else if(mix)LoopFiles.ExportMix(dialog.FileName,snapshot);else LoopFiles.SaveSession(dialog.FileName,snapshot);});
            await _recorderFileTask;
            if(!mix){if(track.HasValue)_savedLoopRevision[track.Value]=revisions[track.Value];else Array.Copy(revisions,_savedLoopRevision,4);}
            _recorderWindow?.SetMessage("Salvo: "+Path.GetFileName(dialog.FileName));
        }catch(Exception ex){_recorderWindow?.SetMessage("Não foi possível salvar: "+ex.Message);}finally{_recorderBusy=false;}
    }
    internal async Task RecorderOpenAsync(bool fresh=false)
    {
        if(RecorderBusy || _looper?.RecordingRequested==true)return;
        if(UnsavedLoops && MessageBox.Show(_recorderWindow,"Há pistas não salvas. Substituir esta sessão?","Looper",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        string? path=null;
        if(!fresh){var dialog=new OpenFileDialog{Filter="Sessão GuitarDSP (*.gdloop)|*.gdloop"};if(dialog.ShowDialog(_recorderWindow)!=true)return;path=dialog.FileName;}
        _recorderBusy=true;
        try {
            int rate=fresh?SelectedLoopOutputRate():48000;
            var loading=Task.Run(()=>path==null?new FourTrackLooper(rate):FourTrackLooper.FromSnapshot(LoopFiles.LoadSession(path)));_recorderFileTask=loading;
            FourTrackLooper replacement=await loading;if(_closing)return;
            await _recorderOutputGate.WaitAsync();
            try{
                if(_closing)return;
                _engine?.SetLooper(null);_looper?.SetSourceAvailable(false);
                if(_loopOutput!=null){await _loopOutput.DisposeAsync();_loopOutput=null;}
                _looper=replacement;Array.Clear(_savedLoopRevision);
                if(path!=null){var states=replacement.State().Tracks;for(int i=0;i<4;i++)_savedLoopRevision[i]=states[i].Revision;}
            }finally{_recorderOutputGate.Release();}
            AttachLooperToMonitor();await EnsureLoopOutputAsync();_recorderWindow?.SetMessage(path==null?"Nova sessão em memória.":"Sessão aberta. Pressione Play.");
        }catch(Exception ex){_recorderWindow?.SetMessage("Não foi possível abrir: "+ex.Message);}finally{_recorderBusy=false;}
    }
    private async Task DisposeRecorderAsync()
    {
        try{await _recorderFileTask;}catch{}
        await _recorderOutputGate.WaitAsync();
        try{
        _looper?.SetSourceAvailable(false);
        if(_loopOutput!=null){await _loopOutput.DisposeAsync();_loopOutput=null;}
        _recorderWindow?.CloseForShutdown();_recorderWindow=null;
        }finally{_recorderOutputGate.Release();}
    }
    internal async Task VerifyRecorderRecoveryForSmokeAsync()
    {
        if(_engine!=null || _looper!=null)throw new InvalidOperationException("Recuperação do recorder exige perfil de teste parado.");
        var choices=OutputBox.ItemsSource;var selected=OutputBox.SelectedItem;
        _looper=FourTrackLooper.FromSnapshot(new(48000,[new(new float[96000],48000),new(new float[96000],48000),new(new float[96000],48000),new([],0)]),1);
        var original=_looper;
        try{
            original.SetSourceAvailable(true);if(!original.BeginRecording(3,false))throw new InvalidOperationException("Não armou captura sintética de teste.");original.Render([],[],0);
            var silence=new float[512];original.PushWet(silence,silence,512,48000);original.Render(new float[512],new float[512],512);
            OutputBox.ItemsSource=new[]{new DeviceChoice("__gdsp_missing_output_for_smoke__","Dispositivo ausente · teste",2,44100)};OutputBox.SelectedIndex=0;
            await OpenRecorderAsync();
            if(_recorderWindow?.IsVisible!=true || _looper!=original || _looper.State().Tracks.Any(t=>t.Frames!=(t.Index==3?512:48000)) || RecorderBusy || _looper.RecordingRequested)
                throw new InvalidOperationException("Falha da saída escondeu o recorder, perdeu pistas ou manteve controles bloqueados.");
            _recorderWindow.VerifyForSmoke();
        }finally{
            _recorderWindow?.CloseForShutdown();_recorderWindow=null;_looper=null;
            OutputBox.ItemsSource=choices;OutputBox.SelectedItem=selected;
        }
    }
    private void VerifyRecorderUiForSmoke()
    {
        if(_looper!=null || _engine!=null)throw new InvalidOperationException("Teste de recorder exige sessão isolada sem áudio.");
        var tone=CurrentTone();var clips=Enumerable.Range(0,4).Select(i=>new LoopClip(Enumerable.Range(0,48000).SelectMany(n=>new[]{(float)(.04*Math.Sin(2*Math.PI*(110+i*55)*n/48000)),(float)(.04*Math.Sin(2*Math.PI*(110+i*55)*n/48000))}).ToArray(),48000)).ToArray();
        _looper=FourTrackLooper.FromSnapshot(new(48000,clips),1);
        try{
            _recorderWindow=new RecorderWindow(this){Owner=this};_recorderWindow.Show();_recorderWindow.UpdateLayout();_recorderWindow.VerifyForSmoke();
            string? preview=Environment.GetEnvironmentVariable("GUITARDSP_RECORDER_PREVIEW");
            if(!string.IsNullOrWhiteSpace(preview)){
                var root=(FrameworkElement)_recorderWindow.Content;var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                var visual=new System.Windows.Media.DrawingVisual();using(var drawing=visual.RenderOpen())drawing.DrawRectangle(new System.Windows.Media.VisualBrush(root),null,new Rect(root.RenderSize));bitmap.Render(visual);
                var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var file=File.Create(preview);encoder.Save(file);
            }
            _recorderWindow.Hide();if(CurrentTone()!=tone || _looper.State().Tracks.Any(t=>t.Frames!=48000))throw new InvalidOperationException("Fechar popup perdeu pistas ou alterou o preset.");
        }finally{_recorderWindow?.CloseForShutdown();_recorderWindow=null;_looper=null;}
    }
}
