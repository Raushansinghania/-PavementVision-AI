using PavementVisionAI.Interfaces;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;

namespace PavementVisionAI.Services;

public class ImageStorageService : IImageStorageService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ImageStorageService> _logger;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png"
    };

    private static readonly HashSet<string> AllowedContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png"
    };

    private const long MaxFileSizeBytes = 15 * 1024 * 1024; // 15 MB

    public ImageStorageService(IWebHostEnvironment env, ILogger<ImageStorageService> logger)
    {
        _env = env;
        _logger = logger;
    }

    public async Task<StoredImageResult> SaveRoadImageAsync(IFormFile file, CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length == 0)
        {
            return Fail("Uploaded file is empty.");
        }

        if (file.Length > MaxFileSizeBytes)
        {
            return Fail("File size exceeds the maximum allowed limit of 15 MB.");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return Fail("Only JPG, JPEG, and PNG road photographs are permitted.");
        }

        if (!AllowedContentTypes.Contains(file.ContentType))
        {
            return Fail("Invalid image MIME content type.");
        }

        // Validate real image header & decode dimensions via ImageSharp
        int width;
        int height;
        try
        {
            await using var verifyStream = file.OpenReadStream();
            var info = await Image.IdentifyAsync(verifyStream, cancellationToken);
            if (info == null || info.Width <= 0 || info.Height <= 0)
            {
                return Fail("Uploaded file is not a valid image.");
            }
            if (info.Metadata.DecodedImageFormat is not (JpegFormat or PngFormat))
            {
                return Fail("Image binary signature does not match JPEG or PNG format.");
            }
            width = info.Width;
            height = info.Height;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Rejected invalid uploaded image {FileName}", file.FileName);
            return Fail("Uploaded file could not be decoded as a valid JPG or PNG photograph.");
        }

        var originalsDir = Path.Combine(_env.WebRootPath, "uploads", "originals");
        Directory.CreateDirectory(originalsDir);

        var safeStoredFileName = $"{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var physicalPath = Path.Combine(originalsDir, safeStoredFileName);

        await using (var outStream = new FileStream(physicalPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            await file.CopyToAsync(outStream, cancellationToken);
        }

        var relativePath = $"/uploads/originals/{safeStoredFileName}";
        return new StoredImageResult(
            true,
            null,
            safeStoredFileName,
            relativePath,
            physicalPath,
            file.ContentType,
            file.Length,
            width,
            height);
    }

    public async Task<string> SaveAnnotatedImageAsync(byte[] imageBytes, string originalStoredFileName, CancellationToken cancellationToken = default)
    {
        var annotatedDir = Path.Combine(_env.WebRootPath, "uploads", "annotated");
        Directory.CreateDirectory(annotatedDir);

        var baseName = Path.GetFileNameWithoutExtension(originalStoredFileName);
        var annotatedFileName = $"{baseName}_annotated_{Guid.NewGuid():N}.jpg";
        var physicalPath = Path.Combine(annotatedDir, annotatedFileName);

        await File.WriteAllBytesAsync(physicalPath, imageBytes, cancellationToken);
        return $"/uploads/annotated/{annotatedFileName}";
    }

    public string ResolvePhysicalPath(string relativeWebPath)
    {
        var cleaned = relativeWebPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, cleaned));
        var uploadsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads"));

        if (!fullPath.StartsWith(uploadsRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Invalid file path outside uploads directory.");
        }

        return fullPath;
    }

    private static StoredImageResult Fail(string error) =>
        new(false, error, string.Empty, string.Empty, string.Empty, string.Empty, 0, 0, 0);
}
