using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Controllers;

[Authorize(Roles = AppRoles.Administrator)]
public class SettingsController : Controller
{
    private readonly IPavementAssessmentService _assessmentService;
    private readonly IAIDetectionService _aiService;
    private readonly IAuditService _audit;

    public SettingsController(
        IPavementAssessmentService assessmentService,
        IAIDetectionService aiService,
        IAuditService audit)
    {
        _assessmentService = assessmentService;
        _aiService = aiService;
        _audit = audit;
    }

    public async Task<IActionResult> Index()
    {
        var s = await _assessmentService.GetActiveSettingsAsync();
        ViewBag.MLHealth = await _aiService.CheckHealthAsync();
        ViewBag.RecentAuditLogs = await _audit.GetRecentLogsAsync(20);

        return View(new AssessmentSettingViewModel
        {
            ProfileName = s.ProfileName,
            GoodMinScore = s.GoodMinScore,
            ModerateMinScore = s.ModerateMinScore,
            PoorMinScore = s.PoorMinScore,
            PotholePenaltyWeight = s.PotholePenaltyWeight,
            AlligatorCrackPenaltyWeight = s.AlligatorCrackPenaltyWeight,
            LongitudinalCrackPenaltyWeight = s.LongitudinalCrackPenaltyWeight,
            TransverseCrackPenaltyWeight = s.TransverseCrackPenaltyWeight,
            SurfaceDeteriorationPenaltyWeight = s.SurfaceDeteriorationPenaltyWeight,
            RoadPatchPenaltyWeight = s.RoadPatchPenaltyWeight,
            AffectedAreaMultiplier = s.AffectedAreaMultiplier,
            EnableDemoFallbackWhenMlOffline = s.EnableDemoFallbackWhenMlOffline
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(AssessmentSettingViewModel model)
    {
        if (model.GoodMinScore <= model.ModerateMinScore || model.ModerateMinScore <= model.PoorMinScore)
        {
            ModelState.AddModelError(string.Empty, "Thresholds must satisfy: GOOD > MODERATE > POOR.");
        }

        if (!ModelState.IsValid)
        {
            ViewBag.MLHealth = await _aiService.CheckHealthAsync();
            ViewBag.RecentAuditLogs = await _audit.GetRecentLogsAsync(20);
            return View(model);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _assessmentService.UpdateSettingsAsync(model, userId, ip);

        TempData["SuccessMessage"] = "Pavement assessment scoring weights & system settings saved.";
        return RedirectToAction(nameof(Index));
    }
}
