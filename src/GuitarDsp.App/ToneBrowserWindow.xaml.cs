using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using GuitarDsp.Core.Storage;

namespace GuitarDsp.App;

public partial class ToneBrowserWindow : Window
{
    private readonly IReadOnlyList<ToneBrowserEntry> _entries;
    private bool _ready,_syncing;
    private PresetKinds _category=PresetKinds.All;
    private sealed record Category(PresetKinds Kind,string Name,int Count){public string DisplayName=>$"{Name} · {Count}";}
    private static readonly (PresetKinds,string)[] Categories=[(PresetKinds.All,"Todos"),(PresetKinds.Clean,"Limpo"),(PresetKinds.Overdrive,"Overdrive / Crunch"),(PresetKinds.Distortion,"Distorção"),(PresetKinds.Fuzz,"Fuzz"),(PresetKinds.Multi,"Multi / versátil"),(PresetKinds.Unclassified,"Sem tipo")];
    public ToneBrowserEntry? SelectedEntry {get;private set;}
    public ToneBrowserWindow(string heading,IReadOnlyList<ToneBrowserEntry> entries,string? current,ToneItemKind kind)
    {
        _entries=entries;InitializeComponent();Heading.Text=Title=heading;
        Explanation.Text=kind==ToneItemKind.Cabinet?"As categorias sugerem combinações: um IR pode aparecer em mais de um tipo. IRs não criam distorção. Match IR e experimentos são identificados nos detalhes.":
            kind==ToneItemKind.Preset?"Presets disponíveis pelos filtros do painel. Navegar aqui mantém o áudio atual; confirmar carrega o preset completo.":"Navegue por tipo, nome ou marca. Origem e licença aparecem nos detalhes; ícones são ilustrativos, não fotos dos equipamentos.";
        _ready=true;RefreshCategories();RefreshResults(current);Loaded+=(_,_)=>{SearchBox.Focus();if(Results.SelectedItem!=null)Results.ScrollIntoView(Results.SelectedItem);};
    }
    private void RefreshCategories()
    {
        var candidates=ToneBrowser.Filter(_entries,PresetKinds.All,SearchBox.Text);
        var categories=Categories.Select(c=>new Category(c.Item1,c.Item2,candidates.Count(e=>ToneBrowser.MatchesCategory(e,c.Item1)))).ToArray();
        _syncing=true;try{CategoryList.ItemsSource=CategoryCompact.ItemsSource=categories;CategoryList.SelectedItem=CategoryCompact.SelectedItem=categories.Single(c=>c.Kind==_category);}finally{_syncing=false;}
    }
    private void RefreshResults(string? preferred=null)
    {
        string? key=preferred ?? (Results.SelectedItem as ToneBrowserEntry)?.Key;
        var filtered=ToneBrowser.Filter(_entries,_category,SearchBox.Text);Results.ItemsSource=filtered;
        Results.SelectedItem=filtered.FirstOrDefault(e=>e.Key==key);ResultCount.Text=$"{filtered.Count} de {_entries.Count} opções · lista com rolagem";
        EmptyText.Visibility=filtered.Count==0?Visibility.Visible:Visibility.Collapsed;UpdateDetails();
    }
    private void SearchChanged(object sender,TextChangedEventArgs e){if(!_ready)return;RefreshCategories();RefreshResults();}
    private void ClearSearch(object sender,RoutedEventArgs e){SearchBox.Clear();SearchBox.Focus();}
    private void CategoryChanged(object sender,SelectionChangedEventArgs e){if(!_ready || _syncing || CategoryList.SelectedItem is not Category c)return;SetCategory(c.Kind);}
    private void CompactCategoryChanged(object sender,SelectionChangedEventArgs e){if(!_ready || _syncing || CategoryCompact.SelectedItem is not Category c)return;SetCategory(c.Kind);}
    private void SetCategory(PresetKinds kind){_category=kind;RefreshCategories();RefreshResults();}
    private void ResultChanged(object sender,SelectionChangedEventArgs e){if(_ready)UpdateDetails();}
    private void UpdateDetails()
    {
        var entry=Results.SelectedItem as ToneBrowserEntry;ApplyButton.IsEnabled=entry!=null;
        DetailName.Text=entry?.Name ?? "Escolha um timbre na lista";DetailText.Text=entry?.Details ?? "A busca e as categorias não alteram o som em uso. Escape ou Cancelar fecham sem aplicar.";
        DetailIcon.Kind=entry?.Kind ?? ToneItemKind.Preset;DetailIcon.Use=entry?.Use ?? ToneUse.Unspecified;DetailIcon.Match=entry?.IsMatch==true;
        DetailIcon.CabinetSize=entry?.CabinetSize ?? 4;
    }
    private void Confirm(object sender,RoutedEventArgs e){if(Results.SelectedItem is ToneBrowserEntry entry){SelectedEntry=entry;DialogResult=true;}}
    private void ConfirmDoubleClick(object sender,MouseButtonEventArgs e)
    {
        if(ItemsControl.ContainerFromElement(Results,e.OriginalSource as DependencyObject) is ListBoxItem && Results.SelectedItem!=null)Confirm(sender,e);
    }
    private void SearchKeyDown(object sender,KeyEventArgs e){if(e.Key==Key.Down && Results.Items.Count>0){Results.Focus();if(Results.SelectedIndex<0)Results.SelectedIndex=0;e.Handled=true;}}
    private void BrowserSizeChanged(object sender,SizeChangedEventArgs e)
    {
        if(CategoryColumn==null)return;bool narrow=ActualWidth<700;
        CategoryColumn.Width=new GridLength(narrow?0:185);CategorySidebar.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;CategoryCompact.Visibility=narrow?Visibility.Visible:Visibility.Collapsed;
    }
    internal void VerifyForSmoke()
    {
        if(!System.Windows.Controls.VirtualizingPanel.GetIsVirtualizing(Results))throw new InvalidOperationException("Virtualização ausente.");
        foreach(var category in Categories){SetCategory(category.Item1);if(Results.Items.Cast<ToneBrowserEntry>().Any(e=>!ToneBrowser.MatchesCategory(e,category.Item1)))throw new InvalidOperationException("Categoria incorreta.");}
        SetCategory(PresetKinds.All);SearchBox.Text="__nenhum_resultado__";if(Results.Items.Count!=0 || ApplyButton.IsEnabled)throw new InvalidOperationException("Busca vazia aceitou aplicar.");
        SearchBox.Clear();if(_entries.Count>0){Results.SelectedIndex=0;if(!ApplyButton.IsEnabled || DetailName.Text!=((ToneBrowserEntry)Results.SelectedItem).Name)throw new InvalidOperationException("Detalhes ausentes.");}
        double previous=Width;Width=540;UpdateLayout();if(CategoryCompact.Visibility!=Visibility.Visible || CategorySidebar.Visibility!=Visibility.Collapsed)throw new InvalidOperationException("Categoria compacta inacessível.");
        Width=previous;UpdateLayout();
        var visible=Results.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem;
        if(visible!=null && visible.ActualWidth>Results.ActualWidth+1)throw new InvalidOperationException("Resultado cortado.");
    }
    internal void ChooseForSmoke(string key,bool confirm)
    {
        SearchBox.Clear();SetCategory(PresetKinds.All);Results.SelectedItem=Results.Items.Cast<ToneBrowserEntry>().Single(e=>e.Key==key);
        if(confirm)Confirm(this,new RoutedEventArgs());else DialogResult=false;
    }
    internal async Task ExerciseWhileStreamingForSmokeAsync()
    {
        for(int n=0;n<12;n++){SetCategory(n%2==0?PresetKinds.All:PresetKinds.Distortion);SearchBox.Text=n%3==0?"Marshall":"";await Task.Delay(100);}
        SearchBox.Clear();SetCategory(PresetKinds.All);
    }
}
