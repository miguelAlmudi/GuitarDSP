using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarDsp.Core.Dsp;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private bool _wahKeyHeld,_wahMouseHeld,_wahLatched,_updatingPedalKeys;
    private bool WahPressed=>WahEnabled.IsChecked==true && (_wahMouseHeld || _levels[1]>0 || (WahToggleBox.IsChecked==true?_wahLatched:_wahKeyHeld));
    private void ApplyPedalKeys(PedalKeySettings keys)
    {
        keys.Validate();_updatingPedalKeys=true;
        try {
            PitchKeyBox.ItemsSource=Choices(keys);PitchKeyBox.SelectedItem=keys.PitchKey;
            PitchToggleBox.IsChecked=keys.Toggle;
            WahKeyBox.ItemsSource=Choices(keys);WahKeyBox.SelectedItem=keys.EffectiveWahKey;
            WahToggleBox.IsChecked=keys.WahToggle;
            DropKeyBox.ItemsSource=Choices(keys);DropKeyBox.SelectedItem=keys.EffectiveDropKey;
            DropToggleBox.IsChecked=keys.DropToggle;
        } finally {_updatingPedalKeys=false;}
        RefreshPedalKeyChoices();
    }
    private void RefreshPedalKeyChoices()
    {
        if(_updatingPedalKeys)return;
        string pitch=PitchKeyBox.SelectedItem as string ?? "Space",wah=WahKeyBox.SelectedItem as string ?? "W",drop=DropKeyBox.SelectedItem as string ?? "D";
        _updatingPedalKeys=true;
        try {
            PitchKeyBox.ItemsSource=Choices(new(pitch,false,wah,false,drop)).Where(k=>k!=wah && k!=drop).ToArray();PitchKeyBox.SelectedItem=pitch;
            WahKeyBox.ItemsSource=Choices(new(pitch,false,wah,false,drop)).Where(k=>k!=pitch && k!=drop).ToArray();WahKeyBox.SelectedItem=wah;
            DropKeyBox.ItemsSource=Choices(new(pitch,false,wah,false,drop)).Where(k=>k!=pitch && k!=wah).ToArray();DropKeyBox.SelectedItem=drop;
            ShowBindings(pitch,wah,drop);
        } finally {_updatingPedalKeys=false;}
    }
    private WahSettings CurrentWah()=>new(WahEnabled.IsChecked==true,(float)WahHeel.Value,(float)WahToe.Value,
        (float)WahQ.Value,(float)WahRise.Value,(float)WahFall.Value,(float)WahMix.Value/100);
    private void ApplyWah(WahSettings? settings)
    {
        ResetWahGesture();var wah=settings ?? WahSettings.Default;
        WahEnabled.IsChecked=wah.Enabled;WahHeel.Value=wah.HeelHz;WahToe.Value=wah.ToeHz;WahQ.Value=wah.Resonance;
        WahRise.Value=wah.RiseMs;WahFall.Value=wah.FallMs;WahMix.Value=wah.Mix*100;
    }
    private void UpdateWahLabels()
    {
        if(WahEnabled.IsChecked!=true)ResetWahGesture(false);
        bool editable=!_busy && WahEnabled.IsChecked==true;
        WahHeel.IsEnabled=WahToe.IsEnabled=WahQ.IsEnabled=WahRise.IsEnabled=WahFall.IsEnabled=WahMix.IsEnabled=WahHoldButton.IsEnabled=editable;
        WahHoldButton.Content=WahToggleBox.IsChecked==true?"ALTERNAR":"SEGURAR";
        WahLed.Opacity=WahPressed?1:.18;WahLedGlow.Opacity=WahPressed?.85:0;
        WahLed.ToolTip=WahPressed?"Wah acionado":"Wah em repouso";
        WahStateText.Text=WahEnabled.IsChecked!=true?"BYPASS":WahPressed?"ACIONADO":"PRONTO";
    }
    private void WahKeyChanged(object sender,SelectionChangedEventArgs e)
    {
        if(!_loaded || _updatingPedalKeys)return;
        ResetPitchGesture();ResetWahGesture();ResetDropGesture();RefreshPedalKeyChoices();UpdateControls();
    }
    private void WahKeyModeChanged(object sender,RoutedEventArgs e){if(!_loaded || _updatingPedalKeys)return;ResetWahGesture();UpdateControls();}
    internal bool HandleWahKey(Key key,bool down,bool repeat,bool editing,ModifierKeys modifiers,bool foreground)
    {
        if(KeyId(key)!=CurrentPedalKeys().EffectiveWahKey)return false;
        if(!down){if(!_wahKeyHeld)return false;_wahKeyHeld=false;UpdateControls();return true;}
        if(_wahKeyHeld)return true;
        if(repeat || !foreground || editing || !ModifiersAllowed(key,modifiers) || _busy || _closing || WahEnabled.IsChecked!=true)return false;
        _wahKeyHeld=true;if(WahToggleBox.IsChecked==true)_wahLatched=!_wahLatched;
        UpdateControls();return true;
    }
    private void WahMouseDown(object sender,MouseButtonEventArgs e)
    {
        if(_busy || WahEnabled.IsChecked!=true)return;
        if(WahToggleBox.IsChecked==true)_wahLatched=!_wahLatched;else _wahMouseHeld=true;
        WahHoldButton.CaptureMouse();e.Handled=true;UpdateControls();
    }
    private void WahMouseUp(object sender,MouseButtonEventArgs e){_wahMouseHeld=false;WahHoldButton.ReleaseMouseCapture();e.Handled=true;UpdateControls();}
    private void WahMouseLost(object sender,MouseEventArgs e){_wahMouseHeld=false;UpdateControls();}
    private void ResetWahGesture(bool notify=true)
    {
        _levels[1]=0;
        _wahKeyHeld=_wahMouseHeld=_wahLatched=false;
        if(WahHoldButton?.IsMouseCaptured==true)WahHoldButton.ReleaseMouseCapture();
        if(notify && _loaded && !_applyingTone){_engine?.SetControls(MonitorControls());UpdateWahLabels();}
    }
    private void VerifyWahUiForSmoke()
    {
        var original=CurrentTone();var keys=CurrentPedalKeys();
        void Ensure(bool ok,string why){if(!ok)throw new InvalidOperationException(why);
            if((WahLed.Opacity==1)!=WahPressed || (WahLedGlow.Opacity>0)!=WahPressed)throw new InvalidOperationException("LED wah divergente.");}
        void Send(Key key,bool down){var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,key){RoutedEvent=down?Keyboard.PreviewKeyDownEvent:Keyboard.PreviewKeyUpEvent};StartButton.RaiseEvent(e);Ensure(e.Handled,"Atalho wah/pitch não consumido.");}
        ApplyPedalKeys(new("Space",false,"W",false));PitchEnabled.IsChecked=WahEnabled.IsChecked=true;
        Activate();StartButton.Focus();
        Send(Key.Space,true);Send(Key.W,true);
        Ensure(MonitorControls().PitchActive && MonitorControls().WahActive,"Atalhos não independentes.");
        Ensure(HandleWahKey(Key.W,true,true,false,ModifierKeys.None,true) && WahPressed,"Repetição wah falhou.");
        Send(Key.W,false);Ensure(!MonitorControls().WahActive && MonitorControls().PitchActive,"Soltar wah desligou pitch.");
        Send(Key.Space,false);Ensure(!PitchPressed,"Pitch ficou preso.");
        foreach(var guard in new[]{(true,ModifierKeys.None,true),(false,ModifierKeys.Control,true),(false,ModifierKeys.None,false)})
            Ensure(!HandleWahKey(Key.W,true,false,guard.Item1,guard.Item2,guard.Item3) && !WahPressed,"Wah capturou editor/modificador/segundo plano.");
        HandleWahKey(Key.W,true,false,false,ModifierKeys.None,true);
        Ensure(HandleWahKey(Key.W,false,false,true,ModifierKeys.None,true) && !WahPressed,"Soltar em editor deixou wah preso.");
        WahToggleBox.IsChecked=true;Send(Key.W,true);Send(Key.W,false);Ensure(WahPressed,"Wah alternância não sustentou.");
        Send(Key.W,true);Ensure(!WahPressed,"Segundo toque wah não desligou.");Send(Key.W,false);
        WahToggleBox.IsChecked=false;
        WahMouseDown(WahHoldButton,new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){RoutedEvent=Mouse.PreviewMouseDownEvent});
        Ensure(WahPressed && WahHoldButton.IsMouseCaptured,"Mouse wah não acionou.");WahHoldButton.ReleaseMouseCapture();Ensure(!WahPressed,"Wah ficou preso sem captura.");
        Send(Key.W,true);Send(Key.Space,true);PitchWindowDeactivated(this,EventArgs.Empty);
        Ensure(!WahPressed && !PitchPressed,"Desativar janela não liberou os dois pedais.");
        WahKeyBox.SelectedItem="F3";Ensure(!HandleWahKey(Key.W,true,false,false,ModifierKeys.None,true),"Tecla wah antiga continuou ativa.");
        Ensure(HandleWahKey(Key.F3,true,false,false,ModifierKeys.None,true),"Tecla wah configurada falhou.");
        WahEnabled.IsChecked=false;Ensure(!WahPressed,"Bypass wah deixou comando ativo.");WahEnabled.IsChecked=true;
        Ensure(!PitchKeyBox.Items.Contains("F3") && !WahKeyBox.Items.Contains("Space"),"Seletores permitiram teclas iguais.");
        ApplyPedalKeys(new("W",true));Ensure(CurrentPedalKeys().PitchKey=="W" && CurrentPedalKeys().EffectiveWahKey=="F2","Tecla legada W não preservada.");
        ApplyPedalKeys(new("Space",false,"W",true));
        HandleWahKey(Key.W,true,false,false,ModifierKeys.None,true);HandleWahKey(Key.W,false,false,false,ModifierKeys.None,true);
        Ensure(WahPressed,"Wah alternância para Stop não acionou.");
        StopMonitor(false).GetAwaiter().GetResult();Ensure(!WahPressed && !PitchPressed,"Parar monitor deixou pedal acionado.");
        WahHeel.Value=400;WahToe.Value=2500;WahQ.Value=6;WahRise.Value=120;WahFall.Value=300;WahMix.Value=75;
        var selected=CurrentTone();PresetName.Text="Wah UI smoke";SavePreset(this,new RoutedEventArgs());
        HandleWahKey(Key.W,true,false,false,ModifierKeys.None,true);HandleWahKey(Key.W,false,false,false,ModifierKeys.None,true);Ensure(WahPressed,"Latch de teste falhou.");
        ApplyTone(new());PresetBox.SelectedItem=PresetBox.Items.Cast<PresetOption>().Single(x=>x.Name=="Wah UI smoke");LoadPreset(this,new RoutedEventArgs());
        Ensure(CurrentTone()==selected && !MonitorControls().WahActive && !MonitorControls().PitchActive,"Preset perdeu wah ou restaurou acionamento.");
        Ensure(_store.Load().PedalKeys==new PedalKeySettings("Space",false,"W",true,CurrentPedalKeys().DropKey,CurrentPedalKeys().DropToggle),"Preferências wah não persistiram separadas.");
        _state.Presets.RemoveAll(x=>x.Name=="Wah UI smoke");ReloadPresets();ApplyTone(original);ApplyPedalKeys(keys);Persist();
    }

}
