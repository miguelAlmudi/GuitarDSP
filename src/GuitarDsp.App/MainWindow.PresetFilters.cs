using System.Windows;
using System.Windows.Controls;
using GuitarDsp.Core.Storage;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private PresetOption[] _allPresetOptions=[];
    private bool _changingPresetFilters;
    private int _loadedPresetCategoryIndex;
    private sealed record PresetCategoryChoice(string Label,ToneUse? Use){public override string ToString()=>Label;}
    private void InitializePresetFilters()
    {
        PresetCategoryBox.ItemsSource=new[]{new PresetCategoryChoice("Auto · pelo AMP",null),new("Limpo",ToneUse.Clean),
            new("Overdrive / Crunch",ToneUse.Overdrive),new("Distorção",ToneUse.Distortion),new("Multi / versátil",ToneUseGuide.Versatile),
            new("Fuzz",ToneUse.Fuzz),new("Sem tipo",ToneUse.Unspecified)};
        PresetCategoryBox.SelectedIndex=0;ApplyPresetFilters(_state.PresetFilters ?? PresetFilterSettings.Default);
    }
    private PresetFilterSettings CurrentPresetFilters()
    {
        var selected=PresetKinds.None;
        if(FilterClean.IsChecked==true)selected|=PresetKinds.Clean;
        if(FilterCrunch.IsChecked==true)selected|=PresetKinds.Overdrive;
        if(FilterDistortion.IsChecked==true)selected|=PresetKinds.Distortion;
        if(FilterMulti.IsChecked==true)selected|=PresetKinds.Multi;
        if(FilterFuzz.IsChecked==true)selected|=PresetKinds.Fuzz;
        if(FilterUnclassified.IsChecked==true)selected|=PresetKinds.Unclassified;
        return new(selected);
    }
    private void ApplyPresetFilters(PresetFilterSettings settings)
    {
        settings.Validate();_changingPresetFilters=true;
        try {
            FilterClean.IsChecked=settings.Selected.HasFlag(PresetKinds.Clean);FilterCrunch.IsChecked=settings.Selected.HasFlag(PresetKinds.Overdrive);
            FilterDistortion.IsChecked=settings.Selected.HasFlag(PresetKinds.Distortion);FilterMulti.IsChecked=settings.Selected.HasFlag(PresetKinds.Multi);
            FilterFuzz.IsChecked=settings.Selected.HasFlag(PresetKinds.Fuzz);FilterUnclassified.IsChecked=settings.Selected.HasFlag(PresetKinds.Unclassified);
        } finally {_changingPresetFilters=false;}
    }
    private void PresetFiltersChanged(object sender,RoutedEventArgs e)
    {
        if(!_loaded || _changingPresetFilters || _busy)return;
        ReloadPresets();_state.PresetFilters=CurrentPresetFilters();_dirty=true;
    }
    private void PresetFilterAll(object sender,RoutedEventArgs e)
    {
        if(_busy)return;
        ApplyPresetFilters(new((string)((Button)sender).Tag=="all"?PresetKinds.All:PresetKinds.None));
        PresetFiltersChanged(sender,e);
    }
    private ToneUse? CurrentPresetCategory()=>(PresetCategoryBox.SelectedItem as PresetCategoryChoice)?.Use;
    private void SetPresetCategory(ToneUse? use)
    {
        var choice=PresetCategoryBox.Items.Cast<PresetCategoryChoice>().FirstOrDefault(c=>c.Use==use);
        if(choice==null){
            choice=new("Multi · "+ToneUseGuide.Label(use!.Value),use);
            PresetCategoryBox.ItemsSource=PresetCategoryBox.Items.Cast<PresetCategoryChoice>().Append(choice).ToArray();
        }
        PresetCategoryBox.SelectedItem=choice;
        _loadedPresetCategoryIndex=PresetCategoryBox.SelectedIndex;
    }
    private void PresetCategoryChanged(object sender,SelectionChangedEventArgs e){if(_loaded && !_applyingTone)UpdatePresetDisplay();}
    private void PresetCursorChanged(object sender,SelectionChangedEventArgs e)
    {
        if(LoadPresetButton!=null)LoadPresetButton.IsEnabled=!_busy && !_closing && PresetBox.SelectedItem!=null;
    }
    private void VerifyPresetFiltersForSmoke()
    {
        var filters=CurrentPresetFilters();var tone=CurrentTone();string? active=_activePresetName;var snapshot=_loadedPresetTone;
        int category=PresetCategoryBox.SelectedIndex,loadedCategory=_loadedPresetCategoryIndex;
        void Ensure(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        try {
            Ensure(IsPitchEditor(FilterClean),"Espaço nos checkboxes do filtro capturaria o pitch.");
            var clean=_allPresetOptions.First(p=>p.Name.StartsWith("BAND 01",StringComparison.Ordinal));
            BeginPresetChange(clean).GetAwaiter().GetResult();var cleanTone=CurrentTone();
            ApplyPresetFilters(new(PresetKinds.Clean));PresetFiltersChanged(this,new());
            Ensure(PresetBox.Items.Count>0 && PresetBox.Items.Cast<PresetOption>().All(p=>p.SuggestedUse==ToneUse.Clean),"Filtro Limpo incorreto.");
            NavigatePresetAsync(1).GetAwaiter().GetResult();Ensure(_loadedPresetTone==CurrentTone() && PresetBox.Items.Cast<PresetOption>().Any(p=>p.Name==_activePresetName),"Setas escaparam do filtro.");
            var playing=CurrentTone();string? playingName=_activePresetName;
            ApplyPresetFilters(new(PresetKinds.Distortion));PresetFiltersChanged(this,new());
            Ensure(CurrentTone()==playing && _activePresetName==playingName && CurrentPresetText.Text.Contains("FORA DO FILTRO"),"Filtrar alterou o timbre atual.");
            Ensure(PresetBox.SelectedIndex==-1 && PresetBox.Items.Cast<PresetOption>().All(p=>p.SuggestedUse==ToneUse.Distortion),"Filtro Distorção incorreto.");
            NavigatePresetAsync(1).GetAwaiter().GetResult();Ensure(PresetBox.SelectedIndex==0,"Próximo após preset oculto pulou o primeiro resultado.");
            ApplyPresetFilters(new(PresetKinds.None));PresetFiltersChanged(this,new());var noResults=CurrentTone();
            Ensure(PresetBox.Items.Count==0 && !PreviousPresetButton.IsEnabled && !NextPresetButton.IsEnabled && !LoadPresetButton.IsEnabled,"Lista vazia ainda navegável.");
            NavigatePresetAsync(1).GetAwaiter().GetResult();Ensure(CurrentTone()==noResults,"Filtro vazio mudou o timbre.");
            Persist();Ensure(_store.Load().PresetFilters?.Selected==PresetKinds.None,"Filtro vazio não persistiu.");
            ApplyPresetFilters(PresetFilterSettings.Default);PresetFiltersChanged(this,new());
            SetPresetCategory(ToneUse.Clean|ToneUse.Overdrive);Ensure(CurrentPresetCategory()==(ToneUse.Clean|ToneUse.Overdrive),"Categoria Multi perdeu os tipos originais.");
            BeginPresetChange(clean).GetAwaiter().GetResult();PresetName.Text="UI categoria manual";PresetCategoryBox.SelectedIndex=3;
            ApplyPresetFilters(new(PresetKinds.Clean));PresetFiltersChanged(this,new());SavePreset(this,new());
            var saved=_state.Presets.Single(p=>p.Name=="UI categoria manual");
            Ensure(saved.Usage==ToneUse.Distortion && !PresetBox.Items.Cast<PresetOption>().Any(p=>p.Name==saved.Name) && CurrentPresetText.Text.Contains("FORA DO FILTRO"),"Salvar categoria fora do filtro falhou.");
            Ensure(saved.Notes==null && CurrentTone()==cleanTone,"Salvar categoria alterou áudio ou inventou notas.");
            _state.Presets.Remove(saved);
        } finally {
            ApplyPresetFilters(filters);ReloadPresets();ApplyTone(tone);_activePresetName=active;_loadedPresetTone=snapshot;
            PresetCategoryBox.SelectedIndex=category;_loadedPresetCategoryIndex=loadedCategory;
            PresetBox.SelectedItem=PresetBox.Items.Cast<PresetOption>().FirstOrDefault(p=>p.Name==active);Persist();UpdatePresetDisplay();
        }
    }
}
