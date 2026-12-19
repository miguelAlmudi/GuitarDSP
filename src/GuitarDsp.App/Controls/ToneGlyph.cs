using System.Globalization;
using System.Windows;
using System.Windows.Media;
using GuitarDsp.Core.Storage;

namespace GuitarDsp.App.Controls;

/// <summary>Original static vector illustrations; cached and frozen, with no bitmap/network work.</summary>
public sealed class ToneGlyph : FrameworkElement
{
    public static readonly DependencyProperty KindProperty=DependencyProperty.Register(nameof(Kind),typeof(ToneItemKind),typeof(ToneGlyph),new FrameworkPropertyMetadata(ToneItemKind.Amp,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty UseProperty=DependencyProperty.Register(nameof(Use),typeof(ToneUse),typeof(ToneGlyph),new FrameworkPropertyMetadata(ToneUse.Unspecified,FrameworkPropertyMetadataOptions.AffectsRender));
    public static readonly DependencyProperty MatchProperty=DependencyProperty.Register(nameof(Match),typeof(bool),typeof(ToneGlyph),new FrameworkPropertyMetadata(false,FrameworkPropertyMetadataOptions.AffectsRender));
    public ToneItemKind Kind {get=>(ToneItemKind)GetValue(KindProperty);set=>SetValue(KindProperty,value);}
    public ToneUse Use {get=>(ToneUse)GetValue(UseProperty);set=>SetValue(UseProperty,value);}
    public bool Match {get=>(bool)GetValue(MatchProperty);set=>SetValue(MatchProperty,value);}
    public static readonly DependencyProperty CabinetSizeProperty=DependencyProperty.Register(nameof(CabinetSize),typeof(int),typeof(ToneGlyph),new FrameworkPropertyMetadata(4,FrameworkPropertyMetadataOptions.AffectsRender));
    public int CabinetSize {get=>(int)GetValue(CabinetSizeProperty);set=>SetValue(CabinetSizeProperty,value);}
    private static readonly Dictionary<(ToneItemKind,PresetKinds,bool,int),DrawingImage> Cache=[];
    public static Color Tint(ToneUse use)=>PresetFilterSettings.Kind(use) switch{
        PresetKinds.Clean=>Color.FromRgb(110,205,189),PresetKinds.Overdrive=>Color.FromRgb(239,179,91),
        PresetKinds.Distortion=>Color.FromRgb(238,115,105),PresetKinds.Fuzz=>Color.FromRgb(188,151,231),
        PresetKinds.Multi=>Color.FromRgb(122,175,231),_=>Color.FromRgb(164,172,181)};
    private DrawingImage Drawing()
    {
        int layout=Kind==ToneItemKind.Cabinet && CabinetSize is 0 or 1 or 2?CabinetSize:4;
        var key=(Kind,PresetFilterSettings.Kind(Use),Match,layout);if(Cache.TryGetValue(key,out var image))return image;
        var group=new DrawingGroup();using(var d=group.Open()){
            var tint=new SolidColorBrush(Tint(Use));var ink=new SolidColorBrush(Color.FromRgb(18,23,29));
            var panel=new SolidColorBrush(Color.FromRgb(47,55,65));var edge=new Pen(tint,1.5);var muted=new Pen(panel,1);
            void Rect(Brush b,Pen? p,double x,double y,double w,double h,double r=3)=>d.DrawRoundedRectangle(b,p,new Rect(x,y,w,h),r,r);
            void Speaker(double x,double y,double r){d.DrawEllipse(ink,edge,new Point(x,y),r,r);d.DrawEllipse(panel,null,new Point(x,y),r*.62,r*.62);d.DrawEllipse(tint,null,new Point(x,y),r*.18,r*.18);}
            if(Kind==ToneItemKind.Preset){
                Rect(ink,muted,3,7,66,46,5);
                for(int i=0;i<3;i++){Rect(panel,edge,9+i*19,13,15,33,3);d.DrawEllipse(tint,null,new Point(16.5+i*19,19),2,2);d.DrawEllipse(ink,edge,new Point(16.5+i*19,38),3,3);}
            } else if(Kind==ToneItemKind.Cabinet){
                Rect(panel,edge,12,3,48,54,4);Rect(ink,muted,16,7,40,46,2);
                if(Match){var path=Geometry.Parse("M20,30 L25,30 28,18 33,42 38,20 42,37 47,30 52,30");d.DrawGeometry(null,new Pen(tint,2),path);}
                else if(layout==0){d.DrawEllipse(null,edge,new Point(36,30),16,16);d.DrawLine(edge,new Point(24,42),new Point(48,18));}
                else if(layout==1)Speaker(36,30,16);
                else if(layout==2){Speaker(36,18,10);Speaker(36,42,10);}
                else{Speaker(26,19,8);Speaker(46,19,8);Speaker(26,41,8);Speaker(46,41,8);}
            } else if(PresetFilterSettings.Kind(Use)==PresetKinds.Clean){
                Rect(panel,edge,7,8,58,46,5);Rect(tint,null,11,12,50,7,1);Speaker(36,36,13);
                for(int i=0;i<4;i++)d.DrawEllipse(ink,null,new Point(17+i*10,15.5),1.4,1.4);
            } else {
                Rect(ink,muted,13,5,46,6,2);Rect(panel,edge,4,10,64,34,5);Rect(ink,null,9,14,54,17,2);
                for(int y=17;y<30;y+=4)d.DrawLine(muted,new Point(12,y),new Point(60,y));
                Rect(tint,null,9,33,54,6,1);for(int i=0;i<6;i++)d.DrawEllipse(ink,null,new Point(15+i*7,36),1.4,1.4);
                Rect(panel,edge,9,46,54,10,2);
                if(PresetFilterSettings.Kind(Use)==PresetKinds.Distortion)d.DrawGeometry(tint,null,Geometry.Parse("M38,16 L29,25 35,25 32,31 43,22 36,22 Z"));
            }
        }
        group.Freeze();image=new DrawingImage(group);image.Freeze();Cache[key]=image;return image;
    }
    protected override void OnRender(DrawingContext drawingContext)=>drawingContext.DrawImage(Drawing(),new Rect(0,0,ActualWidth,ActualHeight));
}
