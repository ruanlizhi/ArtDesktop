using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using ArtDesktop.Data;
using SkiaSharp;

namespace ArtDesktop.Services;

public record CachedArtwork(Artwork Meta, string LocalPath);

public class AssetService
{
    private const int MaxCacheFiles = 50;

    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(30),
    };

    private readonly string _cacheDir;
    private readonly string _rawDir;
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public AssetService()
    {
        string appData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ArtDesktop");
        _cacheDir = Path.Combine(appData, "cache");
        _rawDir = Path.Combine(appData, "raw");
        Directory.CreateDirectory(_cacheDir);
        Directory.CreateDirectory(_rawDir);
    }

    public int ArtworkCount => Artworks.All.Length;

    public Artwork GetMeta(int index) => Artworks.All[index];

    /// <summary>
    /// Returns a wallpaper-ready PNG composed for the given screen size:
    /// crisp 1:1 artwork centered over a blurred fill of the same image.
    /// Both raw downloaded bytes and composed wallpaper are cached.
    /// </summary>
    public async Task<CachedArtwork> GetAsync(int index, int screenWidth, int screenHeight, CancellationToken ct = default)
    {
        var meta = Artworks.All[index];
        string composedPath = ComposedCachePathFor(meta.Image, screenWidth, screenHeight);

        if (File.Exists(composedPath))
        {
            File.SetLastWriteTimeUtc(composedPath, DateTime.UtcNow);
            return new CachedArtwork(meta, composedPath);
        }

        byte[] rawBytes = await GetRawBytesAsync(meta.Image, ct).ConfigureAwait(false);
        byte[] composedBytes = ImageProcessor.ComposeWallpaper(rawBytes, screenWidth, screenHeight, meta);

        await WriteAtomicAsync(composedPath, composedBytes, ct).ConfigureAwait(false);
        await EvictOldEntriesAsync().ConfigureAwait(false);
        return new CachedArtwork(meta, composedPath);
    }

    /// <summary>
    /// Returns a path to a plain PNG of the artwork (no compositing) for in-app preview.
    /// </summary>
    public async Task<CachedArtwork> GetRawPreviewAsync(int index, CancellationToken ct = default)
    {
        var meta = Artworks.All[index];
        string previewPath = RawPreviewPathFor(meta.Image);

        if (File.Exists(previewPath))
        {
            File.SetLastWriteTimeUtc(previewPath, DateTime.UtcNow);
            return new CachedArtwork(meta, previewPath);
        }

        byte[] rawBytes = await GetRawBytesAsync(meta.Image, ct).ConfigureAwait(false);

        // Re-encode WebP → PNG for WPF's BitmapImage (which doesn't read WebP on Win10 without extensions)
        using var bitmap = SKBitmap.Decode(rawBytes)
            ?? throw new InvalidDataException($"SkiaSharp could not decode {meta.Image}");
        using var image = SKImage.FromBitmap(bitmap);
        using var pngData = image.Encode(SKEncodedImageFormat.Png, 90);

        await WriteAtomicAsync(previewPath, pngData.ToArray(), ct).ConfigureAwait(false);
        return new CachedArtwork(meta, previewPath);
    }

    private async Task<byte[]> GetRawBytesAsync(string imageUrl, CancellationToken ct)
    {
        string rawPath = RawCachePathFor(imageUrl);

        if (File.Exists(rawPath))
        {
            File.SetLastWriteTimeUtc(rawPath, DateTime.UtcNow);
            return await File.ReadAllBytesAsync(rawPath, ct).ConfigureAwait(false);
        }

        await _writeLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (File.Exists(rawPath))
            {
                return await File.ReadAllBytesAsync(rawPath, ct).ConfigureAwait(false);
            }

            using var response = await Http.GetAsync(imageUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            byte[] bytes = await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
            await WriteAtomicAsync(rawPath, bytes, ct).ConfigureAwait(false);
            return bytes;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    private static async Task WriteAtomicAsync(string targetPath, byte[] bytes, CancellationToken ct)
    {
        string tempPath = targetPath + ".tmp";
        await File.WriteAllBytesAsync(tempPath, bytes, ct).ConfigureAwait(false);
        File.Move(tempPath, targetPath, overwrite: true);
    }

    private Task EvictOldEntriesAsync()
    {
        return Task.Run(() =>
        {
            EvictDirectory(_cacheDir, MaxCacheFiles);
            EvictDirectory(_rawDir, MaxCacheFiles);
        });
    }

    private static void EvictDirectory(string dir, int keep)
    {
        var files = new DirectoryInfo(dir)
            .GetFiles("*.*")
            .Where(f => f.Extension is ".png" or ".webp" or ".bin")
            .OrderByDescending(f => f.LastWriteTimeUtc)
            .ToArray();

        for (int i = keep; i < files.Length; i++)
        {
            try { files[i].Delete(); }
            catch { /* ignore eviction failures */ }
        }
    }

    private string RawCachePathFor(string imageUrl)
    {
        string hash = ShortHash(imageUrl);
        return Path.Combine(_rawDir, hash + ".bin");
    }

    private string RawPreviewPathFor(string imageUrl)
    {
        string hash = ShortHash(imageUrl);
        return Path.Combine(_rawDir, hash + ".preview.png");
    }

    private string ComposedCachePathFor(string imageUrl, int screenWidth, int screenHeight)
    {
        string hash = ShortHash(imageUrl);
        return Path.Combine(_cacheDir, $"{hash}_{screenWidth}x{screenHeight}_v{ImageProcessor.CompositionVersion}.png");
    }

    private static string ShortHash(string input)
    {
        byte[] hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        var sb = new StringBuilder(hashBytes.Length * 2);
        foreach (byte b in hashBytes) sb.Append(b.ToString("x2"));
        return sb.ToString(0, 32);
    }
}
