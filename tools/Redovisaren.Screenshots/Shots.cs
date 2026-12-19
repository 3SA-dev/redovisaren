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

/// <summary>
/// The screenshots of a run: the program's window, on the page it shows now, drawn to PNG files. They are numbered in
/// the order they are taken, so that a new step does not mean numbering the later ones again by hand.
/// </summary>
/// <param name="main">The program, which the window shows.</param>
/// <param name="output">The folder of the files.</param>
internal sealed class Shots(MainViewModel main, string output)
{
    /// <summary>How many times a whole page is laid out before the tool stops, in case the page never stops growing.</summary>
    private const int MaxRounds = 10;

    private int _taken;

    /// <summary>
    /// Draws the window to a file with the next number and the name. With <paramref name="wholePage"/>, the window is
    /// drawn as tall as the page, so that a form that scrolls shows all of its fields.
    /// </summary>
    public void Take(string name, bool wholePage = false) => Save(name, Draw(wholePage));

    /// <summary>
    /// Draws a window that the program shows over its own, such as a question, to a file with the next number and the
    /// name. The window is as large as its content, as it is when it shows.
    /// </summary>
    public void Take(string name, Window dialog)
    {
        var page = ContentOf(dialog);
        page.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = page.DesiredSize;
        LayOut(page, size.Width, size.Height);
        Save(name, Render(page, size.Width, size.Height));
    }

    private void Save(string name, RenderTargetBitmap bitmap)
    {
        var path = Path.Combine(output, string.Create(CultureInfo.InvariantCulture, $"{++_taken:00}-{name}.png"));
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Wrote {path} ({bitmap.PixelWidth}x{bitmap.PixelHeight})"));
    }

    /// <summary>Draws the program's window, on the page it shows now.</summary>
    private RenderTargetBitmap Draw(bool wholePage)
    {
        var window = new MainWindow();

        // The window's size includes its title bar and frame, which the page does not get.
        var frame = SystemParameters.WindowNonClientFrameThickness;
        var width = window.Width - frame.Left - frame.Right;
        var height = window.Height - frame.Top - frame.Bottom;
        var page = ContentOf(window);
        page.DataContext = main;
        LayOut(page, width, height);
        if (wholePage)
        {
            height = LayOutWholePage(page, width, height);
        }

        return Render(page, width, height);
    }

    /// <summary>Takes a window's content out of the window, on the window's background, so that it is drawn without the window showing.</summary>
    private static Border ContentOf(Window window)
    {
        var content = (UIElement)window.Content;
        window.Content = null;
        return new Border { Background = SystemColors.WindowBrush, Child = content };
    }

    /// <summary>Draws a page that is laid out at a size, at 1.5 times the size, as on a screen with 150 % scaling.</summary>
    private static RenderTargetBitmap Render(UIElement page, double width, double height)
    {
        const double dpi = 96 * 1.5;
        var bitmap = new RenderTargetBitmap(
            (int)Math.Ceiling(width * dpi / 96),
            (int)Math.Ceiling(height * dpi / 96),
            dpi,
            dpi,
            PixelFormats.Pbgra32);
        bitmap.Render(page);
        return bitmap;
    }

    /// <summary>
    /// Lays out the page as tall as it needs to be, at least <paramref name="height"/>, and returns that height. One
    /// measure at an unlimited height is not always enough: a list that makes only the rows in sight settles some sizes,
    /// such as the heights of rows that wrap and the width its columns get beside a scroll bar, only when it is laid
    /// out. So the page is laid out at the measured height and measured again until it stops growing.
    /// </summary>
    private static double LayOutWholePage(UIElement page, double width, double height)
    {
        for (var round = 0; round < MaxRounds; round++)
        {
            page.Measure(new Size(width, double.PositiveInfinity));
            var grows = page.DesiredSize.Height > height;
            height = Math.Max(height, page.DesiredSize.Height);
            LayOut(page, width, height);
            if (!grows)
            {
                return height;
            }
        }

        throw new InvalidOperationException("The page kept growing each time it was laid out.");
    }

    /// <summary>Lays out the page at a size, and lets WPF finish what it does after a layout, such as filling lists.</summary>
    private static void LayOut(UIElement page, double width, double height)
    {
        page.Measure(new Size(width, height));
        page.Arrange(new Rect(0, 0, width, height));
        page.Dispatcher.Invoke(page.UpdateLayout, DispatcherPriority.Background);
    }
}
