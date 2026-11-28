using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Services;

public class RoadService : IRoadService
{
    private readonly ApplicationDbContext _db;
    private readonly IAuditService _audit;

    public RoadService(ApplicationDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    public async Task<RoadListViewModel> GetRoadsAsync(
        string? search,
        string? location,
        RoadType? roadType,
        bool approvedOnly = false,
        int page = 1,
        int pageSize = PaginationViewModel.DefaultPageSize)
    {
        var query = _db.Roads
            .AsNoTracking()
            .AsQueryable();

        if (approvedOnly)
        {
            query = query.Where(r => r.IsApproved);
        }

        var availableLocations = await _db.Roads
            .Where(r => !approvedOnly || r.IsApproved)
            .Select(r => r.City + ", " + r.State)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(r =>
                r.RoadCode.ToLower().Contains(term) ||
                r.Name.ToLower().Contains(term) ||
                r.Location.ToLower().Contains(term) ||
                r.City.ToLower().Contains(term) ||
                r.State.ToLower().Contains(term));
        }

        if (!string.IsNullOrWhiteSpace(location))
        {
            var loc = location.Trim().ToLower();
            query = query.Where(r =>
                (r.City + ", " + r.State).ToLower() == loc ||
                r.City.ToLower().Contains(loc) ||
                r.State.ToLower().Contains(loc) ||
                r.Location.ToLower().Contains(loc));
        }

        if (roadType.HasValue)
        {
            query = query.Where(r => r.RoadType == roadType.Value);
        }

        var totalItems = await query.CountAsync();
        (page, pageSize) = PaginationViewModel.NormalizePage(page, totalItems, pageSize);

        var roads = await query
            .OrderByDescending(r => r.DateAdded)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new RoadSummaryItemViewModel
            {
                Id = r.Id,
                RoadCode = r.RoadCode,
                Name = r.Name,
                Location = r.Location,
                City = r.City,
                State = r.State,
                RoadType = r.RoadType,
                LengthKm = r.LengthKm,
                DateAdded = r.DateAdded,
                IsApproved = r.IsApproved,
                InspectionCount = r.Inspections.Count,
                LatestConditionScore = r.PavementAssessments
                    .OrderByDescending(a => a.AssessedAt)
                    .Select(a => (decimal?)a.ConditionScore)
                    .FirstOrDefault(),
                LatestConditionCategory = r.PavementAssessments
                    .OrderByDescending(a => a.AssessedAt)
                    .Select(a => (ConditionCategory?)a.ConditionCategory)
                    .FirstOrDefault()
            })
            .ToListAsync();

        return new RoadListViewModel
        {
            Search = search,
            Location = location,
            RoadType = roadType,
            Roads = roads,
            AvailableLocations = availableLocations,
            Pagination = new PaginationViewModel
            {
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                Controller = "Roads",
                Action = "Index",
                RouteValues = new Dictionary<string, string?>
                {
                    ["search"] = search,
                    ["location"] = location,
                    ["roadType"] = roadType.HasValue ? ((int)roadType.Value).ToString() : null
                }
            }
        };
    }

    public async Task<RoadDetailsViewModel?> GetRoadDetailsAsync(int id, bool approvedOnly = false)
    {
        var road = await _db.Roads
            .Include(r => r.CreatedByUser)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id && (!approvedOnly || r.IsApproved));

        if (road == null) return null;

        var inspections = await _db.Inspections
            .Include(i => i.Inspector)
            .Include(i => i.RoadImages)
            .Where(i => i.RoadId == id)
            .OrderByDescending(i => i.InspectionDate)
            .AsNoTracking()
            .ToListAsync();

        var assessments = await _db.PavementAssessments
            .Include(a => a.Inspector)
            .Include(a => a.RoadImage)
            .Include(a => a.DamageDetections)
            .Where(a => a.RoadId == id)
            .OrderByDescending(a => a.AssessedAt)
            .AsNoTracking()
            .ToListAsync();

        return new RoadDetailsViewModel
        {
            Road = road,
            Inspections = inspections,
            Assessments = assessments,
            AverageScore = assessments.Count > 0 ? Math.Round(assessments.Average(a => a.ConditionScore), 1) : null,
            TotalDefectsFound = assessments.Sum(a => a.TotalDamageCount)
        };
    }

    public async Task<Road?> GetByIdAsync(int id)
    {
        return await _db.Roads.FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<Road> CreateRoadAsync(RoadFormViewModel model, string userId, string? ipAddress)
    {
        var road = new Road
        {
            RoadCode = model.RoadCode.Trim().ToUpperInvariant(),
            Name = model.Name.Trim(),
            Location = model.Location.Trim(),
            City = model.City.Trim(),
            State = model.State.Trim(),
            RoadType = model.RoadType,
            LengthKm = model.LengthKm,
            SurfaceMaterial = string.IsNullOrWhiteSpace(model.SurfaceMaterial) ? "Asphalt" : model.SurfaceMaterial.Trim(),
            Description = model.Description?.Trim(),
            IsApproved = model.IsApproved,
            DateAdded = DateTime.UtcNow,
            CreatedByUserId = userId
        };

        _db.Roads.Add(road);
        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        await _audit.LogAsync(userId, user?.Email, "Create", "Road", road.Id.ToString(),
            $"Added road {road.RoadCode} - {road.Name} ({road.City}, {road.State}).", ipAddress: ipAddress);

        return road;
    }

    public async Task<bool> UpdateRoadAsync(int id, RoadFormViewModel model, string userId, string? ipAddress)
    {
        var road = await _db.Roads.FirstOrDefaultAsync(r => r.Id == id);
        if (road == null) return false;

        road.RoadCode = model.RoadCode.Trim().ToUpperInvariant();
        road.Name = model.Name.Trim();
        road.Location = model.Location.Trim();
        road.City = model.City.Trim();
        road.State = model.State.Trim();
        road.RoadType = model.RoadType;
        road.LengthKm = model.LengthKm;
        road.SurfaceMaterial = string.IsNullOrWhiteSpace(model.SurfaceMaterial) ? "Asphalt" : model.SurfaceMaterial.Trim();
        road.Description = model.Description?.Trim();
        road.IsApproved = model.IsApproved;

        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        await _audit.LogAsync(userId, user?.Email, "Update", "Road", road.Id.ToString(),
            $"Updated road {road.RoadCode} - {road.Name}.", ipAddress: ipAddress);

        return true;
    }

    public async Task<bool> SoftDeleteRoadAsync(int id, string userId, string? ipAddress)
    {
        var road = await _db.Roads.FirstOrDefaultAsync(r => r.Id == id);
        if (road == null) return false;

        road.IsDeleted = true;
        road.DeletedAt = DateTime.UtcNow;

        var inspections = await _db.Inspections.Where(i => i.RoadId == id).ToListAsync();
        foreach (var insp in inspections)
        {
            insp.IsDeleted = true;
        }

        var images = await _db.RoadImages.Where(img => img.RoadId == id).ToListAsync();
        foreach (var img in images)
        {
            img.IsDeleted = true;
        }

        var assessments = await _db.PavementAssessments.Where(a => a.RoadId == id).ToListAsync();
        var assessmentIds = assessments.Select(a => a.Id).ToList();
        foreach (var assess in assessments)
        {
            assess.IsDeleted = true;
        }

        var inspectionIds = inspections.Select(i => i.Id).ToList();
        var reportList = await _db.AssessmentReports
            .Where(r => assessmentIds.Contains(r.PavementAssessmentId) || inspectionIds.Contains(r.InspectionId))
            .ToListAsync();
        foreach (var rpt in reportList)
        {
            rpt.IsDeleted = true;
        }

        var imageIds = images.Select(img => img.Id).ToList();
        var staleNotifications = await _db.Notifications
            .Where(n => !n.IsRead && (
                n.RoadId == id ||
                (n.PavementAssessmentId.HasValue && assessmentIds.Contains(n.PavementAssessmentId.Value)) ||
                (n.RoadImageId.HasValue && imageIds.Contains(n.RoadImageId.Value)) ||
                (n.RelatedEntityId.HasValue && (
                    (n.RelatedEntityType == "Road" && n.RelatedEntityId.Value == id) ||
                    (n.RelatedEntityType == "Inspection" && inspectionIds.Contains(n.RelatedEntityId.Value)) ||
                    (n.RelatedEntityType == "RoadImage" && imageIds.Contains(n.RelatedEntityId.Value)) ||
                    (n.RelatedEntityType == "PavementAssessment" && assessmentIds.Contains(n.RelatedEntityId.Value))))))
            .ToListAsync();
        var now = DateTime.UtcNow;
        foreach (var notif in staleNotifications)
        {
            notif.IsRead = true;
            notif.ReadAt = now;
        }

        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        await _audit.LogAsync(userId, user?.Email, "Delete", "Road", road.Id.ToString(),
            $"Soft-deleted road {road.RoadCode} - {road.Name} and archived {inspections.Count} inspection(s).", ipAddress: ipAddress);

        return true;
    }

    public async Task<List<RoadSelectOption>> GetRoadSelectOptionsAsync()
    {
        return await _db.Roads
            .OrderBy(r => r.Name)
            .Select(r => new RoadSelectOption
            {
                Id = r.Id,
                DisplayText = $"{r.RoadCode} — {r.Name} ({r.City}, {r.State})",
                DefaultLocation = r.Location
            })
            .AsNoTracking()
            .ToListAsync();
    }
}
