using System.Text.RegularExpressions;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services.Media;

/// <summary>
/// Stores uploaded pictures (and background videos) in a per-band folder outside wwwroot and serves them at /media/{file}.
/// Pictures are resized (and their camera metadata stripped) in the browser before upload,
/// so the file on the user's own computer is never changed.
/// </summary>
public sealed partial class MediaService(AppDbContext db, ITenantContext tenant, IConfiguration config, IWebHostEnvironment env)
{
    public const long MaxBytes = 15 * 1024 * 1024;

    /// <summary>Background videos: plenty for a short, silent, compressed loop, and within shared hosts' upload limits.</summary>
    public const long MaxVideoBytes = 20 * 1024 * 1024;

    private static readonly Dictionary<string, string> ExtensionByType = new()
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif",
        ["video/mp4"] = ".mp4",
    };

    private static readonly Dictionary<string, string> TypeByExtension =
        ExtensionByType.ToDictionary(kv => kv.Value, kv => kv.Key);

    private string Root => Path.GetFullPath(config.GetValue<string>("Uploads:Path") is { Length: > 0 } p
        ? Path.Combine(env.ContentRootPath, p)
        : Path.Combine(env.ContentRootPath, "App_Data", "uploads"));

    private string BandFolder(int bandId) => Path.Combine(Root, bandId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static string UrlFor(string fileName) => "/media/" + fileName;

    public static bool IsValidFileName(string name) => FileNameRegex().IsMatch(name);

    /// <summary>A stored picture (not a video), for places that show pictures, such as entries.</summary>
    public static bool IsPictureFileName(string name) => IsValidFileName(name) && !name.EndsWith(".mp4", StringComparison.Ordinal);

    /// <summary>Saves an uploaded picture (JPEG, PNG, WebP or GIF).</summary>
    /// <exception cref="InvalidDataException">The file is empty, too big or not a picture; the message says which, for the user.</exception>
    public async Task<MediaFile> SaveAsync(IFormFile file, int width, int height, CancellationToken ct)
    {
        if (file.Length == 0) throw new InvalidDataException("The file is empty.");
        if (file.Length > MaxBytes) throw new InvalidDataException($"Pictures can be at most {MaxBytes / 1024 / 1024} MB. Try resizing it smaller.");
        return await StoreAsync(file, width, height, isVideo: false,
            "Only JPEG, PNG, WebP and GIF pictures can be uploaded.", ct);
    }

    /// <summary>Saves an uploaded MP4 video (a background loop). It is stored exactly as uploaded.</summary>
    /// <exception cref="InvalidDataException">The file is empty, too big or not an MP4; the message says which, for the user.</exception>
    public async Task<MediaFile> SaveVideoAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length == 0) throw new InvalidDataException("The video file is empty.");
        if (file.Length > MaxVideoBytes)
            throw new InvalidDataException($"Videos can be at most {MaxVideoBytes / 1024 / 1024} MB. Make the clip shorter or compress it more.");
        return await StoreAsync(file, 0, 0, isVideo: true, "Only MP4 videos can be uploaded.", ct);
    }

    private async Task<MediaFile> StoreAsync(IFormFile file, int width, int height, bool isVideo, string wrongTypeMessage, CancellationToken ct)
    {
        // Trust the bytes, not the declared type or name.
        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        var contentType = Sniff(header.AsSpan(0, read));
        if (contentType is null || contentType.StartsWith("video/", StringComparison.Ordinal) != isVideo)
            throw new InvalidDataException(wrongTypeMessage);
        input.Position = 0;

        var bandId = tenant.Current.BandId;
        var folder = BandFolder(bandId);
        Directory.CreateDirectory(folder);

        var fileName = Guid.NewGuid().ToString("N") + ExtensionByType[contentType];
        var path = Path.Combine(folder, fileName);
        await using (var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
            await input.CopyToAsync(output, ct);

        var media = new MediaFile
        {
            FileName = fileName,
            ContentType = contentType,
            OriginalName = ContentSanitizer.CleanText(Path.GetFileName(file.FileName), 255),
            Width = Math.Clamp(width, 0, 20_000),
            Height = Math.Clamp(height, 0, 20_000),
            SizeBytes = file.Length,
        };
        db.MediaFiles.Add(media);
        await db.SaveChangesAsync(ct);
        return media;
    }

    public Task<bool> ExistsAsync(string fileName) => db.MediaFiles.AnyAsync(m => m.FileName == fileName);

    /// <summary>Physical path of one of the current band's files, or null.</summary>
    public (string Path, string ContentType)? Resolve(string fileName)
    {
        if (!tenant.HasTenant || !IsValidFileName(fileName)) return null;
        var path = Path.Combine(BandFolder(tenant.Current.BandId), fileName);
        if (!File.Exists(path)) return null;
        return (path, TypeByExtension[Path.GetExtension(fileName)]);
    }

    private static string? Sniff(ReadOnlySpan<byte> b)
    {
        if (b.Length >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        if (b.Length >= 8 && b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (b.Length >= 6 && (b[..6].SequenceEqual("GIF87a"u8) || b[..6].SequenceEqual("GIF89a"u8))) return "image/gif";
        if (b.Length >= 12 && b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        // MP4 (ISO base media): a size, then an "ftyp" box naming the brand. Apple's QuickTime brand ("qt  ") isn't MP4.
        if (b.Length >= 12 && b[4..8].SequenceEqual("ftyp"u8) && !b[8..12].SequenceEqual("qt  "u8)) return "video/mp4";
        return null;
    }

    [GeneratedRegex("^[a-f0-9]{32}\\.(jpg|png|webp|gif|mp4)$")]
    private static partial Regex FileNameRegex();
}
