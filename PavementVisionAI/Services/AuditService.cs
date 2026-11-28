using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;

namespace PavementVisionAI.Services;

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _db;

    public AuditService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task LogAsync(
        string? userId,
        string? userEmail,
        string action,
        string entityName,
        string? entityId,
        string? details,
        string? oldValuesJson = null,
        string? newValuesJson = null,
        string? ipAddress = null)
    {
        var log = new AuditLog
        {
            UserId = userId,
            UserEmail = userEmail,
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Details = details,
            OldValuesJson = oldValuesJson,
            NewValuesJson = newValuesJson,
            IpAddress = ipAddress
        };

        _db.AuditLogs.Add(log);
        await _db.SaveChangesAsync();
    }

    public async Task<List<AuditLog>> GetRecentLogsAsync(int take = 50)
    {
        return await _db.AuditLogs
            .Include(a => a.User)
            .OrderByDescending(a => a.CreatedAt)
            .Take(take)
            .AsNoTracking()
            .ToListAsync();
    }
}
