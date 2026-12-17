using System.Windows;

namespace SnipSlate.Models;

public sealed class AnnotationPointDto
{
    public double X { get; set; }
    public double Y { get; set; }
}

public sealed class AnnotationItemDto
{
    public AnnotationToolType Tool { get; set; }
    public string ColorHex { get; set; } = "#FFFF3B30";
    public double StrokeWidth { get; set; } = 3.0;
    public double FontSize { get; set; } = 18.0;

    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }

    public double Left { get; set; }
    public double Top { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }

    public double TranslateX { get; set; }
    public double TranslateY { get; set; }

    public bool IsFilled { get; set; }

    public string Text { get; set; } = string.Empty;
    public List<AnnotationPointDto> Points { get; set; } = new();
}

public sealed class AnnotationDocument
{
    public string SourceFilePath { get; set; } = string.Empty;
    public long ExpectedFileSizeBytes { get; set; }
    public List<AnnotationItemDto> Items { get; set; } = new();
}
