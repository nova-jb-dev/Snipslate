using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using SnipSlate.Services;

namespace SnipSlate.Views;

public class GalleryCardViewModel
{
    public required string FilePath { get; init; }
    public required string FileName { get; init; }
    public required string Subtitle { get; init; }
    public required MediaKind Kind { get; init; }
    public BitmapSource? Thumbnail { get; init; }
    public Visibility ImageVisibility => Kind == MediaKind.Image ? Visibility.Visible : Visibility.Collapsed;
    public Visibility VideoVisibility => Kind == MediaKind.Video ? Visibility.Visible : Visibility.Collapsed;
}

public partial class LibraryWindow : Window
{
    private readonly CaptureStorageService _storage;
    private List<MediaItem> _allItems = new();

    public string? SelectedFilePath { get; private set; }

    public LibraryWindow(CaptureStorageService storage)
    {
        InitializeComponent();
        SnipSlate.Native.Win32Native.EnableDarkTitleBar(this);
        _storage = storage;
        Loaded += (_, _) => LoadItems();
    }

    private void LoadItems()
    {
        _allItems = _storage.GetAllLibraryItems();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        if (GalleryItems is null) return;

        var query = SearchBox?.Text?.Trim() ?? string.Empty;
        IEnumerable<MediaItem> filtered = _allItems;

        if (FilterPhotos?.IsChecked == true) filtered = filtered.Where(i => i.Kind == MediaKind.Image);
        else if (FilterVideos?.IsChecked == true) filtered = filtered.Where(i => i.Kind == MediaKind.Video);

        if (!string.IsNullOrEmpty(query))
        {
            filtered = filtered.Where(i => i.FileName.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        var cards = filtered.Select(item => new GalleryCardViewModel
        {
            FilePath = item.FilePath,
            FileName = item.FileName,
            Kind = item.Kind,
            Subtitle = $"{item.LastWriteTime:dd/MM/yy HH:mm} • {FormatBytes(item.FileSizeBytes)}",
            Thumbnail = item.Kind == MediaKind.Image ? CreateThumbnail(item.FilePath) : null
        }).ToList();

        GalleryItems.ItemsSource = cards;
    }

    public static BitmapSource? CreateThumbnail(string filePath)
    {
        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.DecodePixelWidth = 220;
            bmp.UriSource = new Uri(filePath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F0} KB";
        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }

    private void Filter_Changed(object sender, RoutedEventArgs e) => ApplyFilter();

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ApplyFilter();

    private void Refresh_Click(object sender, RoutedEventArgs e) => LoadItems();

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => _storage.OpenScreenshotsFolderInExplorer();

    private void ItemCard_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string path)
        {
            SelectedFilePath = path;
            DialogResult = true;
            Close();
        }
    }
}
