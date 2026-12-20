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
    private Task _recorderFileTask=Task.CompletedTask;
    private readonly long[] _savedLoopRevision=new long[4];
    internal FourTrackLooper? RecorderSession=>_looper;
    internal bool RecorderBusy=>_recorderBusy || _closing;
    internal bool RecorderCanCapture=>!_busy && _engine!=null && _monitorReport!=null && _looper?.SourceAvailable==true && MuteBox.IsChecked!=true && !(_tunerActive && TunerMuteBox.IsChecked==true);
    internal string RecorderOutputStatus=>_loopOutput?.Error ?? (_loopOutput==null?"Saída do looper parada":(_loopOutput.LowLatencyActive?"WASAPI compartilhado · período mínimo disponível":"WASAPI compartilhado padrão")+" · saída independente do AMP");
    private bool UnsavedLoops=>_looper?.RecordingRequested==true || _looper?.State().Tracks.Any(t=>t.Frames>0 && t.Revision!=_savedLoopRevision[t.Index])==true;
    private async void OpenRecorder(object sender,RoutedEventArgs e)
    {
        if(_closing || _recorderBusy)return;
        _recorderBusy=true;
        try {
            if(_looper==null){int rate=(OutputBox.SelectedItem as DeviceChoice)?.SampleRate ?? 48000;StatusText.Text="Preparando quatro pistas do looper…";_looper=await Task.Run(()=>new FourTrackLooper(rate));}
            if(_closing)return;
            await EnsureLoopOutputAsync();AttachLooperToMonitor();
            if(_recorderWindow==null)_recorderWindow=new RecorderWindow(this){Owner=this,Width=Math.Min(820,SystemParameters.WorkArea.Width-24),Height=Math.Min(790,SystemParameters.WorkArea.Height-24)};
            _recorderWindow.Show();_recorderWindow.Activate();
        }catch(Exception ex){ShowError(ex);}finally{_recorderBusy=false;}
    }
    private async Task EnsureLoopOutputAsync()
    {
        if(_looper==null)return;
        var output=OutputBox.SelectedItem as DeviceChoice ?? throw new InvalidOperationException("Selecione a saída dos fones.");
        if(_loopOutput?.DeviceId==output.Id && _loopOutput.Error==null)return;
        if(_loopOutput!=null){_engine?.SetLooper(null);_looper.SetSourceAvailable(false);await _loopOutput.DisposeAsync();_loopOutput=null;_looper.Render([],[],0);}
        if(_looper.SampleRate!=output.SampleRate)throw new InvalidOperationException($"A sessão do looper está em {_looper.SampleRate} Hz. Use uma saída nessa taxa ou salve a sessão e inicie uma nova para a outra taxa.");
        _loopOutput=new LooperOutput(_looper,output.Id,Environment.GetEnvironmentVariable("GUITARDSP_RECORDER_TEST_MUTED")=="1");
        AttachLooperToMonitor();
    }
    private void AttachLooperToMonitor()
    {
        bool compatible=_engine!=null && _monitorReport!=null && _looper!=null && _monitorReport.OutputSampleRate==_looper.SampleRate;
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
    internal void RecorderStopRecording()=>_looper?.EndRecording();
    internal void RecorderStopAll()=>_looper?.StopAll();
    internal void RecorderPause(int track)=>_looper?.Pause(track);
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
            int rate=(OutputBox.SelectedItem as DeviceChoice)?.SampleRate ?? 48000;
            var loading=Task.Run(()=>path==null?new FourTrackLooper(rate):FourTrackLooper.FromSnapshot(LoopFiles.LoadSession(path)));_recorderFileTask=loading;
            FourTrackLooper replacement=await loading;if(_closing)return;
            _engine?.SetLooper(null);_looper?.SetSourceAvailable(false);
            if(_loopOutput!=null){await _loopOutput.DisposeAsync();_loopOutput=null;}
            _looper=replacement;Array.Clear(_savedLoopRevision);
            if(path!=null){var states=replacement.State().Tracks;for(int i=0;i<4;i++)_savedLoopRevision[i]=states[i].Revision;}
            AttachLooperToMonitor();await EnsureLoopOutputAsync();_recorderWindow?.SetMessage(path==null?"Nova sessão em memória.":"Sessão aberta. Pressione Play.");
        }catch(Exception ex){_recorderWindow?.SetMessage("Não foi possível abrir: "+ex.Message);}finally{_recorderBusy=false;}
    }
    private async Task DisposeRecorderAsync()
    {
        try{await _recorderFileTask;}catch{}
        _looper?.SetSourceAvailable(false);
        if(_loopOutput!=null){await _loopOutput.DisposeAsync();_loopOutput=null;}
        _recorderWindow?.CloseForShutdown();_recorderWindow=null;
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
