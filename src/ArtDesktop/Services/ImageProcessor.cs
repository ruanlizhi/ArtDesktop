using System.IO;
using ArtDesktop.Data;
using SkiaSharp;

namespace ArtDesktop.Services;

public static class ImageProcessor
{
    // Bump when the composition logic / caption layout changes to invalidate old cached PNGs.
    public const int CompositionVersion = 2;

    private const float ArtworkMarginFraction = 0.05f;
    private const float CaptionRegionFraction = 0.09f;   // bottom % reserved for caption
    private const float BackgroundBlurSigma = 40f;
    private const byte BackgroundDimAlpha = 70;

    public static byte[] ComposeWallpaper(byte[] artworkBytes, int screenWidth, int screenHeight, Artwork meta)
    {
        using var artwork = SKBitmap.Decode(artworkBytes)
            ?? throw new InvalidDataException("ImageProcessor: could not decode artwork bytes");
        return Compose(artwork, screenWidth, screenHeight, meta);
    }

    private static byte[] Compose(SKBitmap artwork, int sw, int sh, Artwork meta)
    {
        int captionH = (int)Math.Max(110, sh * CaptionRegionFraction);

        var info = new SKImageInfo(sw, sh, SKColorType.Rgba8888, SKAlphaType.Opaque);
        using var surface = SKSurface.Create(info)
            ?? throw new InvalidOperationException("Cannot create SKSurface");
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Black);

        DrawBlurredBackground(canvas, artwork, sw, sh);
        DrawDimOverlay(canvas, sw, sh);
        float artBottomY = DrawCenteredArtwork(canvas, artwork, sw, sh, captionH);
        DrawCaption(canvas, meta, sw, sh, artBottomY);

        canvas.Flush();
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 90);
        return data.ToArray();
    }

    private static void DrawBlurredBackground(SKCanvas canvas, SKBitmap artwork, int sw, int sh)
    {
        float coverScale = Math.Max((float)sw / artwork.Width, (float)sh / artwork.Height);
        float coverW = artwork.Width * coverScale;
        float coverH = artwork.Height * coverScale;
        float coverX = (sw - coverW) / 2f;
        float coverY = (sh - coverH) / 2f;

        using var blur = SKImageFilter.CreateBlur(BackgroundBlurSigma, BackgroundBlurSigma);
        using var paint = new SKPaint { ImageFilter = blur };
        using var image = SKImage.FromBitmap(artwork);
        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        canvas.DrawImage(image, new SKRect(coverX, coverY, coverX + coverW, coverY + coverH), sampling, paint);
    }

    private static void DrawDimOverlay(SKCanvas canvas, int sw, int sh)
    {
        using var dim = new SKPaint
        {
            Color = new SKColor(0, 0, 0, BackgroundDimAlpha),
            Style = SKPaintStyle.Fill,
        };
        canvas.DrawRect(0, 0, sw, sh, dim);
    }

    private static float DrawCenteredArtwork(SKCanvas canvas, SKBitmap artwork, int sw, int sh, int captionH)
    {
        int margin = (int)(Math.Min(sw, sh) * ArtworkMarginFraction);
        int viewportW = sw - margin * 2;
        int viewportH = sh - margin * 2 - captionH;

        float fitScale = Math.Min((float)viewportW / artwork.Width, (float)viewportH / artwork.Height);
        float scale = Math.Min(fitScale, 1.0f);  // never upscale past 1:1

        float drawW = artwork.Width * scale;
        float drawH = artwork.Height * scale;
        float drawX = (sw - drawW) / 2f;
        // Vertically center inside the art region (top of caption is at sh - captionH)
        float drawY = (sh - captionH - drawH) / 2f;

        using var image = SKImage.FromBitmap(artwork);
        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        canvas.DrawImage(image, new SKRect(drawX, drawY, drawX + drawW, drawY + drawH), sampling);

        return drawY + drawH;
    }

    private static void DrawCaption(SKCanvas canvas, Artwork meta, int sw, int sh, float artBottomY)
    {
        string enLine = string.IsNullOrEmpty(meta.Creator)
            ? meta.Title
            : $"{meta.Title} — {meta.Creator}";

        string zhLine = string.IsNullOrEmpty(meta.TitleZh)
            ? ""
            : (string.IsNullOrEmpty(meta.Creator) ? meta.TitleZh : $"{meta.TitleZh} — {meta.Creator}");

        float enSize = Math.Max(20f, sh * 0.020f);
        float zhSize = Math.Max(18f, sh * 0.018f);

        using var enTypeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Normal)
            ?? SKTypeface.Default;
        using var zhTypeface = SKTypeface.FromFamilyName("Microsoft YaHei", SKFontStyle.Normal)
            ?? SKTypeface.FromFamilyName("SimHei", SKFontStyle.Normal)
            ?? SKTypeface.FromFamilyName("Microsoft JhengHei", SKFontStyle.Normal)
            ?? SKTypeface.Default;

        using var enFont = new SKFont
        {
            Typeface = enTypeface,
            Size = enSize,
            Edging = SKFontEdging.SubpixelAntialias,
        };
        using var zhFont = new SKFont
        {
            Typeface = zhTypeface,
            Size = zhSize,
            Edging = SKFontEdging.SubpixelAntialias,
        };

        using var textPaint = new SKPaint
        {
            Color = new SKColor(255, 255, 255, 235),
            IsAntialias = true,
        };
        using var shadowPaint = new SKPaint
        {
            Color = new SKColor(0, 0, 0, 200),
            IsAntialias = true,
        };

        float spacing = enSize * 0.5f;
        float baselineEn = artBottomY + sh * 0.02f + enSize;
        float baselineZh = baselineEn + spacing + zhSize;

        DrawCenteredText(canvas, enLine, sw, baselineEn, enFont, textPaint, shadowPaint);

        if (!string.IsNullOrEmpty(zhLine))
        {
            DrawCenteredText(canvas, zhLine, sw, baselineZh, zhFont, textPaint, shadowPaint);
        }
    }

    private static void DrawCenteredText(SKCanvas canvas, string text, int sw, float baselineY,
        SKFont font, SKPaint fill, SKPaint shadow)
    {
        float width = font.MeasureText(text);
        float x = (sw - width) / 2f;

        canvas.DrawText(text, x + 2, baselineY + 2, font, shadow);
        canvas.DrawText(text, x, baselineY, font, fill);
    }
}
