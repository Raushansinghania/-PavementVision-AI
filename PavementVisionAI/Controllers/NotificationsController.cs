using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;

namespace PavementVisionAI.Controllers;

[Authorize]
public class NotificationsController : Controller
{
    private readonly INotificationService _notifications;
    private readonly UserManager<ApplicationUser> _userManager;

    public NotificationsController(INotificationService notifications, UserManager<ApplicationUser> userManager)
    {
        _notifications = notifications;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(bool unreadOnly = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var roles = await _userManager.GetRolesAsync(user);
        var items = await _notifications.GetNotificationsForUserAsync(user.Id, roles, unreadOnly, 100);
        ViewBag.UnreadOnly = unreadOnly;
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, bool unreadOnly = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var roles = await _userManager.GetRolesAsync(user);
        var ok = await _notifications.MarkAsReadForUserAsync(id, user.Id, roles);
        if (!ok) return NotFound();
        return RedirectToAction(nameof(Index), new { unreadOnly });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(bool unreadOnly = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var roles = await _userManager.GetRolesAsync(user);
        await _notifications.MarkAllAsReadAsync(user.Id, roles);
        TempData["SuccessMessage"] = "All notifications marked as read.";
        return RedirectToAction(nameof(Index), new { unreadOnly });
    }

    [HttpGet]
    public async Task<IActionResult> UnreadCount()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId)) return Json(new { count = 0 });
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return Json(new { count = 0 });
        var roles = await _userManager.GetRolesAsync(user);
        var count = await _notifications.GetUnreadCountAsync(user.Id, roles);
        return Json(new { count });
    }
}
