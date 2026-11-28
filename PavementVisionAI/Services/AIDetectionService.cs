using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace PavementVisionAI.Services;

public class AIDetectionService : IAIDetectionService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<AIDetectionService> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AIDetectionService(IHttpClientFactory httpClientFactory, ILogger<AIDetectionService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<MLServiceHealthDto> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var client = _httpClientFactory.CreateClient("MLService");
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(2.5));

            var resp = await client.GetAsync("/health", cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                return new MLServiceHealthDto(false, "UNAVAILABLE", false, "None",
                    $"Python MLService returned HTTP {(int)resp.StatusCode}.");
            }

            var json = await resp.Content.ReadAsStringAsync(cts.Token);
            var health = JsonSerializer.Deserialize<MlHealthResponse>(json, JsonOptions);
            return new MLServiceHealthDto(
                true,
                health?.AnalysisMode ?? "OPENCV_EXPERIMENTAL",
                health?.IsVerifiedAi ?? false,
                health?.ModelName ?? "OpenCV-Experimental",
                health?.Note ?? "MLService is online.");
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Python MLService health check failed.");
            return new MLServiceHealthDto(false, "OFFLINE", false, "Offline",
                "Python OpenCV/YOLO microservice is not reachable. Start MLService/app.py or use Demo Fallback.");
        }
    }

    public async Task<AIAnalysisResultDto> AnalyzeImageAsync(
        string imagePhysicalPath,
        bool allowDemoFallback,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(imagePhysicalPath))
        {
            return Fail("Source road photograph file does not exist on disk.");
        }

        try
        {
            var client = _httpClientFactory.CreateClient("MLService");
            await using var fileStream = File.OpenRead(imagePhysicalPath);
            using var form = new MultipartFormDataContent();
            using var streamContent = new StreamContent(fileStream);
            var ext = Path.GetExtension(imagePhysicalPath).ToLowerInvariant();
            streamContent.Headers.ContentType = new MediaTypeHeaderValue(ext == ".png" ? "image/png" : "image/jpeg");
            form.Add(streamContent, "file", Path.GetFileName(imagePhysicalPath));

            using var resp = await client.PostAsync("/api/analyze", form, cancellationToken);
            if (resp.IsSuccessStatusCode)
            {
                var body = await resp.Content.ReadAsStringAsync(cancellationToken);
                var payload = JsonSerializer.Deserialize<MlAnalyzeResponse>(body, JsonOptions);
                if (payload != null && payload.Success)
                {
                    var mode = string.Equals(payload.AnalysisMode, "YOLO_MODEL", StringComparison.OrdinalIgnoreCase)
                        ? AnalysisMode.YoloModel
                        : AnalysisMode.OpenCvExperimental;

                    var detections = payload.Detections.Select(d => new DetectedDefectDto(
                        ParseCategory(d.Category),
                        Math.Clamp((decimal)d.Confidence, 0m, 1m),
                        ParseSeverity(d.Severity),
                        d.BBox.X,
                        d.BBox.Y,
                        d.BBox.Width,
                        d.BBox.Height,
                        Math.Clamp((decimal)d.AreaPercentage, 0m, 100m),
                        d.Description ?? string.Empty
                    )).ToList();

                    byte[]? annotatedBytes = !string.IsNullOrEmpty(payload.AnnotatedImageBase64)
                        ? Convert.FromBase64String(payload.AnnotatedImageBase64)
                        : null;

                    return new AIAnalysisResultDto(
                        true,
                        null,
                        mode,
                        payload.IsVerifiedAi,
                        payload.ModelName ?? "MLService",
                        payload.Disclaimer ?? string.Empty,
                        payload.ImageWidth,
                        payload.ImageHeight,
                        payload.ProcessingTimeMs,
                        annotatedBytes,
                        detections);
                }
            }

            _logger.LogWarning("MLService /api/analyze returned status {StatusCode}", resp.StatusCode);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to reach Python MLService for image analysis.");
        }

        if (!allowDemoFallback)
        {
            return Fail("Python AI/OpenCV MLService is offline and Demo Fallback is disabled in System Settings.");
        }

        return await RunDemoFallbackAsync(imagePhysicalPath, cancellationToken);
    }

    private async Task<AIAnalysisResultDto> RunDemoFallbackAsync(string imagePhysicalPath, CancellationToken cancellationToken)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        using Image<Rgba32> image = await Image.LoadAsync<Rgba32>(imagePhysicalPath, cancellationToken);
        int w = image.Width;
        int h = image.Height;

        // Compute deterministic luminance contrast metric from lower road half
        double sum = 0;
        double sumSq = 0;
        int count = 0;
        int stepX = Math.Max(1, w / 64);
        int stepY = Math.Max(1, h / 64);
        for (int y = h / 3; y < h; y += stepY)
        {
            for (int x = 0; x < w; x += stepX)
            {
                var px = image[x, y];
                double lum = 0.299 * px.R + 0.587 * px.G + 0.114 * px.B;
                sum += lum;
                sumSq += lum * lum;
                count++;
            }
        }

        double mean = count > 0 ? sum / count : 120;
        double variance = count > 0 ? Math.Max(0, (sumSq / count) - (mean * mean)) : 400;
        double stdDev = Math.Sqrt(variance);

        var detections = new List<DetectedDefectDto>();

        if (stdDev > 28)
        {
            int bx1 = (int)(w * 0.24);
            int by1 = (int)(h * 0.54);
            int bw1 = Math.Max(20, (int)(w * 0.22));
            int bh1 = Math.Max(20, (int)(h * 0.18));
            decimal area1 = Math.Round((decimal)(bw1 * bh1) / (w * h) * 100m, 2);

            detections.Add(new DetectedDefectDto(
                DefectCategory.Pothole,
                0.6200m,
                area1 > 3.5m ? DamageSeverity.High : DamageSeverity.Medium,
                bx1, by1, bw1, bh1,
                area1,
                "[DEMO MODE] Simulated pothole candidate generated because Python MLService was offline."));
        }

        if (stdDev > 18)
        {
            int bx2 = (int)(w * 0.50);
            int by2 = (int)(h * 0.42);
            int bw2 = Math.Max(24, (int)(w * 0.30));
            int bh2 = Math.Max(12, (int)(h * 0.08));
            decimal area2 = Math.Round((decimal)(bw2 * bh2) / (w * h) * 100m, 2);

            detections.Add(new DetectedDefectDto(
                DefectCategory.TransverseCrack,
                0.5800m,
                DamageSeverity.Medium,
                bx2, by2, bw2, bh2,
                area2,
                "[DEMO MODE] Simulated transverse crack candidate generated because Python MLService was offline."));
        }

        // Draw clear Demo Fallback bounding boxes & top warning bar directly onto pixel buffer
        DrawDemoAnnotations(image, detections);

        await using var ms = new MemoryStream();
        await image.SaveAsJpegAsync(ms, cancellationToken);
        sw.Stop();

        return new AIAnalysisResultDto(
            true,
            null,
            AnalysisMode.DemoFallback,
            false,
            "DemoFallback-Offline-v1",
            "DEMO MODE ACTIVE: Python OpenCV/YOLO MLService was offline. These detections are simulated demonstration data and NOT verified AI predictions.",
            w,
            h,
            Math.Round(sw.Elapsed.TotalMilliseconds, 2),
            ms.ToArray(),
            detections);
    }

    private static void DrawDemoAnnotations(Image<Rgba32> image, List<DetectedDefectDto> detections)
    {
        int w = image.Width;
        int h = image.Height;
        int bannerHeight = Math.Max(14, Math.Min(36, h / 18));
        var bannerColor = new Rgba32(180, 83, 9, 255); // Amber warning strip

        for (int y = 0; y < bannerHeight && y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                image[x, y] = bannerColor;
            }
        }

        int thickness = Math.Max(2, Math.Min(w, h) / 180);
        foreach (var det in detections)
        {
            var boxColor = det.Category == DefectCategory.Pothole
                ? new Rgba32(220, 38, 38, 255)
                : new Rgba32(245, 158, 11, 255);

            DrawRectBorder(image, det.BBoxX, det.BBoxY, det.BBoxWidth, det.BBoxHeight, thickness, boxColor);
        }
    }

    private static void DrawRectBorder(Image<Rgba32> image, int x, int y, int bw, int bh, int thickness, Rgba32 color)
    {
        int x1 = Math.Clamp(x, 0, image.Width - 1);
        int y1 = Math.Clamp(y, 0, image.Height - 1);
        int x2 = Math.Clamp(x + bw, 0, image.Width - 1);
        int y2 = Math.Clamp(y + bh, 0, image.Height - 1);

        for (int t = 0; t < thickness; t++)
        {
            int top = Math.Clamp(y1 + t, 0, image.Height - 1);
            int bot = Math.Clamp(y2 - t, 0, image.Height - 1);
            for (int px = x1; px <= x2; px++)
            {
                image[px, top] = color;
                image[px, bot] = color;
            }

            int left = Math.Clamp(x1 + t, 0, image.Width - 1);
            int right = Math.Clamp(x2 - t, 0, image.Width - 1);
            for (int py = y1; py <= y2; py++)
            {
                image[left, py] = color;
                image[right, py] = color;
            }
        }
    }

    private static DefectCategory ParseCategory(string? raw) => raw?.Trim() switch
    {
        "Pothole" => DefectCategory.Pothole,
        "LongitudinalCrack" => DefectCategory.LongitudinalCrack,
        "TransverseCrack" => DefectCategory.TransverseCrack,
        "AlligatorCrack" => DefectCategory.AlligatorCrack,
        "SurfaceDeterioration" => DefectCategory.SurfaceDeterioration,
        "RoadPatch" => DefectCategory.RoadPatch,
        _ => DefectCategory.SurfaceDeterioration
    };

    private static DamageSeverity ParseSeverity(string? raw) => raw?.Trim() switch
    {
        "Critical" => DamageSeverity.Critical,
        "High" => DamageSeverity.High,
        "Medium" => DamageSeverity.Medium,
        _ => DamageSeverity.Low
    };

    private static AIAnalysisResultDto Fail(string message) =>
        new(false, message, AnalysisMode.OpenCvExperimental, false, "Unavailable", message, 0, 0, 0, null, new());

    private sealed class MlHealthResponse
    {
        [JsonPropertyName("analysis_mode")]
        public string? AnalysisMode { get; set; }

        [JsonPropertyName("is_verified_ai")]
        public bool IsVerifiedAi { get; set; }

        [JsonPropertyName("model_name")]
        public string? ModelName { get; set; }

        [JsonPropertyName("note")]
        public string? Note { get; set; }
    }

    private sealed class MlAnalyzeResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }

        [JsonPropertyName("analysis_mode")]
        public string? AnalysisMode { get; set; }

        [JsonPropertyName("is_verified_ai")]
        public bool IsVerifiedAi { get; set; }

        [JsonPropertyName("model_name")]
        public string? ModelName { get; set; }

        [JsonPropertyName("disclaimer")]
        public string? Disclaimer { get; set; }

        [JsonPropertyName("image_width")]
        public int ImageWidth { get; set; }

        [JsonPropertyName("image_height")]
        public int ImageHeight { get; set; }

        [JsonPropertyName("processing_time_ms")]
        public double ProcessingTimeMs { get; set; }

        [JsonPropertyName("annotated_image_base64")]
        public string? AnnotatedImageBase64 { get; set; }

        [JsonPropertyName("detections")]
        public List<MlDetectionItem> Detections { get; set; } = new();
    }

    private sealed class MlDetectionItem
    {
        [JsonPropertyName("category")]
        public string? Category { get; set; }

        [JsonPropertyName("confidence")]
        public double Confidence { get; set; }

        [JsonPropertyName("severity")]
        public string? Severity { get; set; }

        [JsonPropertyName("bbox")]
        public MlBbox BBox { get; set; } = new();

        [JsonPropertyName("area_percentage")]
        public double AreaPercentage { get; set; }

        [JsonPropertyName("description")]
        public string? Description { get; set; }
    }

    private sealed class MlBbox
    {
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }

        [JsonPropertyName("width")]
        public int Width { get; set; }

        [JsonPropertyName("height")]
        public int Height { get; set; }
    }
}
