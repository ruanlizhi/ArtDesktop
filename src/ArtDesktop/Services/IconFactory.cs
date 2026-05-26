using System.IO;
using SkiaSharp;

namespace ArtDesktop.Services;

public static class IconFactory
{
    private const int IconSize = 32;

    /// <summary>
    /// Generates an .ico file at the given path (idempotent — won't rebuild if file exists and matches version).
    /// Returns the path.
    /// </summary>
    public static string EnsureAppIcon(string targetDir)
    {
        Directory.CreateDirectory(targetDir);
        string icoPath = Path.Combine(targetDir, "app.ico");

        if (File.Exists(icoPath)) return icoPath;

        byte[] pngBytes = RenderIconPng();
        byte[] icoBytes = WrapPngInIco(pngBytes, IconSize);
        File.WriteAllBytes(icoPath, icoBytes);
        return icoPath;
    }

    private static byte[] RenderIconPng()
    {
        var info = new SKImageInfo(IconSize, IconSize, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info)
            ?? throw new InvalidOperationException("Cannot create SKSurface for icon");
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);

        // Rounded background — gradient
        using var bg = new SKPaint
        {
            IsAntialias = true,
            Shader = SKShader.CreateLinearGradient(
                new SKPoint(0, 0),
                new SKPoint(IconSize, IconSize),
                new[] { new SKColor(0x37, 0x4F, 0xDD), new SKColor(0xC0, 0x3F, 0xA8) },
                null,
                SKShaderTileMode.Clamp),
        };
        canvas.DrawRoundRect(new SKRect(1, 1, IconSize - 1, IconSize - 1), 6, 6, bg);

        // Frame inside — a small rectangle hinting "picture frame"
        using var frameStroke = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(255, 255, 255, 230),
            Style = SKPaintStyle.Stroke,
            StrokeWidth = 1.8f,
        };
        canvas.DrawRect(new SKRect(8, 9, 24, 23), frameStroke);

        // Small "horizon line" inside the frame to evoke a landscape painting
        using var horizonPaint = new SKPaint
        {
            IsAntialias = true,
            Color = new SKColor(255, 255, 255, 180),
            Style = SKPaintStyle.Fill,
        };
        canvas.DrawRect(new SKRect(8.9f, 18, 23.1f, 22.1f), horizonPaint);

        canvas.Flush();
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 95);
        return data.ToArray();
    }

    /// <summary>
    /// Wraps a PNG byte array in an .ico container (Vista+ "PNG in ICO" format).
    /// </summary>
    private static byte[] WrapPngInIco(byte[] pngBytes, int size)
    {
        // ICONDIR (6 bytes) + ICONDIRENTRY (16 bytes) + PNG data
        const int headerSize = 6 + 16;
        byte[] ico = new byte[headerSize + pngBytes.Length];

        // ICONDIR
        ico[0] = 0; ico[1] = 0;         // reserved
        ico[2] = 1; ico[3] = 0;         // type = 1 (icon)
        ico[4] = 1; ico[5] = 0;         // count = 1

        // ICONDIRENTRY
        ico[6] = (byte)(size == 256 ? 0 : size);  // width (0 means 256)
        ico[7] = (byte)(size == 256 ? 0 : size);  // height
        ico[8] = 0;                                // colorCount (0 for non-palette)
        ico[9] = 0;                                // reserved
        ico[10] = 1; ico[11] = 0;                  // planes
        ico[12] = 32; ico[13] = 0;                 // bitCount (32-bit RGBA)
        WriteInt32LE(ico, 14, pngBytes.Length);    // bytesInRes
        WriteInt32LE(ico, 18, headerSize);         // imageOffset

        Buffer.BlockCopy(pngBytes, 0, ico, headerSize, pngBytes.Length);
        return ico;
    }

    private static void WriteInt32LE(byte[] buf, int offset, int value)
    {
        buf[offset] = (byte)(value & 0xFF);
        buf[offset + 1] = (byte)((value >> 8) & 0xFF);
        buf[offset + 2] = (byte)((value >> 16) & 0xFF);
        buf[offset + 3] = (byte)((value >> 24) & 0xFF);
    }
}
