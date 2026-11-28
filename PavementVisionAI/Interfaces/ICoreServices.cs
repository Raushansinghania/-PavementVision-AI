using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Interfaces;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardDataAsync(bool approvedRoadsOnly = false);
}

public interface INotificationService
{
    Task CreateNotificationAsync(
        NotificationType type,
        AlertSeverity severity,
        string title,
        string message,
        string? targetRole = null,
        string? userId = null,
        string? relatedEntityType = null,
        int? relatedEntityId = null,
        string? actionUrl = null,
        int? roadId = null,
        int? pavementAssessmentId = null,
        int? roadImageId = null);

    Task<List<Notification>> GetNotificationsForUserAsync(string userId, IList<string> roles, bool unreadOnly = false, int take = 50);
    Task<int> GetUnreadCountAsync(string userId, IList<string> roles);
    Task MarkAsReadAsync(int notificationId);
    Task<bool> MarkAsReadForUserAsync(int notificationId, string userId, IList<string> roles);
    Task MarkAllAsReadAsync(string userId, IList<string> roles);
}

public interface IAuditService
{
    Task LogAsync(
        string? userId,
        string? userEmail,
        string action,
        string entityName,
        string? entityId,
        string? details,
        string? oldValuesJson = null,
        string? newValuesJson = null,
        string? ipAddress = null);

    Task<List<AuditLog>> GetRecentLogsAsync(int take = 50);
}
