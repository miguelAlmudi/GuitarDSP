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
        if(BoardRoot==null || ViewportRoot==null)return;
        // Keep a readable design width. Viewbox uniformly fits both axes on smaller windows.
        BoardRoot.Width=Math.Clamp(ViewportRoot.ActualWidth,1280,1600);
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
    internal void VerifyCompactLayout()
    {
        UpdateLayout();
        var viewport=new Rect(new Point(),ViewportRoot.RenderSize);
        var required=new FrameworkElement[]{CompressorCard,PitchCard,FilterCard,AmpCard,GatePanel,ModulationCard,TremoloCard,ChorusCard,DelayCard,ReverbCard,CabPanel,PresetsRow,StatsText,PerformanceText,StartButton,ChainText};
        foreach(var card in required){
            var bounds=card.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(card.RenderSize));
            if(bounds.Left<-.5 || bounds.Top<-.5 || bounds.Right>viewport.Right+.5 || bounds.Bottom>viewport.Bottom+.5)
                throw new InvalidOperationException("Painel fora da tela: "+card.Name+" "+bounds+" viewport "+viewport);
        }
        var knobs=Descendants<AmpKnob>(BoardRoot).ToArray();
        if(knobs.Length!=40 || Descendants<Slider>(BoardRoot).Any())throw new InvalidOperationException("Controles do pedalboard incompletos.");
        foreach(var knob in knobs){
            var bounds=knob.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(knob.RenderSize));
            if(bounds.Left<0 || bounds.Right>viewport.Right+.5 || bounds.Bottom>viewport.Bottom+.5 || bounds.Width<42 || bounds.Height<52)
                throw new InvalidOperationException("Potenciômetro cortado ou pequeno demais: "+knob.Name+" "+bounds);
            // Detect overlap with adjacent controls in the same bank, not just viewport clipping.
            var parent=VisualTreeHelper.GetParent(knob);
            var at=knob.TransformToAncestor((Visual)parent).TransformBounds(new Rect(knob.RenderSize));
            if(at.Right>((FrameworkElement)parent).ActualWidth+.5)throw new InvalidOperationException("Banco de knobs cortado: "+knob.Name);
        }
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
        var amp=AmpCard.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(AmpCard.RenderSize));
        var post=ModulationPanel.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(ModulationPanel.RenderSize));
        var cab=CabPanel.TransformToAncestor(ViewportRoot).TransformBounds(new Rect(CabPanel.RenderSize));
        if(amp.Bottom>post.Top+.5 || post.Bottom>cab.Top+.5)throw new InvalidOperationException("Ordem visual incorreta.");
        double previousWidth=Width,previousHeight=Height;
        Width=Math.Min(1440,previousWidth+120);Height=Math.Min(980,previousHeight+80);UpdateLayout();
        if(Math.Abs(BoardRoot.Width-Math.Clamp(ViewportRoot.ActualWidth,1280,1600))>.5)
            throw new InvalidOperationException("Board não acompanhou redimensionamento.");
        Width=previousWidth;Height=previousHeight;UpdateLayout();
        if(Math.Abs(BoardRoot.Width-Math.Clamp(ViewportRoot.ActualWidth,1280,1600))>.5)
            throw new InvalidOperationException("Board não restaurou o tamanho.");
        string? report=Environment.GetEnvironmentVariable("GUITARDSP_UI_REPORT");
        if(!string.IsNullOrWhiteSpace(report))File.WriteAllText(report,$"Viewport: {viewport.Width:0}x{viewport.Height:0} DIP; board {BoardRoot.ActualWidth:0}x{BoardRoot.ActualHeight:0}; scale {BoardFit.ActualWidth/BoardRoot.ActualWidth:F3}; 40 knobs in bounds; chorus/delay/reverb automation + persistence, overlays and live resize passed.");
    }
}
