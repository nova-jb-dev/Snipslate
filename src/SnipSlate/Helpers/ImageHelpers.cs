using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Rectangle = System.Drawing.Rectangle;

namespace SnipSlate.Helpers;

public static class ImageHelpers
{
    public static BitmapSource ToBitmapSource(Bitmap bitmap)
    {
        var data = bitmap.LockBits(
            new Rectangle(0, 0, bitmap.Width, bitmap.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppPArgb);

        try
        {
            var source = BitmapSource.Create(
                data.Width,
                data.Height,
                96,
                96,
                PixelFormats.Pbgra32,
                null,
                data.Scan0,
                data.Stride * data.Height,
                data.Stride);
            source.Freeze();
            return source;
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }

    public static BitmapImage LoadBitmapImageUnlocked(string filePath)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(filePath, UriKind.Absolute);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }

    public static void SaveBitmapSourceAsPng(BitmapSource source, string path)
    {
        DateTime? existingCreationUtc = File.Exists(path) ? File.GetCreationTimeUtc(path) : null;
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(source));
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            encoder.Save(fs);
        }
        if (existingCreationUtc.HasValue)
        {
            try { File.SetCreationTimeUtc(path, existingCreationUtc.Value); } catch { }
        }
    }

    /// <summary>
    /// Creates a crisp black-and-white tiled checkerboard brush for selection borders.
    /// </summary>
    public static DrawingBrush CreateCheckerboardBorderBrush(int cellSize = 5)
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, cellSize * 2, cellSize * 2))));
        group.Children.Add(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, cellSize, cellSize))));
        group.Children.Add(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(cellSize, cellSize, cellSize, cellSize))));

        var brush = new DrawingBrush(group)
        {
            TileMode = TileMode.Tile,
            Viewport = new Rect(0, 0, cellSize * 2, cellSize * 2),
            ViewportUnits = BrushMappingMode.Absolute
        };
        brush.Freeze();
        return brush;
    }

    public static Color ParseHexColor(string hex, Color fallback)
    {
        try
        {
            return (Color)System.Windows.Media.ColorConverter.ConvertFromString(hex);
        }
        catch
        {
            return fallback;
        }
    }
}
