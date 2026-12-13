using System.Windows;
using System.Windows.Controls;

namespace GuitarDsp.App.Controls;

/// <summary>Content-first row layout. Cards wrap at their preferred width and share free space.
/// Width is capped by the available viewport, never enforced as a child MinWidth.</summary>
public sealed class ResponsivePanel : Panel
{
    public static readonly DependencyProperty GapProperty=DependencyProperty.Register(nameof(Gap),typeof(double),typeof(ResponsivePanel),
        new FrameworkPropertyMetadata(12d,FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty ItemWidthProperty=DependencyProperty.RegisterAttached("ItemWidth",typeof(double),typeof(ResponsivePanel),
        new FrameworkPropertyMetadata(260d,FrameworkPropertyMetadataOptions.AffectsParentMeasure));
    public static readonly DependencyProperty GrowProperty=DependencyProperty.RegisterAttached("Grow",typeof(double),typeof(ResponsivePanel),
        new FrameworkPropertyMetadata(1d,FrameworkPropertyMetadataOptions.AffectsParentMeasure));
    public double Gap { get=>(double)GetValue(GapProperty);set=>SetValue(GapProperty,value); }
    public static double GetItemWidth(DependencyObject element)=>(double)element.GetValue(ItemWidthProperty);
    public static void SetItemWidth(DependencyObject element,double value)=>element.SetValue(ItemWidthProperty,value);
    public static double GetGrow(DependencyObject element)=>(double)element.GetValue(GrowProperty);
    public static void SetGrow(DependencyObject element,double value)=>element.SetValue(GrowProperty,value);
    private sealed record Item(UIElement Child,double Width);
    private sealed record Row(List<Item> Items,double Height);
    private readonly List<Row> _rows=[];
    private double _measuredWidth;
    private double Layout(double width)
    {
        width=Math.Max(1,width);_measuredWidth=width;_rows.Clear();
        double gap=Math.Max(0,Gap),height=0;
        var pending=new List<UIElement>();double used=0;
        void Finish()
        {
            if(pending.Count==0)return;
            double totalGrow=pending.Sum(x=>Math.Max(0,GetGrow(x)));
            double extra=Math.Max(0,width-used),rowHeight=0;
            var items=new List<Item>(pending.Count);
            foreach(var child in pending){
                double assigned=Math.Min(width,Math.Max(1,GetItemWidth(child)))+(totalGrow>0?extra*Math.Max(0,GetGrow(child))/totalGrow:0);
                child.Measure(new Size(assigned,double.PositiveInfinity));
                rowHeight=Math.Max(rowHeight,child.DesiredSize.Height);items.Add(new(child,assigned));
            }
            _rows.Add(new(items,rowHeight));height+=rowHeight;pending.Clear();used=0;
        }
        foreach(UIElement child in InternalChildren){
            if(child.Visibility==Visibility.Collapsed){child.Measure(new Size());continue;}
            double preferred=Math.Min(width,Math.Max(1,GetItemWidth(child)));
            if(pending.Count>0 && used+gap+preferred>width+.1)Finish();
            if(pending.Count>0)used+=gap;
            pending.Add(child);used+=preferred;
        }
        Finish();return height+Math.Max(0,_rows.Count-1)*gap;
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        double width=double.IsFinite(availableSize.Width)?availableSize.Width:1280;
        return new(width,Layout(width));
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        if(Math.Abs(finalSize.Width-_measuredWidth)>.1)Layout(finalSize.Width);
        double y=0,gap=Math.Max(0,Gap);
        foreach(var row in _rows){
            double x=0;
            foreach(var item in row.Items){item.Child.Arrange(new Rect(x,y,item.Width,row.Height));x+=item.Width+gap;}
            y+=row.Height+gap;
        }
        return finalSize;
    }
}
