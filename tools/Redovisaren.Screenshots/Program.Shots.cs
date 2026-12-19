using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Redovisaren.App;
using Redovisaren.App.ViewModels;

namespace Redovisaren.Screenshots;

// Drawing the program's window to PNG files.
internal static partial class Program
{
    /// <summary>
    /// The screenshots of a run, numbered in the order they are taken, so that a new step does not mean numbering the
    /// later ones again by hand.
    /// </summary>
    private sealed class Shots(MainViewModel main, string output)
    {
        private int _taken;

        /// <summary>Draws the window as <see cref="Save"/> does, to a file with the next number and the name.</summary>
        public void Take(string name, bool wholePage = false) =>
            Save(main, output, string.Create(CultureInfo.InvariantCulture, $"{++_taken:00}-{name}.png"), wholePage);
    }

    /// <summary>
    /// Draws the program's window, on the page it shows now, to a PNG file. With <paramref name="wholePage"/>,
    /// the window is drawn as tall as the page, so that a form that scrolls shows all of its fields.
    /// </summary>
    private static void Save(MainViewModel main, string output, string name, bool wholePage = false)
    {
        var window = new MainWindow();

        // The window's size includes its title bar and frame, which the page does not get.
        var frame = SystemParameters.WindowNonClientFrameThickness;
        var width = window.Width - frame.Left - frame.Right;
        var height = window.Height - frame.Top - frame.Bottom;
        var content = (UIElement)window.Content;
        window.Content = null;

        var page = new Border
        {
            Background = SystemColors.WindowBrush,
            Child = content,
            DataContext = main,
        };
        LayOut(page, width, height);
        if (wholePage)
        {
            page.Measure(new Size(width, double.PositiveInfinity));
            height = Math.Max(height, page.DesiredSize.Height);
            LayOut(page, width, height);
        }

        const double dpi = 96 * 1.5;
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * dpi / 96),
            (int)Math.Ceiling(height * dpi / 96),
            dpi,
            dpi,
            PixelFormats.Pbgra32);
        bitmap.Render(page);

        var path = Path.Combine(output, name);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Wrote {path} ({bitmap.PixelWidth}x{bitmap.PixelHeight})"));
    }

    /// <summary>Lays out the page at a size, and lets WPF finish what it does after a layout, such as filling lists.</summary>
    private static void LayOut(UIElement page, double width, double height)
    {
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.Dispatcher.Invoke(page.UpdateLayout, DispatcherPriority.Background);
    }
}
