using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;

namespace PavementVisionAI.Controllers;

[Authorize]
public class ReportsController : Controller
{
    private readonly IReportService _reportService;

    public ReportsController(IReportService reportService)
    {
        _reportService = reportService;
    }

    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        var model = await _reportService.GetReportsAsync(search, approvedRoadsOnly: IsViewerOnly(), page: page);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public async Task<IActionResult> Generate(int assessmentId, bool downloadImmediately = false)
    {
        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var report = await _reportService.GeneratePdfReportAsync(assessmentId, userId, ip);

            if (downloadImmediately)
            {
                return RedirectToAction(nameof(Download), new { id = report.Id });
            }

            TempData["SuccessMessage"] = $"PDF Report {report.ReportCode} generated successfully.";
            return RedirectToAction("Details", "Assessments", new { id = assessmentId });
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"Failed to generate PDF report: {ex.Message}";
            return RedirectToAction("Details", "Assessments", new { id = assessmentId });
        }
    }

    public async Task<IActionResult> Download(int id)
    {
        var report = await _reportService.GetReportByIdAsync(id);
        if (report == null) return NotFound();

        if (IsViewerOnly() && report.Inspection?.Road?.IsApproved == false)
        {
            return Forbid();
        }

        var physicalPath = _reportService.ResolveReportPhysicalPath(report.FilePath);
        if (!System.IO.File.Exists(physicalPath))
        {
            return NotFound("Report file not found on server.");
        }

        var bytes = await System.IO.File.ReadAllBytesAsync(physicalPath);
        return File(bytes, "application/pdf", report.FileName);
    }

    private bool IsViewerOnly() =>
        User.IsInRole(AppRoles.Viewer) &&
        !User.IsInRole(AppRoles.Administrator) &&
        !User.IsInRole(AppRoles.RoadInspector);
}
