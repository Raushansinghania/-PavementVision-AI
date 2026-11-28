using PavementVisionAI.Models;

namespace PavementVisionAI.Interfaces;

public record DetectedDefectDto(
    DefectCategory Category,
    decimal Confidence,
    DamageSeverity Severity,
    int BBoxX,
    int BBoxY,
    int BBoxWidth,
    int BBoxHeight,
    decimal AffectedAreaPercentage,
    string Description);

public record AIAnalysisResultDto(
    bool Success,
    string? ErrorMessage,
    AnalysisMode AnalysisMode,
    bool IsVerifiedAI,
    string ModelName,
    string Disclaimer,
    int ImageWidth,
    int ImageHeight,
    double ProcessingTimeMs,
    byte[]? AnnotatedImageBytes,
    List<DetectedDefectDto> Detections);

public record MLServiceHealthDto(
    bool IsOnline,
    string AnalysisMode,
    bool IsVerifiedAI,
    string ModelName,
    string Message);

public interface IAIDetectionService
{
    Task<MLServiceHealthDto> CheckHealthAsync(CancellationToken cancellationToken = default);
    Task<AIAnalysisResultDto> AnalyzeImageAsync(string imagePhysicalPath, bool allowDemoFallback, CancellationToken cancellationToken = default);
}
