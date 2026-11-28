using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;

namespace PavementVisionAI.Services;

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _db;

    public NotificationService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task CreateNotificationAsync(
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
        int? roadImageId = null)
    {
        if (!pavementAssessmentId.HasValue && relatedEntityType == "PavementAssessment" && relatedEntityId.HasValue)
        {
            pavementAssessmentId = relatedEntityId.Value;
        }
        else if (!roadId.HasValue && relatedEntityType == "Road" && relatedEntityId.HasValue)
        {
            roadId = relatedEntityId.Value;
        }
        else if (!roadImageId.HasValue && relatedEntityType == "RoadImage" && relatedEntityId.HasValue)
        {
            roadImageId = relatedEntityId.Value;
        }

        if (pavementAssessmentId.HasValue)
        {
            var assessment = await _db.PavementAssessments
                .AsNoTracking()
                .Where(a => a.Id == pavementAssessmentId.Value)
                .Select(a => new { a.Id, a.RoadId, a.RoadImageId })
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException($"Referenced PavementAssessment #{pavementAssessmentId.Value} was not found.");

            roadId ??= assessment.RoadId;
            roadImageId ??= assessment.RoadImageId;
            relatedEntityType ??= "PavementAssessment";
            relatedEntityId ??= assessment.Id;
        }

        if (roadImageId.HasValue)
        {
            var img = await _db.RoadImages
                .AsNoTracking()
                .Where(i => i.Id == roadImageId.Value)
                .Select(i => new { i.Id, i.RoadId })
                .FirstOrDefaultAsync()
                ?? throw new InvalidOperationException($"Referenced RoadImage #{roadImageId.Value} was not found.");

            roadId ??= img.RoadId;
            relatedEntityType ??= "RoadImage";
            relatedEntityId ??= img.Id;
        }

        if (roadId.HasValue)
        {
            bool roadExists = await _db.Roads.AsNoTracking().AnyAsync(r => r.Id == roadId.Value);
            if (!roadExists)
            {
                throw new InvalidOperationException($"Referenced Road #{roadId.Value} was not found.");
            }
            relatedEntityType ??= "Road";
            relatedEntityId ??= roadId.Value;
        }

        var notification = new Notification
        {
            Type = type,
            Severity = severity,
            Title = title,
            Message = message,
            TargetRole = targetRole,
            UserId = userId,
            RelatedEntityType = relatedEntityType,
            RelatedEntityId = relatedEntityId,
            RoadId = roadId,
            PavementAssessmentId = pavementAssessmentId,
            RoadImageId = roadImageId,
            ActionUrl = actionUrl,
            IsRead = false
        };

        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync();
    }

    public async Task<List<Notification>> GetNotificationsForUserAsync(string userId, IList<string> roles, bool unreadOnly = false, int take = 50)
    {
        var query = BuildVisibleQuery(userId, roles);

        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        return await query
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .AsNoTracking()
            .ToListAsync();
    }

    public async Task<int> GetUnreadCountAsync(string userId, IList<string> roles)
    {
        return await BuildVisibleQuery(userId, roles)
            .Where(n => !n.IsRead)
            .CountAsync();
    }

    public async Task MarkAsReadAsync(int notificationId)
    {
        var item = await _db.Notifications.FindAsync(notificationId);
        if (item != null && !item.IsRead)
        {
            item.IsRead = true;
            item.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }
    }

    public async Task<bool> MarkAsReadForUserAsync(int notificationId, string userId, IList<string> roles)
    {
        var item = await BuildVisibleQuery(userId, roles)
            .FirstOrDefaultAsync(n => n.Id == notificationId);

        if (item == null)
        {
            return false;
        }

        if (!item.IsRead)
        {
            item.IsRead = true;
            item.ReadAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();
        }

        return true;
    }

    public async Task MarkAllAsReadAsync(string userId, IList<string> roles)
    {
        var items = await BuildVisibleQuery(userId, roles)
            .Where(n => !n.IsRead)
            .ToListAsync();

        var now = DateTime.UtcNow;
        foreach (var item in items)
        {
            item.IsRead = true;
            item.ReadAt = now;
        }

        await _db.SaveChangesAsync();
    }

    private IQueryable<Notification> BuildVisibleQuery(string userId, IList<string> roles)
    {
        var query = _db.Notifications.Where(n =>
            (n.UserId == userId ||
             (n.UserId == null && (n.TargetRole == null || roles.Contains(n.TargetRole)))) &&
            (!n.PavementAssessmentId.HasValue ||
             _db.PavementAssessments.Any(a =>
                 a.Id == n.PavementAssessmentId.Value &&
                 a.Road != null &&
                 a.Inspection != null &&
                 a.RoadImage != null)) &&
            (!n.RoadId.HasValue ||
             _db.Roads.Any(r => r.Id == n.RoadId.Value)) &&
            (!n.RoadImageId.HasValue ||
             _db.RoadImages.Any(img => img.Id == n.RoadImageId.Value)) &&
            (n.RelatedEntityType != "PavementAssessment" || !n.RelatedEntityId.HasValue ||
             _db.PavementAssessments.Any(a =>
                 a.Id == n.RelatedEntityId.Value &&
                 a.Road != null &&
                 a.Inspection != null &&
                 a.RoadImage != null)) &&
            (n.RelatedEntityType != "Road" || !n.RelatedEntityId.HasValue ||
             _db.Roads.Any(r => r.Id == n.RelatedEntityId.Value)) &&
            (n.RelatedEntityType != "RoadImage" || !n.RelatedEntityId.HasValue ||
             _db.RoadImages.Any(img => img.Id == n.RelatedEntityId.Value)) &&
            (n.RelatedEntityType != "Inspection" || !n.RelatedEntityId.HasValue ||
             _db.Inspections.Any(i => i.Id == n.RelatedEntityId.Value)));

        bool isViewerOnly = !roles.Contains(AppRoles.Administrator) && !roles.Contains(AppRoles.RoadInspector);
        if (isViewerOnly)
        {
            // Viewers may only see assessment and road alerts belonging to approved roads
            query = query.Where(n =>
                (!n.PavementAssessmentId.HasValue ||
                 _db.PavementAssessments.Any(a =>
                     a.Id == n.PavementAssessmentId.Value &&
                     a.Road != null &&
                     a.Road.IsApproved)) &&
                (!n.RoadId.HasValue ||
                 _db.Roads.Any(r =>
                     r.Id == n.RoadId.Value &&
                     r.IsApproved)) &&
                (n.RelatedEntityType != "PavementAssessment" ||
                 !n.RelatedEntityId.HasValue ||
                 _db.PavementAssessments.Any(a =>
                     a.Id == n.RelatedEntityId.Value &&
                     a.Road != null &&
                     a.Road.IsApproved)) &&
                (n.RelatedEntityType != "Road" ||
                 !n.RelatedEntityId.HasValue ||
                 _db.Roads.Any(r =>
                     r.Id == n.RelatedEntityId.Value &&
                     r.IsApproved)));
        }

        return query;
    }
}
