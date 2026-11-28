using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Controllers;

[Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
public class UploadController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IRoadService _roadService;
    private readonly IImageStorageService _storage;
    private readonly IAIDetectionService _aiService;
    private readonly IPavementAssessmentService _assessmentService;
    private readonly IAuditService _audit;

    public UploadController(
        ApplicationDbContext db,
        IRoadService roadService,
        IImageStorageService storage,
        IAIDetectionService aiService,
        IPavementAssessmentService assessmentService,
        IAuditService audit)
    {
        _db = db;
        _roadService = roadService;
        _storage = storage;
        _aiService = aiService;
        _assessmentService = assessmentService;
        _audit = audit;
    }

    public async Task<IActionResult> Index(int? roadId)
    {
        var roads = await _roadService.GetRoadSelectOptionsAsync();
        var selectedRoad = roadId.HasValue ? roads.FirstOrDefault(r => r.Id == roadId.Value) : roads.FirstOrDefault();

        var model = new ImageUploadViewModel
        {
            RoadId = selectedRoad?.Id ?? 0,
            InspectionLocation = selectedRoad?.DefaultLocation ?? string.Empty,
            Roads = roads,
            MLHealth = await _aiService.CheckHealthAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ImageUploadViewModel model)
    {
        model.Roads = await _roadService.GetRoadSelectOptionsAsync();
        model.MLHealth = await _aiService.CheckHealthAsync();

        if (model.Photos == null || model.Photos.Count == 0)
        {
            ModelState.AddModelError(nameof(model.Photos), "Please select at least one JPG, JPEG, or PNG photograph.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var road = await _db.Roads.FindAsync(model.RoadId);
        if (road == null)
        {
            ModelState.AddModelError(nameof(model.RoadId), "Selected road was not found.");
            return View(model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var userEmail = User.Identity?.Name;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();

        var inspection = new Inspection
        {
            InspectionCode = $"INSP-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..5].ToUpperInvariant()}",
            RoadId = road.Id,
            InspectorId = userId,
            InspectionDate = DateTime.UtcNow,
            InspectionLocation = model.InspectionLocation.Trim(),
            WeatherCondition = model.WeatherCondition?.Trim(),
            Notes = model.Notes?.Trim(),
            Status = InspectionStatus.Pending
        };

        _db.Inspections.Add(inspection);
        await _db.SaveChangesAsync();

        var savedImages = new List<RoadImage>();
        var uploadErrors = new List<string>();

        foreach (var file in model.Photos!)
        {
            var result = await _storage.SaveRoadImageAsync(file);
            if (!result.Success)
            {
                uploadErrors.Add($"{file.FileName}: {result.ErrorMessage}");
                continue;
            }

            var roadImage = new RoadImage
            {
                RoadId = road.Id,
                InspectionId = inspection.Id,
                UploadedByUserId = userId,
                OriginalFileName = Path.GetFileName(file.FileName),
                StoredFileName = result.StoredFileName,
                RelativeFilePath = result.RelativeFilePath,
                ContentType = result.ContentType,
                FileSizeBytes = result.FileSizeBytes,
                WidthPx = result.WidthPx,
                HeightPx = result.HeightPx,
                CaptureLocation = model.InspectionLocation.Trim(),
                Notes = model.Notes?.Trim(),
                ProcessingStatus = ImageProcessingStatus.Pending,
                UploadedAt = DateTime.UtcNow
            };

            _db.RoadImages.Add(roadImage);
            savedImages.Add(roadImage);
        }

        await _db.SaveChangesAsync();

        if (savedImages.Count == 0)
        {
            inspection.IsDeleted = true;
            await _db.SaveChangesAsync();
            foreach (var err in uploadErrors)
            {
                ModelState.AddModelError(nameof(model.Photos), err);
            }
            return View(model);
        }

        await _audit.LogAsync(userId, userEmail, "UploadImages", "Inspection", inspection.Id.ToString(),
            $"Uploaded {savedImages.Count} road photograph(s) for {road.RoadCode} ({inspection.InspectionCode}).", ipAddress: ip);

        if (uploadErrors.Count > 0)
        {
            TempData["WarningMessage"] = $"Uploaded {savedImages.Count} image(s), skipped {uploadErrors.Count}: {string.Join("; ", uploadErrors)}";
        }

        if (model.RunAnalysisImmediately)
        {
            try
            {
                var assessments = await _assessmentService.RunAssessmentForInspectionAsync(inspection.Id, userId, ip);
                if (assessments.Count == 1)
                {
                    TempData["SuccessMessage"] = $"Uploaded and analysed photograph for {road.RoadCode} ({inspection.InspectionCode}).";
                    return RedirectToAction("Details", "Assessments", new { id = assessments[0].Id });
                }

                TempData["SuccessMessage"] = $"Uploaded and analysed {assessments.Count} photographs for {road.RoadCode} ({inspection.InspectionCode}).";
                return RedirectToAction("Index", "Assessments", new { search = inspection.InspectionCode });
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = $"Images uploaded ({inspection.InspectionCode}), but automated analysis encountered an error: {ex.Message}";
                return RedirectToAction("Index", "Detection");
            }
        }

        TempData["SuccessMessage"] = $"Saved {savedImages.Count} photograph(s) under {inspection.InspectionCode}. Ready for AI detection.";
        return RedirectToAction("Index", "Detection");
    }
}
