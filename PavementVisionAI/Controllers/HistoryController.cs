using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;

namespace PavementVisionAI.Controllers;

[Authorize]
public class HistoryController : Controller
{
    private readonly IPavementAssessmentService _assessmentService;

    public HistoryController(IPavementAssessmentService assessmentService)
    {
        _assessmentService = assessmentService;
    }

    public async Task<IActionResult> Index(
        int? roadId,
        DateTime? fromDate,
        DateTime? toDate,
        string? location,
        ConditionCategory? condition,
        int? compareFromId,
        int? compareToId,
        int page = 1)
    {
        var model = await _assessmentService.GetHistoryComparisonAsync(
            roadId, fromDate, toDate, location, condition, compareFromId, compareToId,
            approvedRoadsOnly: IsViewerOnly(), page: page);

        return View(model);
    }

    private bool IsViewerOnly() =>
        User.IsInRole(AppRoles.Viewer) &&
        !User.IsInRole(AppRoles.Administrator) &&
        !User.IsInRole(AppRoles.RoadInspector);
}
