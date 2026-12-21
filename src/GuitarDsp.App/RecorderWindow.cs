using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GuitarDsp.Core.Looping;

namespace GuitarDsp.App;

public sealed class RecorderWindow : Window
{
    private readonly MainWindow _host;
    private readonly DispatcherTimer _timer=new(){Interval=TimeSpan.FromMilliseconds(120)};
    private readonly TextBlock _status=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue},_message=new(){TextWrapping=TextWrapping.Wrap,Foreground=Brushes.Goldenrod};
    private readonly CheckBox _sync=new(){Content="Sincronizar novas pistas com a primeira base",IsChecked=true};
    private readonly Slider _master=new(){Minimum=-60,Maximum=6,Value=-6,Width=170,TickFrequency=1};
    private readonly ProgressBar _cycle=new(){Minimum=0,Maximum=1,Height=6,Margin=new Thickness(0,7,0,10)};
    private readonly List<Button> _fileButtons=[];
    private readonly Row[] _rows=new Row[4];private bool _updating,_shutdown;
    private sealed class Row{public required Button Record,Play,Pause,Clear,Export;public required Slider Volume;public required CheckBox Loop,Mute;public required TextBlock Info;public required ProgressBar Progress;}
    public RecorderWindow(MainWindow host)
    {
        _host=host;Title="GuitarDSP · Recorder / Looper de 4 pistas";Width=820;Height=790;MinWidth=520;MinHeight=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=new SolidColorBrush(Color.FromRgb(20,24,29));Foreground=Brushes.WhiteSmoke;FontFamily=new FontFamily("Segoe UI");FontSize=13;
        var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=Background};Content=scroll;
        var root=new StackPanel{Margin=new Thickness(16),Background=Background};scroll.Content=root;
        root.Children.Add(new TextBlock{Text="RECORDER / LOOPER",FontSize=23,FontWeight=FontWeights.Bold});
        root.Children.Add(new TextBlock{Text="Grave o timbre atual, deixe a base tocando e troque o preset para solar por cima. Cada pista guarda seu áudio WET.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSteelBlue,Margin=new Thickness(0,4,0,10)});
        var transport=new WrapPanel();root.Children.Add(transport);
        Button Add(WrapPanel panel,string label,RoutedEventHandler click){var b=new Button{Content=label,Margin=new Thickness(0,0,7,7),Padding=new Thickness(10,7,10,7)};b.Click+=click;panel.Children.Add(b);return b;}
        Add(transport,"▶ Tocar todas",async(_,_)=>await _host.RecorderPlayAsync());Add(transport,"■ Parar todas",(_,_)=>_host.RecorderStopAll());
        _fileButtons.Add(Add(transport,"Salvar sessão…",async(_,_)=>await _host.RecorderSaveAsync(null)));
        _fileButtons.Add(Add(transport,"Abrir sessão…",async(_,_)=>await _host.RecorderOpenAsync()));
        _fileButtons.Add(Add(transport,"Nova sessão",async(_,_)=>await _host.RecorderOpenAsync(true)));
        _fileButtons.Add(Add(transport,"Exportar mix WAV…",async(_,_)=>await _host.RecorderSaveAsync(null,true)));
        root.Children.Add(_sync);root.Children.Add(_cycle);
        for(int i=0;i<4;i++){
            int index=i;var panel=new StackPanel{Margin=new Thickness(10)};
            var border=new Border{Background=new SolidColorBrush(Color.FromRgb(34,42,50)),BorderBrush=new SolidColorBrush(Color.FromRgb(63,76,89)),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(8),Margin=new Thickness(0,0,0,10),Child=panel};root.Children.Add(border);
            var heading=new DockPanel();var info=new TextBlock{Text="Vazia",Foreground=Brushes.LightSteelBlue,HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(info,Dock.Right);heading.Children.Add(info);heading.Children.Add(new TextBlock{Text=$"PISTA {i+1}",FontWeight=FontWeights.Bold,Foreground=new SolidColorBrush(new[]{Color.FromRgb(110,205,189),Color.FromRgb(239,179,91),Color.FromRgb(188,151,231),Color.FromRgb(122,175,231)}[i])});panel.Children.Add(heading);
            var buttons=new WrapPanel{Margin=new Thickness(0,8,0,0)};panel.Children.Add(buttons);
            var record=Add(buttons,"● Gravar",async(_,_)=>{if(_host.RecorderSession?.RecordingRequested==true && _host.RecorderSession.State().RecordingTrack==index)_host.RecorderStopRecording();else await _host.RecorderRecordAsync(index,_sync.IsChecked==true);});
            var play=Add(buttons,"▶ Play",async(_,_)=>await _host.RecorderPlayAsync(index));var pause=Add(buttons,"Ⅱ Pausar",(_,_)=>_host.RecorderPause(index));var clear=Add(buttons,"Limpar",(_,_)=>_host.RecorderClear(index));var export=Add(buttons,"WAV…",async(_,_)=>await _host.RecorderSaveAsync(index));
            var controls=new WrapPanel();panel.Children.Add(controls);var loop=new CheckBox{Content="Loop",IsChecked=true,Margin=new Thickness(0,0,10,0)};var mute=new CheckBox{Content="Mudo",Margin=new Thickness(0,0,10,0)};
            var volume=new Slider{Minimum=-60,Maximum=6,Value=-6,Width=165,TickFrequency=1,Margin=new Thickness(0)};
            controls.Children.Add(loop);controls.Children.Add(mute);controls.Children.Add(new TextBlock{Text="Volume",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,6,0)});controls.Children.Add(volume);
            loop.Checked+=(_,_)=>{if(!_updating)_host.RecorderSession?.SetLoop(index,true);};loop.Unchecked+=(_,_)=>{if(!_updating)_host.RecorderSession?.SetLoop(index,false);};
            mute.Checked+=(_,_)=>{if(!_updating)_host.RecorderSession?.SetMuted(index,true);};mute.Unchecked+=(_,_)=>{if(!_updating)_host.RecorderSession?.SetMuted(index,false);};
            volume.ValueChanged+=(_,_)=>{if(!_updating)_host.RecorderSession?.SetVolume(index,(float)volume.Value);};
            var progress=new ProgressBar{Minimum=0,Maximum=1,Height=4,Margin=new Thickness(0,6,0,0)};panel.Children.Add(progress);
            _rows[i]=new(){Record=record,Play=play,Pause=pause,Clear=clear,Export=export,Volume=volume,Loop=loop,Mute=mute,Info=info,Progress=progress};
        }
        var masterRow=new WrapPanel();masterRow.Children.Add(new TextBlock{Text="Volume do looper",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});masterRow.Children.Add(_master);root.Children.Add(masterRow);
        _master.ValueChanged+=(_,_)=>{if(!_updating && _host.RecorderSession is {} session)session.MasterDb=(float)_master.Value;};
        root.Children.Add(_status);root.Children.Add(_message);
        root.Children.Add(new TextBlock{Text="Até 60 s por pista, em memória. Salvar sessão mantém as quatro pistas separadas; exportar mix gera uma passagem da base. Fechar esta janela mantém os loops tocando. A guitarra e o looper têm volumes separados.",TextWrapping=TextWrapping.Wrap,Foreground=Brushes.LightSlateGray,FontSize=11,Margin=new Thickness(0,8,0,0)});
        _timer.Tick+=(_,_)=>Refresh();IsVisibleChanged+=(_,_)=>{if(IsVisible){_timer.Start();Refresh();}else _timer.Stop();};Closing+=HideOnClose;
    }
    private void HideOnClose(object? sender,CancelEventArgs e){if(!_shutdown){e.Cancel=true;Hide();}}
    internal void CloseForShutdown(){_shutdown=true;_timer.Stop();Close();}
    internal void SetMessage(string text)=>_message.Text=text;
    internal void VerifyForSmoke()
    {
        Refresh();if(_rows.Length!=4 || _rows.Any(r=>r.Record.IsEnabled) || _rows.Any(r=>!r.Play.IsEnabled || !r.Export.IsEnabled))throw new InvalidOperationException("Pistas, exportação ou bloqueio de captura incorretos.");
        _rows[0].Volume.Value=-12;_rows[0].Mute.IsChecked=true;_rows[0].Loop.IsChecked=false;
        var state=_host.RecorderSession!.State();if(state.Tracks[0].VolumeDb!=-12 || !state.Tracks[0].Muted || state.Tracks[0].Loop)throw new InvalidOperationException("Controles de pista não chegaram ao looper.");
        Width=540;Height=620;UpdateLayout();var scroll=(ScrollViewer)Content;if(scroll.ExtentWidth>scroll.ViewportWidth+1)throw new InvalidOperationException("Recorder com rolagem horizontal.");
        Width=820;Height=790;UpdateLayout();SetMessage("Prévia com quatro pistas sintéticas de teste · sem saída de áudio.");
    }
    internal void Refresh()
    {
        var session=_host.RecorderSession;if(session==null)return;var state=session.State();bool busy=_host.RecorderBusy,recording=session.RecordingRequested;
        _updating=true;
        try{
            for(int i=0;i<4;i++){
                var data=state.Tracks[i];var row=_rows[i];bool thisRecord=recording && state.RecordingTrack==i;
                row.Record.Content=thisRecord?"■ Finalizar":"● Gravar";row.Record.Background=thisRecord?Brushes.Firebrick:new SolidColorBrush(Color.FromRgb(51,57,64));
                row.Record.IsEnabled=!busy && (thisRecord || !recording && data.Frames==0 && _host.RecorderCanCapture);
                row.Play.IsEnabled=row.Pause.IsEnabled=!busy && data.Frames>0;row.Clear.IsEnabled=!busy && (data.Frames>0 || thisRecord);row.Export.IsEnabled=!busy && !recording && data.Frames>0;
                row.Volume.IsEnabled=row.Mute.IsEnabled=row.Loop.IsEnabled=!busy;row.Volume.Value=data.VolumeDb;row.Volume.ToolTip=$"{data.VolumeDb:0.0} dB";row.Mute.IsChecked=data.Muted;row.Loop.IsChecked=data.Loop;
                row.Info.Text=thisRecord?(state.Waiting?"AGUARDANDO CICLO / ÁUDIO":$"GRAVANDO · {data.RecordedFrames/(double)state.SampleRate:0.0} s"):
                    data.Frames==0?"Vazia":$"{(data.Playing?"TOCANDO":"PRONTA")} · {data.Frames/(double)state.SampleRate:0.00} s";
                row.Progress.Value=thisRecord?(double)data.RecordedFrames/(state.CycleFrames>0?state.CycleFrames:session.CapacityFrames):data.Playing && data.Frames>0?(double)(state.Position%data.Frames)/data.Frames:0;
            }
            foreach(var b in _fileButtons)b.IsEnabled=!busy && !recording;
            _master.IsEnabled=_sync.IsEnabled=!busy;_master.Value=session.MasterDb;_master.ToolTip=$"{session.MasterDb:0.0} dB";
            _cycle.Value=state.CycleFrames>0?(double)(state.Position%state.CycleFrames)/state.CycleFrames:0;
            _status.Text=$"{state.SampleRate} Hz · ciclo {(double)state.CycleFrames/state.SampleRate:0.00} s · {_host.RecorderOutputStatus}\n"+
                (state.SourceAvailable?(_host.RecorderCanCapture?"Entrada: guitarra WET disponível":"Captura bloqueada: confira MUDO, afinador ou preparação do monitor."):"Inicie o monitor na mesma taxa para gravar; pistas prontas podem tocar sem ele.")+ $" · faltas de captura {state.InputMissing} · descartes {state.InputDropped} · limite de mix {state.Clipped}";
        }finally{_updating=false;}
    }
}
