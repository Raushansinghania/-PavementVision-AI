using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Controllers;

[Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
public class DetectionController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IAIDetectionService _aiService;
    private readonly IPavementAssessmentService _assessmentService;

    public DetectionController(
        ApplicationDbContext db,
        IAIDetectionService aiService,
        IPavementAssessmentService assessmentService)
    {
        _db = db;
        _aiService = aiService;
        _assessmentService = assessmentService;
    }

    public async Task<IActionResult> Index()
    {
        var pending = await _db.RoadImages
            .Include(i => i.Road)
            .Include(i => i.Inspection)
            .Include(i => i.UploadedByUser)
            .Where(i => i.ProcessingStatus != ImageProcessingStatus.Completed)
            .OrderByDescending(i => i.UploadedAt)
            .AsNoTracking()
            .ToListAsync();

        var recent = await _db.PavementAssessments
            .Include(a => a.Road)
            .Include(a => a.Inspection)
            .Include(a => a.RoadImage)
            .OrderByDescending(a => a.AssessedAt)
            .Take(12)
            .AsNoTracking()
            .ToListAsync();

        var model = new AIDetectionHubViewModel
        {
            MLHealth = await _aiService.CheckHealthAsync(),
            PendingImages = pending,
            RecentAssessments = recent
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnalyzeImage(int roadImageId)
    {
        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var assessment = await _assessmentService.RunAssessmentForImageAsync(roadImageId, userId, ip);
            TempData["SuccessMessage"] = $"Analysis completed ({assessment.AnalysisMode}) with score {assessment.ConditionScore:F1}/100 ({assessment.ConditionCategory}).";
            return RedirectToAction("Details", "Assessments", new { id = assessment.Id });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"AI analysis failed: {ex.Message}";
            return RedirectToAction(nameof(Index));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AnalyzeAllPending()
    {
        var pendingIds = await _db.RoadImages
            .Where(i => i.ProcessingStatus != ImageProcessingStatus.Completed)
            .OrderBy(i => i.UploadedAt)
            .Select(i => i.Id)
            .ToListAsync();

        if (pendingIds.Count == 0)
        {
            TempData["WarningMessage"] = "There are no pending or failed images in the queue.";
            return RedirectToAction(nameof(Index));
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        int succeeded = 0;
        var errors = new List<string>();

        foreach (var id in pendingIds)
        {
            try
            {
                await _assessmentService.RunAssessmentForImageAsync(id, userId, ip);
                succeeded++;
            }
            catch (Exception ex)
            {
                errors.Add($"Image #{id}: {ex.Message}");
            }
        }

        if (succeeded > 0)
        {
            TempData["SuccessMessage"] = $"Processed {succeeded} queued photograph(s).";
        }
        if (errors.Count > 0)
        {
            TempData["ErrorMessage"] = $"Failed {errors.Count} image(s): {string.Join("; ", errors)}";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/api/detection/health")]
    public async Task<IActionResult> ApiHealth()
    {
        var health = await _aiService.CheckHealthAsync();
        return Json(health);
    }
}
