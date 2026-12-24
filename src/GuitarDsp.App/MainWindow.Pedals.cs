using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GuitarDsp.Core.Dsp;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private bool _pitchKeyHeld,_pitchMouseHeld,_pitchLatched;
    private sealed record FilterChoice(FilterMode Mode,string Name) { public override string ToString()=>Name; }
    private void InitializePedals()
    {
        var keys=_state.PedalKeys ?? new PedalKeySettings();
        ApplyPedalKeys(keys);
        FilterModeBox.ItemsSource=new[]{
            new FilterChoice(FilterMode.EnvelopeUp,"Envelope ↑ · auto wah por dinâmica"),
            new FilterChoice(FilterMode.EnvelopeDown,"Envelope ↓ · filtro invertido"),
            new FilterChoice(FilterMode.AutoWah,"Auto wah · LFO"),new FilterChoice(FilterMode.Step,"Step filter · 8 passos"),
            new FilterChoice(FilterMode.Vowel,"Vowel · dois formantes"),new FilterChoice(FilterMode.SampleHold,"Sample & hold · aleatório"),
            new FilterChoice(FilterMode.RingMod,"Ring mod · metálico"),new FilterChoice(FilterMode.MonoSynth,"Mono synth · saw + sub (experimental)")};
        FilterModeBox.SelectedIndex=0;
    }
    private PedalKeySettings CurrentPedalKeys()=>new(PitchKeyBox.SelectedItem as string ?? "Space",PitchToggleBox.IsChecked==true,WahKeyBox.SelectedItem as string,WahToggleBox.IsChecked==true,DropKeyBox.SelectedItem as string,DropToggleBox.IsChecked==true);
    private PedalSettings CurrentPedals()=>new(
        new(PitchEnabled.IsChecked==true,(float)PitchTarget.Value,(float)PitchRise.Value,(float)PitchFall.Value,(float)PitchMix.Value/100),
        new(FilterEnabled.IsChecked==true,(FilterModeBox.SelectedItem as FilterChoice)?.Mode ?? FilterMode.EnvelopeUp,
            (float)FilterFreq.Value,(float)FilterQ.Value,(float)FilterSpeed.Value,(float)FilterSensitivity.Value,(float)FilterDepth.Value/100,(float)FilterMix.Value/100),
        new(CompressorEnabled.IsChecked==true,(float)CompThreshold.Value,(float)CompRatio.Value,(float)CompMakeup.Value),
        new(PhaserEnabled.IsChecked==true,(float)PhaserRate.Value,(float)PhaserDepth.Value/100,(float)PhaserMix.Value/100,(float)PhaserFeedback.Value/100,
            TremoloEnabled.IsChecked==true,(float)TremoloRate.Value,(float)TremoloDepth.Value/100,(float)TremoloStereo.Value/100),CurrentWah(),CurrentDrop(),CurrentDigitalTuning());
    private void ApplyPedals(PedalSettings? settings)
    {
        ResetPitchGesture();
        ResetWahGesture();
        var p=settings ?? PedalSettings.Default;var pitch=p.Pitch ?? PitchSettings.Default;
        PitchEnabled.IsChecked=pitch.Enabled;PitchTarget.Value=pitch.Semitones;PitchRise.Value=pitch.RiseMs;PitchFall.Value=pitch.FallMs;PitchMix.Value=pitch.Mix*100;
        ApplyWah(p.Wah);ApplyDrop(p.Drop);ApplyDigitalTuning(p.Tuning);
        var f=p.Filter ?? FilterSettings.Default;
        FilterEnabled.IsChecked=f.Enabled;FilterModeBox.SelectedItem=FilterModeBox.Items.Cast<FilterChoice>().Single(x=>x.Mode==f.Mode);
        FilterFreq.Value=f.FrequencyHz;FilterQ.Value=f.Resonance;FilterSpeed.Value=f.SpeedHz;FilterSensitivity.Value=f.Sensitivity;
        FilterDepth.Value=f.Depth*100;FilterMix.Value=f.Mix*100;
        var c=p.Compressor ?? CompressorSettings.Default;
        CompressorEnabled.IsChecked=c.Enabled;CompThreshold.Value=c.ThresholdDb;CompRatio.Value=c.Ratio;CompMakeup.Value=c.MakeupDb;
        var m=p.Modulation ?? ModulationSettings.Default;
        PhaserEnabled.IsChecked=m.PhaserEnabled;PhaserRate.Value=m.PhaserRateHz;PhaserDepth.Value=m.PhaserDepth*100;
        PhaserMix.Value=m.PhaserMix*100;PhaserFeedback.Value=m.PhaserFeedback*100;
        TremoloEnabled.IsChecked=m.TremoloEnabled;TremoloRate.Value=m.TremoloRateHz;TremoloDepth.Value=m.TremoloDepth*100;TremoloStereo.Value=m.TremoloStereo*100;
    }
    private bool PitchPressed=>PitchEnabled.IsChecked==true && (_pitchMouseHeld || _levels[0]>0 || (PitchToggleBox.IsChecked==true?_pitchLatched:_pitchKeyHeld));
    private void UpdatePedalLabels()
    {
        if(PitchEnabled.IsChecked!=true)ResetPitchGesture(false);
        UpdateWahLabels();UpdateDropLabels();
        bool pitch=!_busy && PitchEnabled.IsChecked==true;
        PitchTarget.IsEnabled=PitchRise.IsEnabled=PitchFall.IsEnabled=PitchMix.IsEnabled=PitchHoldButton.IsEnabled=pitch;
        bool filter=!_busy && FilterEnabled.IsChecked==true;
        FilterModeBox.IsEnabled=FilterFreq.IsEnabled=FilterMix.IsEnabled=filter;
        FilterQ.IsEnabled=filter && (FilterModeBox.SelectedItem as FilterChoice)?.Mode!=FilterMode.RingMod;
        var mode=(FilterModeBox.SelectedItem as FilterChoice)?.Mode ?? FilterMode.EnvelopeUp;
        FilterSpeed.IsEnabled=filter && mode is not (FilterMode.EnvelopeUp or FilterMode.EnvelopeDown);
        FilterSensitivity.IsEnabled=filter && mode is FilterMode.EnvelopeUp or FilterMode.EnvelopeDown;
        FilterDepth.IsEnabled=filter && mode!=FilterMode.Vowel;
        CompThreshold.IsEnabled=CompRatio.IsEnabled=CompMakeup.IsEnabled=!_busy && CompressorEnabled.IsChecked==true;
        PhaserRate.IsEnabled=PhaserDepth.IsEnabled=PhaserMix.IsEnabled=PhaserFeedback.IsEnabled=!_busy && PhaserEnabled.IsChecked==true;
        TremoloRate.IsEnabled=TremoloDepth.IsEnabled=TremoloStereo.IsEnabled=!_busy && TremoloEnabled.IsChecked==true;
        PitchHoldButton.Content=PitchToggleBox.IsChecked==true?"ALTERNAR":"SEGURAR";
        PitchLed.Opacity=PitchPressed?1:.18;
        PitchLedGlow.Opacity=PitchPressed?.85:0;
        PitchLed.ToolTip=PitchPressed?"Pitch acionado":"Pitch em repouso";
        PitchStateText.Text=PitchEnabled.IsChecked!=true?"BYPASS":PitchPressed?PitchTarget.Value.ToString("+0;-0;0")+" st":"PRONTO";
        ChainText.Text="WET MONITOR / COMP → AFINAÇÃO → PITCH UP → DROP → WAH → FILTER → AMP → GATE → PHASER/TREM → CHORUS → DELAY → REVERB → CAB";
    }
    private void PedalSelectionChanged(object sender,SelectionChangedEventArgs e)=>UpdateControls();
    private void PitchKeyChanged(object sender,SelectionChangedEventArgs e){if(!_loaded || _updatingPedalKeys)return;ResetPitchGesture();ResetWahGesture();ResetDropGesture();RefreshPedalKeyChoices();UpdateControls();}
    private void PitchKeyModeChanged(object sender,RoutedEventArgs e){if(!_loaded || _updatingPedalKeys)return;ResetPitchGesture();UpdateControls();}
    private void FilterQuick(object sender,RoutedEventArgs e)
    {
        int slot=int.Parse((string)((Button)sender).Tag);
        var f=slot switch {
            0=>new FilterSettings(true,FilterMode.EnvelopeUp,350,3,2,3,.8f,1),
            1=>new FilterSettings(true,FilterMode.AutoWah,400,2,1.4f,3,.85f,.85f),
            2=>new FilterSettings(true,FilterMode.Step,300,3,3,3,1,.9f),
            _=>new FilterSettings(true,FilterMode.MonoSynth,1100,1.5f,.6f,3,.5f,.8f)};
        FilterEnabled.IsChecked=f.Enabled;FilterModeBox.SelectedItem=FilterModeBox.Items.Cast<FilterChoice>().Single(x=>x.Mode==f.Mode);
        FilterFreq.Value=f.FrequencyHz;FilterQ.Value=f.Resonance;FilterSpeed.Value=f.SpeedHz;FilterSensitivity.Value=f.Sensitivity;
        FilterDepth.Value=f.Depth*100;FilterMix.Value=f.Mix*100;UpdateControls();
    }
    private static bool IsPitchEditor(DependencyObject? source)
    {
        while(source!=null){
            if(source is FrameworkElement {Name:"PresetFilterPanel" or "AudioPanel"})return true;
            if(source is TextBox or PasswordBox or ComboBox)return true;
            source=source is Visual?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
    // Shared by routed events and deterministic UI checks. Never registers a system hotkey.
    internal bool HandlePitchKey(Key key,bool down,bool repeat,bool editing,ModifierKeys modifiers,bool foreground)
    {
        if(KeyId(key)!=CurrentPedalKeys().PitchKey)return false;
        if(!down){if(!_pitchKeyHeld)return false;_pitchKeyHeld=false;UpdateControls();return true;}
        if(_pitchKeyHeld)return true; // Consume repeats, including ones after focus changes.
        if(repeat || !foreground || editing || !ModifiersAllowed(key,modifiers) || _busy || _closing || PitchEnabled.IsChecked!=true)return false;
        _pitchKeyHeld=true;
        if(PitchToggleBox.IsChecked==true){_pitchLatched=!_pitchLatched;}
        UpdateControls();return true;
    }
    private void PitchKeyDown(object sender,KeyEventArgs e)
    {

        Key key=ActualKey(e);
        if(CaptureKey(key,e)){e.Handled=true;return;}
        if(key==Key.Escape && CloseBoardOverlay()){e.Handled=true;return;}
        bool editing=IsPitchEditor(e.OriginalSource as DependencyObject);
        if(HandlePitchKey(key,true,e.IsRepeat,editing,Keyboard.Modifiers,IsActive) ||
           HandleWahKey(key,true,e.IsRepeat,editing,Keyboard.Modifiers,IsActive) ||
           HandleDropKey(key,true,e.IsRepeat,editing,Keyboard.Modifiers,IsActive) ||
           HandlePresetKey(key,e.IsRepeat,IsPresetEditor(e.OriginalSource as DependencyObject),Keyboard.Modifiers,IsActive))e.Handled=true;
    }
    private void PitchKeyUp(object sender,KeyEventArgs e)
    {
        var key=ActualKey(e);
        if(_learning>=0 && !_axisOnly && key==Key.LeftCtrl){Bind(KeyId(key));e.Handled=true;return;}
        if(HandlePitchKey(key,false,false,false,Keyboard.Modifiers,IsActive) || HandleWahKey(key,false,false,false,Keyboard.Modifiers,IsActive) || HandleDropKey(key,false,false,false,Keyboard.Modifiers,IsActive))e.Handled=true;
    }
    private void PitchMouseDown(object sender,MouseButtonEventArgs e)
    {
        if(_busy || PitchEnabled.IsChecked!=true)return;
        if(PitchToggleBox.IsChecked==true)_pitchLatched=!_pitchLatched;else _pitchMouseHeld=true;
        PitchHoldButton.CaptureMouse();e.Handled=true;UpdateControls();
    }
    private void PitchMouseUp(object sender,MouseButtonEventArgs e){_pitchMouseHeld=false;PitchHoldButton.ReleaseMouseCapture();e.Handled=true;UpdateControls();}
    private void PitchMouseLost(object sender,MouseEventArgs e){_pitchMouseHeld=false;UpdateControls();}
    private void PitchWindowDeactivated(object? sender,EventArgs e){CancelLearn();ResetPitchGesture();ResetWahGesture();ResetDropGesture();}
    private void ResetPitchGesture(bool notify=true)
    {
        _levels[0]=0;
        _pitchKeyHeld=_pitchMouseHeld=_pitchLatched=false;
        if(PitchHoldButton?.IsMouseCaptured==true)PitchHoldButton.ReleaseMouseCapture();
        if(notify && _loaded && !_applyingTone){_engine?.SetControls(MonitorControls());UpdatePedalLabels();}
    }
    private void VerifyPedalUiForSmoke()
    {
        var original=CurrentTone();var keys=CurrentPedalKeys();
        void Ensure(bool result,string message){if(!result)throw new InvalidOperationException(message);
            if((PitchLed.Opacity==1)!=PitchPressed || (PitchLedGlow.Opacity>0)!=PitchPressed)throw new InvalidOperationException("LED do pitch não acompanhou o acionamento.");}
        PitchEnabled.IsChecked=true;PitchKeyBox.SelectedItem="Space";PitchToggleBox.IsChecked=false;
        Ensure(HandlePitchKey(Key.Space,true,false,false,ModifierKeys.None,true) && MonitorControls().PitchActive,"Space não acionou pitch.");
        Ensure(HandlePitchKey(Key.Space,true,true,false,ModifierKeys.None,true) && MonitorControls().PitchActive,"Repetição de tecla falhou.");
        Ensure(HandlePitchKey(Key.Space,false,false,true,ModifierKeys.None,true) && !MonitorControls().PitchActive,"Soltar em editor deixou pitch preso.");
        foreach(var guard in new[]{(true,ModifierKeys.None,true),(false,ModifierKeys.Control,true),(false,ModifierKeys.None,false)})
            Ensure(!HandlePitchKey(Key.Space,true,false,guard.Item1,guard.Item2,guard.Item3) && !PitchPressed,"Atalho capturou editor, modificador ou segundo plano.");
        // Preview event must consume Space before the focused monitor button can interpret it.
        Activate();StartButton.Focus();
        var press=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,Key.Space){RoutedEvent=Keyboard.PreviewKeyDownEvent};
        StartButton.RaiseEvent(press);Ensure(press.Handled && PitchPressed,"Space chegou ao botão do monitor.");
        PitchWindowDeactivated(this,EventArgs.Empty);Ensure(!MonitorControls().PitchActive,"Troca de janela deixou pitch preso.");
        PitchToggleBox.IsChecked=true;
        HandlePitchKey(Key.Space,true,false,false,ModifierKeys.None,true);HandlePitchKey(Key.Space,false,false,false,ModifierKeys.None,true);
        Ensure(PitchPressed,"Alternância não permaneceu ativa.");
        HandlePitchKey(Key.Space,true,false,false,ModifierKeys.None,true);Ensure(!PitchPressed,"Segundo toque não desligou alternância.");
        ResetPitchGesture();PitchToggleBox.IsChecked=false;
        PitchMouseDown(PitchHoldButton,new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=Mouse.PreviewMouseDownEvent});
        Ensure(PitchPressed && PitchHoldButton.IsMouseCaptured,"Botão não capturou acionamento.");
        PitchHoldButton.ReleaseMouseCapture();Ensure(!PitchPressed,"Perda de captura deixou pitch preso.");
        PitchToggleBox.IsChecked=true;PitchKeyBox.SelectedItem="F8";
        Ensure(!HandlePitchKey(Key.Space,true,false,false,ModifierKeys.None,true) && HandlePitchKey(Key.F8,true,false,false,ModifierKeys.None,true),"Tecla configurável falhou.");
        PitchEnabled.IsChecked=false;Ensure(!PitchPressed,"Bypass deixou gesto ativo.");
        PitchEnabled.IsChecked=true;FilterEnabled.IsChecked=true;PhaserEnabled.IsChecked=TremoloEnabled.IsChecked=CompressorEnabled.IsChecked=true;
        FilterModeBox.SelectedIndex=4;FilterFreq.Value=950;
        var tone=CurrentTone();Persist();ApplyTone(new());ApplyTone(tone);
        Ensure(CurrentTone()==tone && _store.Load().LastTone==tone,"Preset perdeu novos pedais.");
        Ensure(_store.Load().PedalKeys==new PedalKeySettings("F8",true,CurrentPedalKeys().WahKey,CurrentPedalKeys().WahToggle,CurrentPedalKeys().DropKey,CurrentPedalKeys().DropToggle),"Tecla não foi persistida separadamente.");
        Ensure(!MonitorControls().PitchActive,"Preset restaurou gesto transitório.");
        _engine=new GuitarDsp.Core.Audio.WasapiEngine();SetBusy(false);
        Ensure(!IrBox.IsEnabled,"IR ficou editável durante monitor.");
        Ensure(FindName("CabPositionBox")==null,"Seletor de ordem obsoleto permaneceu na interface.");
        Ensure(CabPanel.Parent==BoardRoot && ModulationPanel.Children.IndexOf(ReverbCard)>ModulationPanel.Children.IndexOf(DelayCard),"Cadeia visual não segue até a caixa final.");
        _engine.DisposeAsync().AsTask().GetAwaiter().GetResult();_engine=null;SetBusy(false);
        ApplyTone(original);PitchKeyBox.SelectedItem=keys.PitchKey;PitchToggleBox.IsChecked=keys.Toggle;Persist();
    }

}
