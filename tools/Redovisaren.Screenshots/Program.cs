using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Redovisaren.App;

namespace Redovisaren.Screenshots;

/// <summary>
/// Usage: Redovisaren.Screenshots [output folder]. Writes one PNG per window, without showing
/// any window on screen.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var output = args.Length > 0 ? args[0] : "screenshots";
        Directory.CreateDirectory(output);

        // The program's own App, so that the windows get the same resources and styles as when
        // the program runs. It is never started, so no window opens.
        var app = new Redovisaren.App.App();
        app.InitializeComponent();

        Save(new MainWindow(), Path.Combine(output, "main-window.png"));
        return 0;
    }

    /// <summary>Lays out the window's content at the window's size and renders it to a PNG file.</summary>
    private static void Save(Window window, string path)
    {
        var width = window.Width;
        var height = window.Height;
        var content = (UIElement)window.Content;
        window.Content = null;

        var page = new Border
        {
            Background = SystemColors.WindowBrush,
            Child = content,
            Width = width,
            Height = height,
        };
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.UpdateLayout();

        const double dpi = 96 * 1.5;
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * dpi / 96),
            (int)Math.Ceiling(height * dpi / 96),
            dpi,
            dpi,
            PixelFormats.Pbgra32);
        bitmap.Render(page);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Wrote {path} ({bitmap.PixelWidth}x{bitmap.PixelHeight})"));
    }
}
