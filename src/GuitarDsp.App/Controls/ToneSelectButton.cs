using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using GuitarDsp.Core.Storage;

namespace GuitarDsp.App.Controls;

public sealed class ToneSelectButton : Button
{
    public static readonly DependencyProperty ItemProperty=DependencyProperty.Register(nameof(Item),typeof(ToneBrowserEntry),typeof(ToneSelectButton),new PropertyMetadata(null,(o,e)=>((ToneSelectButton)o).Refresh()));
    public ToneBrowserEntry? Item {get=>(ToneBrowserEntry?)GetValue(ItemProperty);set=>SetValue(ItemProperty,value);}
    private readonly ToneGlyph _icon=new(){Width=42,Height=35,Margin=new Thickness(0,0,9,0)};
    private readonly TextBlock _name=new(){TextTrimming=TextTrimming.CharacterEllipsis,FontWeight=FontWeights.SemiBold};
    private readonly TextBlock _type=new(){FontSize=10,Foreground=Brushes.LightSteelBlue};
    public ToneSelectButton()
    {
        SetResourceReference(StyleProperty,typeof(Button));Padding=new Thickness(7,3,9,3);MinHeight=43;
        HorizontalContentAlignment=HorizontalAlignment.Stretch;
        var grid=new Grid();grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new(){Width=GridLength.Auto});
        grid.Children.Add(_icon);var labels=new StackPanel{VerticalAlignment=VerticalAlignment.Center};labels.Children.Add(_name);labels.Children.Add(_type);Grid.SetColumn(labels,1);grid.Children.Add(labels);
        var arrow=new TextBlock{Text="▾",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};Grid.SetColumn(arrow,2);grid.Children.Add(arrow);
        // The shared Button template centres content; stretch its content grid to the assigned width.
        grid.SetBinding(WidthProperty,new System.Windows.Data.Binding(nameof(ActualWidth)){Source=this,Converter=new ContentWidth()});
        Content=grid;Refresh();
    }
    private void Refresh()
    {
        _name.Text=Item?.Name ?? "Escolher na biblioteca…";_type.Text=Item?.CategoryLabel ?? "Abrir categorias e busca";
        _icon.Kind=Item?.Kind ?? ToneItemKind.Preset;_icon.Use=Item?.Use ?? ToneUse.Unspecified;_icon.Match=Item?.IsMatch==true;
        _icon.CabinetSize=Item?.CabinetSize ?? 4;
        ToolTip=Item?.Details ?? "Abrir seletor de timbres";System.Windows.Automation.AutomationProperties.SetName(this,_name.Text);
    }
    private sealed class ContentWidth : System.Windows.Data.IValueConverter
    {
        public object Convert(object value,Type t,object p,System.Globalization.CultureInfo c)=>Math.Max(0,(double)value-26);
        public object ConvertBack(object value,Type t,object p,System.Globalization.CultureInfo c)=>throw new NotSupportedException();
    }
}
