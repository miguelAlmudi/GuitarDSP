using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GuitarDsp.Core.Storage;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private bool _applyingTone;
    private string? _activePresetName;
    private Tone? _loadedPresetTone;
    private Task _presetChangeTask=Task.CompletedTask;

    private void RestorePresetSelection()
    {
        var current=PresetNavigation.Normalize(CurrentTone());
        var options=_allPresetOptions;
        var option=options.FirstOrDefault(p=>p.Name==_state.LastPresetName && PresetNavigation.Normalize(p.Preset.Tone)==current)
            ?? options.FirstOrDefault(p=>PresetNavigation.Normalize(p.Preset.Tone)==current);
        _activePresetName=option?.Name;_loadedPresetTone=option==null?null:CurrentTone();SetPresetCategory(option?.Preset.Usage);
        PresetBox.SelectedItem=option!=null && PresetBox.Items.Contains(option)?option:null;
        UpdatePresetDisplay();
    }
    private void UpdatePresetDisplay()
    {
        if(CurrentPresetText==null)return;
        RefreshPresetButton();if(PresetBrowseButton!=null)PresetBrowseButton.IsEnabled=!_busy && !_closing;
        int index=-1;
        for(int n=0;n<PresetBox.Items.Count;n++)if(((PresetOption)PresetBox.Items[n]).Name==_activePresetName){index=n;break;}
        bool modified=_loadedPresetTone!=null && (_loadedPresetTone!=CurrentTone() || PresetCategoryBox.SelectedIndex!=_loadedPresetCategoryIndex);
        bool hidden=index<0 && _allPresetOptions.Any(p=>p.Name==_activePresetName);
        CurrentPresetText.Text=hidden?"PRESET FORA DO FILTRO · "+_activePresetName+(modified?" · EDITADO":""):index<0?"TIMBRE PERSONALIZADO · ← anterior / próximo →":
            $"PRESET {index+1:00}/{PresetBox.Items.Count:00} · {_activePresetName}"+(modified?" · EDITADO":"");
        CurrentPresetText.ToolTip=CurrentPresetText.Text+"\n← / →: carregar anterior/próximo, na ordem do menu. Funciona só nesta janela, fora de campos, listas e knobs. Mudanças não salvas não substituem o preset.";
        PreviousPresetButton.IsEnabled=NextPresetButton.IsEnabled=!_busy && !_closing && PresetBox.Items.Count>0;
        LoadPresetButton.IsEnabled=!_busy && !_closing && PresetBox.SelectedItem!=null;
    }
    private Task BeginPresetChange(PresetOption option)
    {
        if(!_loaded || _busy || _closing)return Task.CompletedTask;
        return _presetChangeTask=ChangePresetAsync(option);
    }
    private async Task ChangePresetAsync(PresetOption option)
    {
        var previous=CurrentTone();string? previousName=_activePresetName;var previousSnapshot=_loadedPresetTone;
        int previousIndex=PresetBox.SelectedIndex;string previousEditor=PresetName.Text;
        int previousCategory=PresetCategoryBox.SelectedIndex,previousLoadedCategory=_loadedPresetCategoryIndex;
        bool running=_engine!=null,restart=running && PresetNavigation.RequiresRestart(previous,option.Preset.Tone),stopped=false,applied=false;
        SetBusy(true);
        try {
            // Missing files/invalid controls must leave the current monitor intact.
            option.Preset.ValidateMetadata();LocalStore.ValidateTone(option.Preset.Tone);
            if(option.Preset.Tone.Model!=null)_store.Resolve(option.Preset.Tone.Model,false);
            if(option.Preset.Tone.Ir!=null)_store.Resolve(option.Preset.Tone.Ir,true);
            StatusText.Text=$"Carregando preset: {option.Name}";
            if(restart){stopped=true;await StopMonitor(false);SetBusy(true);if(_closing)return;}
            applied=true;ApplyTone(option.Preset.Tone);
            _activePresetName=option.Name;_loadedPresetTone=CurrentTone();SetPresetCategory(option.Preset.Usage);
            PresetBox.SelectedItem=option;PresetName.Text=option.Name;
            if(restart)await StartMonitorAsync();
            else if(running)_engine?.SetControls(MonitorControls());
            if(_closing)return;
            Persist();UpdatePresetDisplay();
            StatusText.Text=(running?"● MONITOR ATIVO · ":"")+"Preset carregado: "+option.Name;
            Log($"PRESET name={option.Name}; monitor={running}; restart={restart}");
        } catch(Exception ex) {
            if(_closing)return;
            string recovery="";
            if(applied || stopped) {
                try {
                    if(stopped){await StopMonitor(false);SetBusy(true);if(_closing)return;}
                    ApplyTone(previous);_activePresetName=previousName;_loadedPresetTone=previousSnapshot;
                    PresetBox.SelectedIndex=previousIndex;PresetName.Text=previousEditor;
                    PresetCategoryBox.SelectedIndex=previousCategory;_loadedPresetCategoryIndex=previousLoadedCategory;
                    if(stopped && running)await StartMonitorAsync();
                    else if(running)_engine?.SetControls(MonitorControls());
                    Persist();recovery=" O timbre anterior foi restaurado.";
                } catch(Exception restore) {
                    await StopMonitor(false);SetBusy(true);
                    recovery=" O monitor ficou parado: "+restore.Message;
                }
            }
            ShowError(new InvalidOperationException("Não foi possível carregar o preset: "+ex.Message+recovery,ex));
        } finally {SetBusy(false);UpdatePresetDisplay();}
    }
    private Task NavigatePresetAsync(int direction)
    {
        if(_busy || _closing || !_loaded)return Task.CompletedTask;
        int index=PresetNavigation.Step(PresetBox.SelectedIndex,PresetBox.Items.Count,direction);
        return index<0?Task.CompletedTask:BeginPresetChange((PresetOption)PresetBox.Items[index]);
    }
    private async void PreviousPreset(object sender,RoutedEventArgs e)=>await NavigatePresetAsync(-1);
    private async void NextPreset(object sender,RoutedEventArgs e)=>await NavigatePresetAsync(1);
    private static bool IsPresetEditor(DependencyObject? source)
    {
        while(source!=null){
            if(source is FrameworkElement {Name:"AudioPanel"})return true;
            if(source is TextBoxBase or PasswordBox or Selector or RangeBase)return true;
            source=source is Visual?VisualTreeHelper.GetParent(source):LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
    internal bool HandlePresetKey(Key key,bool repeat,bool editing,ModifierKeys modifiers,bool foreground)
    {
        if(key is not (Key.Left or Key.Right) || !_loaded || _closing || editing || !foreground || modifiers!=ModifierKeys.None ||
            TunerPanel.Visibility==Visibility.Visible || DiagnosticsPanel.Visibility==Visibility.Visible || PresetBox.Items.Count==0)return false;
        // Holding a key never repeatedly reloads models; busy presses are consumed.
        if(!repeat && !_busy)_=NavigatePresetAsync(key==Key.Right?1:-1);
        return true;
    }
    private void VerifyPresetNavigationForSmoke()
    {
        var oldTone=CurrentTone();string? oldName=_activePresetName;var oldSnapshot=_loadedPresetTone;
        int oldIndex=PresetBox.SelectedIndex;string oldEditor=PresetName.Text;
        int oldCategory=PresetCategoryBox.SelectedIndex,oldLoadedCategory=_loadedPresetCategoryIndex;
        void Ensure(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        try {
            SetTunerActive(false);DiagnosticsPanel.Visibility=Visibility.Collapsed;
            PresetBox.SelectedIndex=0;BeginPresetChange((PresetOption)PresetBox.Items[0]).GetAwaiter().GetResult();
            var first=CurrentTone();Activate();StartButton.Focus();
            var press=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,Key.Right){RoutedEvent=Keyboard.PreviewKeyDownEvent};
            StartButton.RaiseEvent(press);
            Ensure(press.Handled && PresetBox.SelectedIndex==1 && CurrentTone()==PresetNavigation.Normalize(((PresetOption)PresetBox.Items[1]).Preset.Tone),"Seta direita não carregou o painel inteiro.");
            Ensure(_store.Load().LastPresetName==_activePresetName && _store.Load().LastTone==CurrentTone(),"Preset ativo não persistiu.");
            var untouched=CurrentTone();
            foreach(var guard in new[]{(true,ModifierKeys.None,true),(false,ModifierKeys.Control,true),(false,ModifierKeys.None,false)})
                Ensure(!HandlePresetKey(Key.Left,false,guard.Item1,guard.Item2,guard.Item3) && CurrentTone()==untouched,"Atalho capturou editor, modificador ou segundo plano.");
            Ensure(IsPresetEditor(PresetName) && IsPresetEditor(ModelBox) && IsPresetEditor(GainSlider),"Proteção de campos/knobs incompleta.");
            Ensure(HandlePresetKey(Key.Right,true,false,ModifierKeys.None,true) && CurrentTone()==untouched,"Tecla segurada recarregou preset.");
            SetBusy(true);Ensure(HandlePresetKey(Key.Left,false,false,ModifierKeys.None,true) && CurrentTone()==untouched,"Preset mudou enquanto ocupado.");SetBusy(false);
            NavigatePresetAsync(-1).GetAwaiter().GetResult();Ensure(PresetBox.SelectedIndex==0 && CurrentTone()==first,"Anterior não restaurou primeiro timbre.");
            NavigatePresetAsync(-1).GetAwaiter().GetResult();Ensure(PresetBox.SelectedIndex==PresetBox.Items.Count-1,"Fim circular para esquerda falhou.");
            NavigatePresetAsync(1).GetAwaiter().GetResult();Ensure(PresetBox.SelectedIndex==0 && CurrentTone()==first,"Fim circular para direita falhou.");
            GainSlider.Value=GainSlider.Value==0?1:0;Ensure(CurrentPresetText.Text.Contains("EDITADO"),"Edição não foi indicada.");
            Ensure(_state.Presets[0].Tone!=CurrentTone(),"Navegação alterou um preset salvo.");
            var bad=new PresetOption(new Preset("Ausente",new(Model:"missing-model.nam")),ToneUse.Clean);
            var before=CurrentTone();BeginPresetChange(bad).GetAwaiter().GetResult();Ensure(CurrentTone()==before && _activePresetName==((PresetOption)PresetBox.Items[0]).Name,"Preset ausente alterou o timbre.");
            RestorePresetSelection();Ensure(_activePresetName==null,"Timbre editado foi confundido com preset intacto.");
        } finally {
            ApplyTone(oldTone);_activePresetName=oldName;_loadedPresetTone=oldSnapshot;
            PresetBox.SelectedIndex=oldIndex;PresetName.Text=oldEditor;PresetCategoryBox.SelectedIndex=oldCategory;_loadedPresetCategoryIndex=oldLoadedCategory;SetBusy(false);Persist();UpdatePresetDisplay();
        }
    }
}
