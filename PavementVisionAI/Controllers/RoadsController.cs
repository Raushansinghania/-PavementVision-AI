using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Controllers;

[Authorize]
public class RoadsController : Controller
{
    private readonly IRoadService _roadService;

    public RoadsController(IRoadService roadService)
    {
        _roadService = roadService;
    }

    public async Task<IActionResult> Index(string? search, string? location, RoadType? roadType, int page = 1)
    {
        var model = await _roadService.GetRoadsAsync(search, location, roadType, approvedOnly: IsViewerOnly(), page: page);
        return View(model);
    }

    public async Task<IActionResult> Details(int id)
    {
        var model = await _roadService.GetRoadDetailsAsync(id, approvedOnly: IsViewerOnly());
        if (model == null) return NotFound();
        return View(model);
    }

    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public IActionResult Create()
    {
        return View(new RoadFormViewModel
        {
            RoadCode = $"RD-{DateTime.UtcNow:MMddHHmm}"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public async Task<IActionResult> Create(RoadFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var road = await _roadService.CreateRoadAsync(model, userId, ip);
            TempData["SuccessMessage"] = $"Road {road.RoadCode} ({road.Name}) added successfully.";
            return RedirectToAction(nameof(Details), new { id = road.Id });
        }
        catch (Exception ex) when (ex.InnerException?.Message.Contains("IX_Roads_RoadCode", StringComparison.OrdinalIgnoreCase) == true ||
                                   ex.Message.Contains("RoadCode", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.RoadCode), "A road with this Road Code already exists.");
            return View(model);
        }
    }

    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public async Task<IActionResult> Edit(int id)
    {
        var road = await _roadService.GetByIdAsync(id);
        if (road == null) return NotFound();

        return View(new RoadFormViewModel
        {
            Id = road.Id,
            RoadCode = road.RoadCode,
            Name = road.Name,
            Location = road.Location,
            City = road.City,
            State = road.State,
            RoadType = road.RoadType,
            LengthKm = road.LengthKm,
            SurfaceMaterial = road.SurfaceMaterial,
            Description = road.Description,
            IsApproved = road.IsApproved
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Administrator},{AppRoles.RoadInspector}")]
    public async Task<IActionResult> Edit(int id, RoadFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var updated = await _roadService.UpdateRoadAsync(id, model, userId, ip);
            if (!updated) return NotFound();

            TempData["SuccessMessage"] = $"Road {model.RoadCode} updated successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }
        catch (Exception ex) when (ex.InnerException?.Message.Contains("IX_Roads_RoadCode", StringComparison.OrdinalIgnoreCase) == true ||
                                   ex.Message.Contains("RoadCode", StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(model.RoadCode), "A road with this Road Code already exists.");
            return View(model);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Administrator)]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var deleted = await _roadService.SoftDeleteRoadAsync(id, userId, ip);
        if (!deleted) return NotFound();

        TempData["SuccessMessage"] = "Road record archived successfully.";
        return RedirectToAction(nameof(Index));
    }

    private bool IsViewerOnly() =>
        User.IsInRole(AppRoles.Viewer) &&
        !User.IsInRole(AppRoles.Administrator) &&
        !User.IsInRole(AppRoles.RoadInspector);
}
