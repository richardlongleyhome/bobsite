using System.Text.RegularExpressions;
using BobSite.Data;
using BobSite.Data.Entities;
using BobSite.Tenancy;
using Microsoft.EntityFrameworkCore;

namespace BobSite.Services.Media;

/// <summary>
/// Stores uploaded pictures in a per-band folder outside wwwroot and serves them at /media/{file}.
/// Pictures are resized (and their camera metadata stripped) in the browser before upload,
/// so the file on the user's own computer is never changed.
/// </summary>
public sealed partial class MediaService(AppDbContext db, ITenantContext tenant, IConfiguration config, IWebHostEnvironment env)
{
    public const long MaxBytes = 15 * 1024 * 1024;

    private static readonly Dictionary<string, string> ExtensionByType = new()
    {
        ["image/jpeg"] = ".jpg",
        ["image/png"] = ".png",
        ["image/webp"] = ".webp",
        ["image/gif"] = ".gif",
    };

    private static readonly Dictionary<string, string> TypeByExtension =
        ExtensionByType.ToDictionary(kv => kv.Value, kv => kv.Key);

    private string Root => Path.GetFullPath(config.GetValue<string>("Uploads:Path") is { Length: > 0 } p
        ? Path.Combine(env.ContentRootPath, p)
        : Path.Combine(env.ContentRootPath, "App_Data", "uploads"));

    private string BandFolder(int bandId) => Path.Combine(Root, bandId.ToString(System.Globalization.CultureInfo.InvariantCulture));

    public static string UrlFor(string fileName) => "/media/" + fileName;

    public static bool IsValidFileName(string name) => FileNameRegex().IsMatch(name);

    public async Task<MediaFile> SaveAsync(IFormFile file, int width, int height, CancellationToken ct)
    {
        if (file.Length == 0) throw new InvalidDataException("The file is empty.");
        if (file.Length > MaxBytes) throw new InvalidDataException($"Pictures can be at most {MaxBytes / 1024 / 1024} MB. Try resizing it smaller.");

        // Trust the bytes, not the declared type or name.
        await using var input = file.OpenReadStream();
        var header = new byte[12];
        var read = await input.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
        var contentType = Sniff(header.AsSpan(0, read))
                          ?? throw new InvalidDataException("Only JPEG, PNG, WebP and GIF pictures can be uploaded.");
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
        return null;
    }

    [GeneratedRegex("^[a-f0-9]{32}\\.(jpg|png|webp|gif)$")]
    private static partial Regex FileNameRegex();
}
