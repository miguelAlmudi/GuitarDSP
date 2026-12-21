using System.Windows;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace GuitarDsp.App;
public partial class App : Application
{
    // Default smoke check starts no audio; hardware preset check is explicit,
    // isolated and muted. Neither path saves captured audio.
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        bool smoke = e.Args.Length == 2 && e.Args[0] == "--smoke-test";
        if (smoke && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("GUITARDSP_DATA_DIR"))) { Shutdown(2); return; }
        var window = new MainWindow(); MainWindow = window;
        if(smoke) {
            window.WindowState=WindowState.Normal;
            string[] dimensions=(Environment.GetEnvironmentVariable("GUITARDSP_UI_SIZE") ?? "1366x728").Split('x');
            if(dimensions.Length==2 && int.TryParse(dimensions[0],out int width) && int.TryParse(dimensions[1],out int height)){
                window.Width=Math.Clamp(width,520,2560);window.Height=Math.Clamp(height,560,1440);
            }
        }
        window.Show();
        if (smoke) {
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(async () => {
                try {
                    window.VerifyUiForSmoke();
                    await window.VerifyRecorderRecoveryForSmokeAsync();
                    if(Environment.GetEnvironmentVariable("GUITARDSP_UI_PRESET_AUDIO")=="1")await window.VerifyPresetAudioForSmokeAsync();
                    if(Environment.GetEnvironmentVariable("GUITARDSP_UI_SCROLL")=="end")window.ScrollBoardToEndForSmoke();
                    window.UpdateLayout();
                    var content = (FrameworkElement)window.Content;
                    var bitmap = new RenderTargetBitmap((int)content.ActualWidth, (int)content.ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    // Render in local coordinates: the root's layout margin must not crop
                    // the right/bottom edges of a smoke-test screenshot.
                    var visual = new DrawingVisual();
                    using (var drawing = visual.RenderOpen())
                        drawing.DrawRectangle(new VisualBrush(content), null, new Rect(0, 0, content.ActualWidth, content.ActualHeight));
                    bitmap.Render(visual);
                    var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
                    using var file = File.Create(Path.GetFullPath(e.Args[1])); encoder.Save(file);
                    window.Close();
                } catch (Exception ex) { File.WriteAllText(Path.GetFullPath(e.Args[1]) + ".error.txt", ex.ToString()); Shutdown(1); }
            }));
        }
    }
}
