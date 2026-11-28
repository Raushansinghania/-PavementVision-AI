using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;

namespace PavementVisionAI.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboardService;
    private readonly IAIDetectionService _aiService;

    public DashboardController(IDashboardService dashboardService, IAIDetectionService aiService)
    {
        _dashboardService = dashboardService;
        _aiService = aiService;
    }

    public async Task<IActionResult> Index()
    {
        bool approvedOnly = IsViewerOnly();
        var model = await _dashboardService.GetDashboardDataAsync(approvedOnly);
        ViewBag.MLHealth = await _aiService.CheckHealthAsync();
        return View(model);
    }

    [HttpGet("/api/dashboard/stats")]
    public async Task<IActionResult> StatsApi()
    {
        var model = await _dashboardService.GetDashboardDataAsync(IsViewerOnly());
        return Json(new
        {
            model.TotalRoads,
            model.TotalInspections,
            model.TotalImagesAnalysed,
            model.TotalPotholesDetected,
            model.TotalCracksDetected,
            model.CriticalRoads,
            model.AverageConditionScore,
            conditionDistribution = new { labels = model.ConditionLabels, counts = model.ConditionCounts },
            monthlyInspections = new { labels = model.MonthlyLabels, counts = model.MonthlyInspectionCounts },
            defectComparison = new { labels = model.DefectComparisonLabels, counts = model.DefectComparisonCounts },
            qualityTrends = new { labels = model.QualityTrendLabels, scores = model.QualityTrendScores },
            severityDistribution = new { labels = model.SeverityLabels, counts = model.SeverityCounts }
        });
    }

    private bool IsViewerOnly() =>
        User.IsInRole(AppRoles.Viewer) &&
        !User.IsInRole(AppRoles.Administrator) &&
        !User.IsInRole(AppRoles.RoadInspector);
}
