namespace PavementVisionAI.Interfaces;

public record StoredImageResult(
    bool Success,
    string? ErrorMessage,
    string StoredFileName,
    string RelativeFilePath,
    string PhysicalFilePath,
    string ContentType,
    long FileSizeBytes,
    int WidthPx,
    int HeightPx);

public interface IImageStorageService
{
    Task<StoredImageResult> SaveRoadImageAsync(IFormFile file, CancellationToken cancellationToken = default);
    Task<string> SaveAnnotatedImageAsync(byte[] imageBytes, string originalStoredFileName, CancellationToken cancellationToken = default);
    string ResolvePhysicalPath(string relativeWebPath);
}
