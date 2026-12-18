using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using GuitarDsp.App.Controls;

namespace GuitarDsp.App;

public partial class MainWindow
{
    private void BoardSizeChanged(object sender,SizeChangedEventArgs e)=>UpdateBoardLayout();
    private void UpdateBoardLayout()
    {
        if(ViewportRoot==null || HeaderStack==null || TunerPanel==null || DiagnosticsPanel==null)return;
        double width=Math.Max(280,ViewportRoot.ActualWidth-24),top=HeaderStack.ActualHeight+8;
        TunerPanel.Width=Math.Min(780,width);DiagnosticsPanel.Width=Math.Min(900,width);
        TunerPanel.Margin=DiagnosticsPanel.Margin=new Thickness(0,top,0,0);
        TunerPanel.MaxHeight=DiagnosticsPanel.MaxHeight=Math.Max(180,ViewportRoot.ActualHeight-top-8);
    }
    private bool CloseBoardOverlay()
    {
        if(_tunerActive){SetTunerActive(false);return true;}
        if(DiagnosticsPanel.Visibility==Visibility.Visible){DiagnosticsPanel.Visibility=Visibility.Collapsed;return true;}
        return false;
    }
    private void ToggleDiagnostics(object sender,RoutedEventArgs e)
    {
        bool show=DiagnosticsPanel.Visibility!=Visibility.Visible;
        if(show && _tunerActive)SetTunerActive(false);
        DiagnosticsPanel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
    }
    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject
    {
        for(int n=0;n<VisualTreeHelper.GetChildrenCount(root);n++){
            var child=VisualTreeHelper.GetChild(root,n);
            if(child is T item)yield return item;
            foreach(var nested in Descendants<T>(child))yield return nested;
        }
    }
    private void VerifyResponsiveBounds()
    {
        UpdateLayout();
        var content=new Rect(BoardRoot.RenderSize);
        foreach(var card in new FrameworkElement[]{AudioCard,CompressorCard,PitchCard,DropCard,DigitalTuningCard,WahCard,FilterCard,AmpCard,GatePanel,ModulationCard,TremoloCard,ChorusCard,DelayCard,ReverbCard,CabPanel,PresetsRow,StatsText,PerformanceText}){
            var bounds=card.TransformToAncestor(BoardRoot).TransformBounds(new Rect(card.RenderSize));
            if(bounds.Left<-.5 || bounds.Right>content.Right+.5 || bounds.Bottom>content.Bottom+.5)
                throw new InvalidOperationException("Controle cortado no board: "+card.Name+" "+bounds+" content "+content);
        }
        var display=ProcessingCard.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(ProcessingCard.RenderSize));
        if(display.Left<-.5 || display.Right>ViewportRoot.ActualWidth+.5 || display.Bottom>HeaderStack.ActualHeight+.5)throw new InvalidOperationException("Mostrador fora do cabeçalho.");
        if(BoardScroll.ExtentWidth>BoardScroll.ViewportWidth+1)throw new InvalidOperationException("Rolagem horizontal inesperada.");
        var knobs=Descendants<AmpKnob>(BoardRoot).ToArray();
        if(knobs.Length!=50 || Descendants<Slider>(BoardRoot).Any())throw new InvalidOperationException("Controles incompletos.");
        foreach(var knob in knobs){
            var bounds=knob.TransformToAncestor(BoardRoot).TransformBounds(new Rect(knob.RenderSize));
            var parent=(FrameworkElement)VisualTreeHelper.GetParent(knob);
            var local=knob.TransformToAncestor(parent).TransformBounds(new Rect(knob.RenderSize));
            if(bounds.Left<0 || bounds.Right>content.Right+.5 || local.Right>parent.ActualWidth+.5 ||
                Math.Abs(bounds.Width-76)>.5 || Math.Abs(bounds.Height-96)>.5)
                throw new InvalidOperationException("Knob cortado ou redimensionado: "+knob.Name+" "+bounds);
        }
        foreach(var panel in Descendants<ResponsivePanel>(BoardRoot)){
            var children=panel.Children.Cast<FrameworkElement>().Where(c=>c.Visibility==Visibility.Visible).ToArray();
            for(int a=0;a<children.Length;a++)for(int b=a+1;b<children.Length;b++){
                var first=children[a].TransformToAncestor(panel).TransformBounds(new Rect(children[a].RenderSize));
                var second=children[b].TransformToAncestor(panel).TransformBounds(new Rect(children[b].RenderSize));
                first.Inflate(-.5,-.5);second.Inflate(-.5,-.5);
                if(first.IntersectsWith(second))throw new InvalidOperationException("Cartões sobrepostos: "+children[a].Name+" / "+children[b].Name);
            }
        }
        var action=StartButton.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(StartButton.RenderSize));
        if(action.Right>ViewportRoot.ActualWidth+.5 || action.Bottom>HeaderStack.ActualHeight+.5)
            throw new InvalidOperationException("Botão monitor fora do cabeçalho.");
        foreach(var control in new FrameworkElement[]{PreviousPresetButton,CurrentPresetText,NextPresetButton}){
            var bounds=control.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(control.RenderSize));
            if(bounds.Left<-.5 || bounds.Right>ViewportRoot.ActualWidth+.5 || bounds.Bottom>HeaderStack.ActualHeight+.5)
                throw new InvalidOperationException("Navegação de presets fora do cabeçalho.");
        }
    }
    internal void ScrollBoardToEndForSmoke(){BoardScroll.ScrollToEnd();UpdateLayout();}
    internal void VerifyCompactLayout()
    {
        VerifyResponsiveBounds();
        ScrollBoardToEndForSmoke();
        var presets=PresetsRow.TransformToAncestor(BoardScroll).TransformBounds(new Rect(PresetsRow.RenderSize));
        if(presets.Top<-.5 || presets.Bottom>BoardScroll.ViewportHeight+1)throw new InvalidOperationException("Presets inacessíveis ao rolar.");
        BoardScroll.ScrollToTop();UpdateLayout();
        var untouched=CurrentTone();StartButton.Focus();
        GainSlider.RaiseEvent(new System.Windows.Input.MouseWheelEventArgs(System.Windows.Input.Mouse.PrimaryDevice,Environment.TickCount,-120){RoutedEvent=System.Windows.Input.Mouse.MouseWheelEvent});
        UpdateLayout();
        if(CurrentTone()!=untouched || BoardScroll.ScrollableHeight>0 && BoardScroll.VerticalOffset<=0)
            throw new InvalidOperationException("Roda em knob sem foco alterou timbre ou não rolou o painel.");
        BoardScroll.ScrollToTop();UpdateLayout();
        var viewport=new Rect(new Point(),ViewportRoot.RenderSize);
        var old=CurrentTone();
        ChorusEnabled.IsChecked=DelayEnabled.IsChecked=ReverbEnabled.IsChecked=true;
        foreach(var pair in new[]{(ChorusRate,1.7),(ChorusDepth,4.2),(ChorusMix,39.0),(DelayTime,475.0),(DelayFeedback,43.0),(DelayMix,29.0),(ReverbDecay,2.7),(ReverbMix,31.0)}){
            var peer=(IRangeValueProvider)FrameworkElementAutomationPeer.CreatePeerForElement(pair.Item1).GetPattern(PatternInterface.RangeValue)!;
            peer.SetValue(pair.Item2);
            if(Math.Abs(pair.Item1.Value-pair.Item2)>1e-5)throw new InvalidOperationException("Acesso ao novo potenciômetro falhou.");
        }
        var tone=CurrentTone();Persist();ApplyTone(old);ApplyTone(tone);
        if(CurrentTone()!=tone || _store.Load().LastTone!=tone)throw new InvalidOperationException("Knobs de ambiência perderam parâmetros no preset.");
        ApplyTone(old);
        SetTunerActive(true);UpdateLayout();
        var tuner=TunerPanel.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(TunerPanel.RenderSize));
        if(tuner.Left<0 || tuner.Right>viewport.Right || tuner.Bottom>viewport.Bottom)throw new InvalidOperationException("Afinador fora da janela.");
        ToggleDiagnostics(this,new RoutedEventArgs());UpdateLayout();
        if(_tunerActive || DiagnosticsPanel.Visibility!=Visibility.Visible)throw new InvalidOperationException("Painéis sobrepostos.");
        var diagnostics=DiagnosticsPanel.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(DiagnosticsPanel.RenderSize));
        if(diagnostics.Left<0 || diagnostics.Right>viewport.Right || diagnostics.Bottom>viewport.Bottom)throw new InvalidOperationException("Diagnóstico fora da janela.");
        var escape=new System.Windows.Input.KeyEventArgs(System.Windows.Input.Keyboard.PrimaryDevice,PresentationSource.FromVisual(this)!,Environment.TickCount,System.Windows.Input.Key.Escape){RoutedEvent=System.Windows.Input.Keyboard.PreviewKeyDownEvent};
        RaiseEvent(escape);
        if(!escape.Handled || DiagnosticsPanel.Visibility!=Visibility.Collapsed)throw new InvalidOperationException("Escape não fechou o painel.");

        var amp=AmpCard.TransformToAncestor(BoardRoot).TransformBounds(new Rect(AmpCard.RenderSize));
        var post=ModulationPanel.TransformToAncestor(BoardRoot).TransformBounds(new Rect(ModulationPanel.RenderSize));
        var cab=CabPanel.TransformToAncestor(BoardRoot).TransformBounds(new Rect(CabPanel.RenderSize));
        if(amp.Bottom>post.Top+.5 || post.Bottom>cab.Top+.5)throw new InvalidOperationException("Ordem dos efeitos incorreta.");
        var savedTone=CurrentTone();var originalKnobs=Descendants<AmpKnob>(BoardRoot).ToArray();
        double previousWidth=Width,previousHeight=Height;
        Width=previousWidth>=1000?700:1500;Height=Math.Max(620,Math.Min(previousHeight,900));UpdateLayout();
        VerifyResponsiveBounds();
        if(CurrentTone()!=savedTone || !Descendants<AmpKnob>(BoardRoot).SequenceEqual(originalKnobs))throw new InvalidOperationException("Resize perdeu parâmetros ou recriou controles.");
        Width=previousWidth;Height=previousHeight;UpdateLayout();VerifyResponsiveBounds();
        string? report=Environment.GetEnvironmentVariable("GUITARDSP_UI_REPORT");
        if(!string.IsNullOrWhiteSpace(report))File.WriteAllText(report,$"Viewport {ViewportRoot.ActualWidth:0}x{ViewportRoot.ActualHeight:0} DIP; board {BoardRoot.ActualWidth:0}x{BoardRoot.ActualHeight:0}; vertical scroll {BoardScroll.ScrollableHeight:0}; 50 knobs 76x96 DIP unscaled; reflow, scroll reachability, no overlap, preset preservation, overlays, pitch/drop/wah LEDs and independent keys, digital tuning compatibility/presets and processing display, preset arrows/full-panel load/circular wrap/editor guards/missing-file preservation, preset type filters/hidden-active/empty list/manual categories/band library, live resize passed.");
    }
}
