using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarDsp.Core.Dsp;
using GuitarDsp.Core.Tuning;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private bool _dropKeyHeld,_dropMouseHeld,_dropLatched,_updatingDigitalTuning;
    private bool DropPressed=>DropEnabled.IsChecked==true && (_dropMouseHeld || _levels[2]>0 || (DropToggleBox.IsChecked==true?_dropLatched:_dropKeyHeld));
    private PitchSettings CurrentDrop()=>new(DropEnabled.IsChecked==true,(float)DropTarget.Value,(float)DropRise.Value,(float)DropFall.Value,(float)DropMix.Value/100);
    private DigitalTuningSettings CurrentDigitalTuning()=>new(DigitalTuningEnabled.IsChecked==true,
        (DigitalSourceBox.SelectedItem as TuningPreset)?.Id ?? "standard",(DigitalTargetBox.SelectedItem as TuningPreset)?.Id ?? "standard",
        DigitalResponseBox.SelectedIndex==1?DigitalTuningResponse.Fast:DigitalTuningResponse.Quality);
    private void ApplyDrop(PitchSettings? settings)
    {
        ResetDropGesture();var p=settings ?? PitchSettings.DropDefault;
        DropEnabled.IsChecked=p.Enabled;DropTarget.Value=p.Semitones;DropRise.Value=p.RiseMs;DropFall.Value=p.FallMs;DropMix.Value=p.Mix*100;
    }
    private void ApplyDigitalTuning(DigitalTuningSettings? settings)
    {
        var t=settings ?? DigitalTuningSettings.Default;t.Validate();_updatingDigitalTuning=true;
        try {
            DigitalSourceBox.ItemsSource=DigitalTuningCatalog.Sources;
            DigitalSourceBox.SelectedItem=TuningCatalog.Get(t.SourceId);
            RefreshDigitalTargets(t.TargetId);DigitalResponseBox.SelectedIndex=t.Response==DigitalTuningResponse.Fast?1:0;DigitalTuningEnabled.IsChecked=t.Enabled;
        } finally {_updatingDigitalTuning=false;}
    }
    private void RefreshDigitalTargets(string? target)
    {
        if(DigitalSourceBox.SelectedItem is not TuningPreset source)return;
        var targets=DigitalTuningCatalog.Sources.Where(t=>DigitalTuningCatalog.TryInterval(source,t,out _)).ToArray();
        DigitalTargetBox.ItemsSource=targets;
        DigitalTargetBox.SelectedItem=targets.FirstOrDefault(t=>t.Id==target) ?? source;
    }
    private void DigitalSourceChanged(object sender,SelectionChangedEventArgs e)
    {
        if(_updatingDigitalTuning)return;
        _updatingDigitalTuning=true;
        try { RefreshDigitalTargets((DigitalTargetBox.SelectedItem as TuningPreset)?.Id); }
        finally {_updatingDigitalTuning=false;}
        UpdateControls();
    }
    private void UpdateDropLabels()
    {
        if(DropEnabled.IsChecked!=true)ResetDropGesture(false);
        bool enabled=!_busy && DropEnabled.IsChecked==true;
        DropTarget.IsEnabled=DropRise.IsEnabled=DropFall.IsEnabled=DropMix.IsEnabled=DropHoldButton.IsEnabled=enabled;
        DropHoldButton.Content=DropToggleBox.IsChecked==true?"ALTERNAR":"SEGURAR";
        DropLed.Opacity=DropPressed?1:.18;DropLedGlow.Opacity=DropPressed?.85:0;
        DropLed.ToolTip=DropPressed?"Pitch drop acionado":"Pitch drop em repouso";
        DropStateText.Text=DropEnabled.IsChecked!=true?"BYPASS":DropPressed?DropTarget.Value.ToString("+0;-0;0")+" st":"PRONTO";
        DigitalSourceBox.IsEnabled=DigitalTargetBox.IsEnabled=!_busy;
        bool live=LiveResponseBox.IsChecked==true;
        DigitalResponseBox.IsEnabled=!_busy && _engine==null && !live;
        DigitalResponseBox.ToolTip=live?"Resposta ao vivo está selecionada no painel de áudio. A preferência do preset foi preservada.":"Perfil do preset; pare o monitor para mudar.";
        if(!_updatingDigitalTuning) {
            var t=CurrentDigitalTuning();
            double delay=1000.0*PitchRack.ReportedBufferingSamples(_monitorReport?.SampleRate ?? 48000,true,t.Response==DigitalTuningResponse.Fast,live)/(_monitorReport?.SampleRate ?? 48000);
            DigitalTuningHint.Text=(t.Enabled?"ATIVO":"BYPASS")+$" · {t.Semitones:+0;-0;0} st · {(live?"AO VIVO · EXP":t.Response==DigitalTuningResponse.Fast?"RÁPIDA · EXP":"QUALIDADE")} · {delay:0.0} ms de referência.";
        }
    }
    private void DropKeyChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_loaded || _updatingPedalKeys)return;
        ResetPitchGesture();ResetWahGesture();ResetDropGesture();RefreshPedalKeyChoices();UpdateControls();
    }
    private void DropKeyModeChanged(object sender,RoutedEventArgs e){if(!_loaded || _updatingPedalKeys)return;ResetDropGesture();UpdateControls();}
    internal bool HandleDropKey(Key key,bool down,bool repeat,bool editing,ModifierKeys modifiers,bool foreground)
    {
        if(KeyId(key)!=CurrentPedalKeys().EffectiveDropKey)return false;
        if(!down){if(!_dropKeyHeld)return false;_dropKeyHeld=false;UpdateControls();return true;}
        if(_dropKeyHeld)return true;
        if(repeat || !foreground || editing || !ModifiersAllowed(key,modifiers) || _busy || _closing || DropEnabled.IsChecked!=true)return false;
        _dropKeyHeld=true;if(DropToggleBox.IsChecked==true)_dropLatched=!_dropLatched;
        UpdateControls();return true;
    }
    private void DropMouseDown(object sender,MouseButtonEventArgs e)
    {
        if(_busy || DropEnabled.IsChecked!=true)return;
        if(DropToggleBox.IsChecked==true)_dropLatched=!_dropLatched;else _dropMouseHeld=true;
        DropHoldButton.CaptureMouse();e.Handled=true;UpdateControls();
    }
    private void DropMouseUp(object sender,MouseButtonEventArgs e){_dropMouseHeld=false;DropHoldButton.ReleaseMouseCapture();e.Handled=true;UpdateControls();}
    private void DropMouseLost(object sender,MouseEventArgs e){_dropMouseHeld=false;UpdateControls();}
    private void ResetDropGesture(bool notify=true)
    {
        _levels[2]=0;
        _dropKeyHeld=_dropMouseHeld=_dropLatched=false;
        if(DropHoldButton?.IsMouseCaptured==true)DropHoldButton.ReleaseMouseCapture();
        if(notify && _loaded && !_applyingTone){_engine?.SetControls(MonitorControls());UpdateDropLabels();}
    }
    private void VerifyDropUiForSmoke()
    {
        var original=CurrentTone();var keys=CurrentPedalKeys();
        void Ensure(bool ok,string why){if(!ok)throw new InvalidOperationException(why);
            if((DropLed.Opacity==1)!=DropPressed || (DropLedGlow.Opacity>0)!=DropPressed)throw new InvalidOperationException("LED drop divergente.");}
        void Send(Key key,bool down){var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,key){RoutedEvent=down?Keyboard.PreviewKeyDownEvent:Keyboard.PreviewKeyUpEvent};StartButton.RaiseEvent(e);Ensure(e.Handled,"Atalho não consumido.");}
        ApplyPedalKeys(new("Space",false,"W",false,"D",false));
        PitchEnabled.IsChecked=DropEnabled.IsChecked=WahEnabled.IsChecked=true;Activate();StartButton.Focus();
        Send(Key.Space,true);Send(Key.D,true);Send(Key.W,true);
        Ensure(MonitorControls().PitchActive && MonitorControls().DropActive && MonitorControls().WahActive,"Três atalhos não independentes.");
        Send(Key.D,false);Ensure(!DropPressed && PitchPressed && WahPressed,"Soltar drop afetou outro pedal.");
        PitchWindowDeactivated(this,EventArgs.Empty);Ensure(!DropPressed && !PitchPressed && !WahPressed,"Troca de janela deixou gesto preso.");
        foreach(var guard in new[]{(true,ModifierKeys.None,true),(false,ModifierKeys.Control,true),(false,ModifierKeys.None,false)})
            Ensure(!HandleDropKey(Key.D,true,false,guard.Item1,guard.Item2,guard.Item3) && !DropPressed,"Drop capturou editor/modificador/segundo plano.");
        Send(Key.D,true);Ensure(HandleDropKey(Key.D,true,true,false,ModifierKeys.None,true),"Repetição drop falhou.");
        Ensure(HandleDropKey(Key.D,false,false,true,ModifierKeys.None,true) && !DropPressed,"Soltar em editor deixou drop preso.");
        DropToggleBox.IsChecked=true;Send(Key.D,true);Send(Key.D,false);Ensure(DropPressed,"Alternar drop não sustentou.");
        Send(Key.D,true);Send(Key.D,false);Ensure(!DropPressed,"Segundo toque não desligou drop.");
        DropToggleBox.IsChecked=false;
        DropMouseDown(DropHoldButton,new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=Mouse.PreviewMouseDownEvent});
        Ensure(DropPressed && DropHoldButton.IsMouseCaptured,"Mouse drop não acionou.");DropHoldButton.ReleaseMouseCapture();Ensure(!DropPressed,"Drop preso após perda de captura.");
        DropKeyBox.SelectedItem="F4";Ensure(!PitchKeyBox.Items.Contains("F4") && !WahKeyBox.Items.Contains("F4"),"Teclas conflitantes.");
        Ensure(HandleDropKey(Key.F4,true,false,false,ModifierKeys.None,true),"Tecla drop personalizada falhou.");
        DropEnabled.IsChecked=false;Ensure(!DropPressed,"Bypass drop deixou comando preso.");DropEnabled.IsChecked=true;
        ApplyDigitalTuning(new(true,"drop-d","drop-c",DigitalTuningResponse.Fast));UpdateControls();
        Ensure(CurrentDigitalTuning().Semitones==-2 && CurrentDigitalTuning().Response==DigitalTuningResponse.Fast && DigitalTargetBox.Items.Cast<TuningPreset>().Any(t=>t.Id=="drop-d"),"Resposta rápida ou Drop D/C não disponíveis para base compatível.");
        var selected=CurrentTone();DropToggleBox.IsChecked=true;Persist();
        HandleDropKey(Key.F4,true,false,false,ModifierKeys.None,true);HandleDropKey(Key.F4,false,false,false,ModifierKeys.None,true);
        Ensure(DropPressed,"Latch para teste de preset falhou.");ApplyTone(new());ApplyTone(selected);
        Ensure(CurrentTone()==selected && _store.Load().LastTone==selected && !MonitorControls().DropActive,"Preset perdeu afinação/drop ou restaurou gesto.");
        Ensure(_store.Load().PedalKeys?.EffectiveDropKey=="F4" && _store.Load().PedalKeys?.DropToggle==true,"Tecla drop não persistiu.");
        DigitalSourceBox.SelectedItem=TuningCatalog.Get("standard");
        Ensure(!DigitalTargetBox.Items.Cast<TuningPreset>().Any(t=>t.Id is "drop-d" or "drop-c"),"UI prometeu retunar cordas individualmente.");
        var report=new GuitarDsp.Core.Audio.EngineReport(48000,new("","",480,1056,0,null,""),new("","",480,1056,0,null,""),"",48000,48000);
        _monitorReport=report;UpdateProcessingDisplay(new(0,0,0,0,0,0,480,2,OutputPaddingFrames:960,RecentDspMs:1.2,ActiveEffects:5,PitchWindowSamples:4096));
        Ensure(ActiveEffectsText.Text.Contains("5 / 14") && Math.Abs(DspBudgetMeter.Value-45)<.01 && PitchDelayText.Text.Contains((4096.0/48).ToString("0.0")) && QueueDelayText.Text.Contains(10.0.ToString("0.0")),"Mostrador não converteu contagem/tempo/filas.");
        UpdateProcessingDisplay(new(0,0,0,0,0,0,480,2,RenderStarvations:2));
        Ensure(QueueDelayText.Text.Contains("ALERTA"),"Alerta de esvaziamento não ficou visível.");
        HandleDropKey(Key.F4,true,false,false,ModifierKeys.None,true);HandleDropKey(Key.F4,false,false,false,ModifierKeys.None,true);
        Ensure(DropPressed,"Latch para Stop não acionou.");StopMonitor(false).GetAwaiter().GetResult();Ensure(!DropPressed,"Stop deixou drop acionado.");
        _monitorReport=null;ApplyTone(original);ApplyPedalKeys(keys);Persist();UpdateProcessingDisplay();
    }
}
