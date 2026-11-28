using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Controllers;

[Authorize]
public class AssessmentsController : Controller
{
    private readonly IPavementAssessmentService _assessmentService;

    public AssessmentsController(IPavementAssessmentService assessmentService)
    {
        _assessmentService = assessmentService;
    }

    public async Task<IActionResult> Index(ConditionCategory? condition, DamageSeverity? severity, string? search, int page = 1)
    {
        var model = await _assessmentService.GetAssessmentsAsync(condition, severity, search, approvedRoadsOnly: IsViewerOnly(), page: page);
        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _assessmentService.GetAssessmentDetailsAsync(id);
        if (model == null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return View("NotFound", id);
        }

        if (IsViewerOnly() && !model.Road.IsApproved)
        {
            return Forbid();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public async Task<IActionResult> Reanalyse(int id)
    {
        var existing = await _assessmentService.GetAssessmentDetailsAsync(id);
        if (existing == null) return NotFound();

        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var newAssessment = await _assessmentService.RunAssessmentForImageAsync(existing.RoadImage.Id, userId, ip);
            TempData["SuccessMessage"] = $"Image reanalysed successfully ({newAssessment.AnalysisMode}). New Assessment #{newAssessment.Id} created.";
            return RedirectToAction(nameof(Details), new { id = newAssessment.Id });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Reanalysis failed: {ex.Message}";
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public async Task<IActionResult> SubmitReview(ManualReviewViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please provide valid review values and justification notes.";
            return RedirectToAction(nameof(Details), new { id = model.AssessmentId });
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var ok = await _assessmentService.ApplyManualReviewAsync(model, userId, ip);
        if (!ok) return NotFound();

        TempData["SuccessMessage"] = "Engineering review saved and recorded in the audit trail.";
        return RedirectToAction(nameof(Details), new { id = model.AssessmentId });
    }

    private bool IsViewerOnly() =>
        User.IsInRole(AppRoles.Viewer) &&
        !User.IsInRole(AppRoles.Administrator) &&
        !User.IsInRole(AppRoles.RoadInspector);
}
