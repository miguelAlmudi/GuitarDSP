using System.Windows;
using GuitarDsp.Core.Storage;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private ToneBrowserEntry[] _ampEntries=[],_cabEntries=[];
    private ToneBrowserEntry[] _presetEntries=[];
    private Action<ToneBrowserWindow>? _browserSmokeAction;
    private static ToneBrowserEntry BrowserItem(LibraryItem item)=>new(item.FileName,item.Name,item.SuggestedUse,item.IsCabinet?ToneItemKind.Cabinet:ToneItemKind.Amp,item.MenuDetails,
        item.Details?.Split('\n')[0] ?? (item.IsCabinet?"IR externo ou integrado":"Modelo externo ou integrado"));
    private ToneBrowserEntry BrowserPreset(PresetOption item)
    {
        string amp=ModelBox.Items.Cast<LibraryItem>().FirstOrDefault(a=>a.FileName==(item.Preset.Tone.Model ?? ""))?.Name ?? "AMP ausente";
        string cab=IrBox.Items.Cast<LibraryItem>().FirstOrDefault(a=>a.FileName==(item.Preset.Tone.Ir ?? ""))?.Name ?? "IR ausente";
        return new(item.Name,item.Name,item.SuggestedUse,ToneItemKind.Preset,item.MenuDetails+"\nAMP: "+amp+"\nIR: "+cab,"AMP: "+amp+" · IR: "+cab);
    }
    private void RefreshLibraryButtons()
    {
        if(AmpBrowseButton==null || CabBrowseButton==null)return;
        AmpBrowseButton.Item=ModelBox.SelectedItem is LibraryItem a?_ampEntries.FirstOrDefault(e=>e.Key==a.FileName):null;
        CabBrowseButton.Item=IrBox.SelectedItem is LibraryItem c?_cabEntries.FirstOrDefault(e=>e.Key==c.FileName):null;
    }
    private void RefreshPresetButton(){if(PresetBrowseButton!=null)PresetBrowseButton.Item=PresetBox.SelectedItem is PresetOption p?_presetEntries.FirstOrDefault(e=>e.Key==p.Name):null;}
    private ToneBrowserEntry? ChooseTone(string title,ToneBrowserEntry[] entries,string? current,ToneItemKind kind)
    {
        var dialog=new ToneBrowserWindow(title,entries,current,kind){Owner=this,Width=Math.Clamp(ActualWidth*.9,500,1100),Height=Math.Clamp(ActualHeight*.9,540,800)};
        dialog.Width=Math.Min(dialog.Width,SystemParameters.WorkArea.Width-24);dialog.Height=Math.Min(dialog.Height,SystemParameters.WorkArea.Height-24);
        if(_browserSmokeAction is {} action)dialog.Loaded+=(_,_)=>dialog.Dispatcher.BeginInvoke(new Action(()=>action(dialog)));
        return dialog.ShowDialog()==true?dialog.SelectedEntry:null;
    }
    private void BrowseAmps(object sender,RoutedEventArgs e)
    {
        if(_busy || _engine!=null)return;
        var choice=ChooseTone("Amplificadores",_ampEntries,(ModelBox.SelectedItem as LibraryItem)?.FileName,ToneItemKind.Amp);
        if(choice!=null)ModelBox.SelectedItem=ModelBox.Items.Cast<LibraryItem>().Single(i=>i.FileName==choice.Key);
    }
    private void BrowseCabs(object sender,RoutedEventArgs e)
    {
        if(_busy || _engine!=null)return;
        var choice=ChooseTone("Caixas / IR",_cabEntries,(IrBox.SelectedItem as LibraryItem)?.FileName,ToneItemKind.Cabinet);
        if(choice!=null)IrBox.SelectedItem=IrBox.Items.Cast<LibraryItem>().Single(i=>i.FileName==choice.Key);
    }
    private async void BrowsePresets(object sender,RoutedEventArgs e)
    {
        if(_busy || _closing)return;
        var choice=ChooseTone("Presets",_presetEntries,(PresetBox.SelectedItem as PresetOption)?.Name,ToneItemKind.Preset);
        if(choice!=null)await BeginPresetChange(PresetBox.Items.Cast<PresetOption>().Single(p=>p.Name==choice.Key));
    }
    private void VerifyLibraryBrowserForSmoke()
    {
        var unchanged=CurrentTone();
        foreach(var (name,entries,kind) in new[]{("amps",_ampEntries,ToneItemKind.Amp),("cabs",_cabEntries,ToneItemKind.Cabinet),("presets",PresetBox.Items.Cast<PresetOption>().Select(BrowserPreset).ToArray(),ToneItemKind.Preset)}){
            var dialog=new ToneBrowserWindow(kind==ToneItemKind.Amp?"Amplificadores":kind==ToneItemKind.Cabinet?"Caixas / IR":"Presets",entries,null,kind){Owner=this,Width=Math.Min(1000,Width),Height=Math.Min(720,Height)};
            dialog.Show();dialog.UpdateLayout();dialog.VerifyForSmoke();
            string? folder=Environment.GetEnvironmentVariable("GUITARDSP_BROWSER_PREVIEW");
            if(!string.IsNullOrWhiteSpace(folder))SaveBrowserPreview(dialog,System.IO.Path.Combine(folder,"browser-"+name+".png"));
            dialog.Close();if(CurrentTone()!=unchanged)throw new InvalidOperationException("Explorar biblioteca alterou o áudio.");
        }
        if(AmpBrowseButton.Item?.Key!=(ModelBox.SelectedItem as LibraryItem)?.FileName || CabBrowseButton.Item?.Key!=(IrBox.SelectedItem as LibraryItem)?.FileName)
            throw new InvalidOperationException("Seletores não acompanham o painel.");
        var oldCursor=PresetBox.SelectedItem;string? oldName=_activePresetName;var oldSnapshot=_loadedPresetTone;string oldEditor=PresetName.Text;
        int oldCategory=PresetCategoryBox.SelectedIndex,oldLoadedCategory=_loadedPresetCategoryIndex;
        try {
            var amp=_ampEntries.First(e=>e.Use==ToneUse.Distortion);
            _browserSmokeAction=d=>d.ChooseForSmoke(amp.Key,false);BrowseAmps(this,new RoutedEventArgs());
            if(CurrentTone()!=unchanged)throw new InvalidOperationException("Cancelar seletor alterou o timbre.");
            _browserSmokeAction=d=>d.ChooseForSmoke(amp.Key,true);BrowseAmps(this,new RoutedEventArgs());
            if(CurrentTone().Model!=amp.Key || AmpBrowseButton.Item?.Key!=amp.Key)throw new InvalidOperationException("Confirmação de AMP não atualizou o painel.");
            var cab=_cabEntries.First(e=>e.IsMatch);_browserSmokeAction=d=>d.ChooseForSmoke(cab.Key,true);BrowseCabs(this,new RoutedEventArgs());
            if(CurrentTone().Ir!=cab.Key || CabBrowseButton.Item?.Key!=cab.Key)throw new InvalidOperationException("Confirmação de IR não atualizou o painel.");
            var preset=PresetBox.Items.Cast<PresetOption>().First(p=>p.Name.StartsWith("HG ",StringComparison.Ordinal));
            _browserSmokeAction=d=>d.ChooseForSmoke(preset.Name,true);BrowsePresets(this,new RoutedEventArgs());
            if(PresetNavigation.Normalize(CurrentTone())!=PresetNavigation.Normalize(preset.Preset.Tone) || PresetBrowseButton.Item?.Key!=preset.Name)
                throw new InvalidOperationException("Confirmação de preset não carregou o painel completo.");
        } finally {
            _browserSmokeAction=null;ApplyTone(unchanged);PresetBox.SelectedItem=oldCursor;_activePresetName=oldName;_loadedPresetTone=oldSnapshot;PresetName.Text=oldEditor;
            PresetCategoryBox.SelectedIndex=oldCategory;_loadedPresetCategoryIndex=oldLoadedCategory;Persist();UpdatePresetDisplay();
        }
    }
    private static void SaveBrowserPreview(ToneBrowserWindow dialog,string path)
    {
        var root=(FrameworkElement)dialog.Content;var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
        var visual=new System.Windows.Media.DrawingVisual();using(var drawing=visual.RenderOpen())drawing.DrawRectangle(new System.Windows.Media.VisualBrush(root),null,new Rect(root.RenderSize));bitmap.Render(visual);
        var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using var file=System.IO.File.Create(path);encoder.Save(file);
    }
}
