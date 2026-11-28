using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Controllers;

[Authorize(Roles = AppRoles.Administrator)]
public class UsersController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _db;
    private readonly IAuditService _audit;

    public UsersController(UserManager<ApplicationUser> userManager, ApplicationDbContext db, IAuditService audit)
    {
        _userManager = userManager;
        _db = db;
        _audit = audit;
    }

    public async Task<IActionResult> Index()
    {
        var users = await _userManager.Users.OrderByDescending(u => u.CreatedAt).ToListAsync();
        var inspectionCounts = await _db.Inspections
            .GroupBy(i => i.InspectorId)
            .Select(g => new { InspectorId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.InspectorId, x => x.Count);

        var items = new List<UserManagementItemViewModel>();
        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            items.Add(new UserManagementItemViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Department = u.Department,
                JobTitle = u.JobTitle,
                Role = roles.FirstOrDefault() ?? AppRoles.Viewer,
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt,
                InspectionCount = inspectionCounts.GetValueOrDefault(u.Id, 0)
            });
        }

        ViewBag.CreateModel = new AdminCreateUserViewModel();
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminCreateUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m));
            TempData["ErrorMessage"] = string.Join(" ", errors);
            return RedirectToAction(nameof(Index));
        }

        var role = AppRoles.All.Contains(model.Role) ? model.Role : AppRoles.RoadInspector;
        var existing = await _userManager.FindByEmailAsync(model.Email.Trim());
        if (existing != null)
        {
            TempData["ErrorMessage"] = "A user with this email already exists.";
            return RedirectToAction(nameof(Index));
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            FullName = model.FullName.Trim(),
            Department = model.Department?.Trim(),
            JobTitle = model.JobTitle?.Trim(),
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = string.Join(" ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        await _userManager.AddToRoleAsync(user, role);

        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        await _audit.LogAsync(adminId, User.Identity?.Name, "CreateUser", "ApplicationUser", user.Id,
            $"Admin created user {user.Email} with role {role}.", ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString());

        TempData["SuccessMessage"] = $"User {user.FullName} ({role}) created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string id, string role)
    {
        if (!AppRoles.All.Contains(role)) return BadRequest();
        var target = await _userManager.FindByIdAsync(id);
        if (target == null) return NotFound();

        var currentAdminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (target.Id == currentAdminId && role != AppRoles.Administrator)
        {
            TempData["ErrorMessage"] = "You cannot demote your own active Administrator account.";
            return RedirectToAction(nameof(Index));
        }

        var existingRoles = await _userManager.GetRolesAsync(target);
        var removeRes = await _userManager.RemoveFromRolesAsync(target, existingRoles);
        if (!removeRes.Succeeded)
        {
            TempData["ErrorMessage"] = string.Join(" ", removeRes.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        var addRes = await _userManager.AddToRoleAsync(target, role);
        if (!addRes.Succeeded)
        {
            TempData["ErrorMessage"] = string.Join(" ", addRes.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        await _audit.LogAsync(currentAdminId, User.Identity?.Name, "ChangeRole", "ApplicationUser", target.Id,
            $"Changed role for {target.Email} to {role}.", ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString());

        TempData["SuccessMessage"] = $"Updated role for {target.FullName} to {role}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string id)
    {
        var target = await _userManager.FindByIdAsync(id);
        if (target == null) return NotFound();

        var currentAdminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (target.Id == currentAdminId)
        {
            TempData["ErrorMessage"] = "You cannot deactivate your own account.";
            return RedirectToAction(nameof(Index));
        }

        target.IsActive = !target.IsActive;
        await _userManager.UpdateAsync(target);

        await _audit.LogAsync(currentAdminId, User.Identity?.Name, "ToggleUserActive", "ApplicationUser", target.Id,
            $"Set IsActive={target.IsActive} for {target.Email}.", ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString());

        TempData["SuccessMessage"] = $"User {target.FullName} is now {(target.IsActive ? "Active" : "Deactivated")}.";
        return RedirectToAction(nameof(Index));
    }
}
