using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Services;

public class DashboardService : IDashboardService
{
    private readonly ApplicationDbContext _db;

    public DashboardService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<DashboardViewModel> GetDashboardDataAsync(bool approvedRoadsOnly = false)
    {
        var roadsQuery = _db.Roads.AsNoTracking().AsQueryable();
        var inspectionsQuery = _db.Inspections.Include(i => i.Road).Include(i => i.Inspector).AsNoTracking().AsQueryable();
        var imagesQuery = _db.RoadImages.Include(img => img.Road).Include(img => img.UploadedByUser).AsNoTracking().AsQueryable();
        var assessmentsQuery = _db.PavementAssessments.Include(a => a.Road).Include(a => a.Inspector).Include(a => a.RoadImage).AsNoTracking().AsQueryable();

        if (approvedRoadsOnly)
        {
            roadsQuery = roadsQuery.Where(r => r.IsApproved);
            inspectionsQuery = inspectionsQuery.Where(i => i.Road != null && i.Road.IsApproved);
            imagesQuery = imagesQuery.Where(img => img.Road != null && img.Road.IsApproved);
            assessmentsQuery = assessmentsQuery.Where(a => a.Road != null && a.Road.IsApproved);
        }

        var totalRoads = await roadsQuery.CountAsync();
        var totalInspections = await inspectionsQuery.CountAsync();
        var totalImagesAnalysed = await imagesQuery.CountAsync(img => img.ProcessingStatus == ImageProcessingStatus.Completed);

        var allAssessments = await assessmentsQuery.ToListAsync();
        var allDetections = await _db.DamageDetections
            .Include(d => d.PavementAssessment).ThenInclude(a => a!.Road)
            .Where(d => !approvedRoadsOnly || (d.PavementAssessment != null && d.PavementAssessment.Road != null && d.PavementAssessment.Road.IsApproved))
            .AsNoTracking()
            .ToListAsync();

        var totalPotholes = allDetections.Count(d => d.Category == DefectCategory.Pothole);
        var totalCracks = allDetections.Count(d => d.Category is DefectCategory.LongitudinalCrack or DefectCategory.TransverseCrack or DefectCategory.AlligatorCrack);

        // Critical roads based on each road's latest assessment
        var latestPerRoad = allAssessments
            .GroupBy(a => a.RoadId)
            .Select(g => g.OrderByDescending(a => a.AssessedAt).First())
            .ToList();

        var criticalRoadsCount = latestPerRoad.Count(a => a.ConditionCategory == ConditionCategory.Critical);
        var avgScore = allAssessments.Count > 0 ? Math.Round(allAssessments.Average(a => a.ConditionScore), 1) : 0m;

        // Chart 1: Road condition distribution
        var conditionCategories = new[] { ConditionCategory.Good, ConditionCategory.Moderate, ConditionCategory.Poor, ConditionCategory.Critical };
        var conditionLabels = conditionCategories.Select(c => c.ToString()).ToList();
        var conditionCounts = conditionCategories.Select(c => latestPerRoad.Count(a => a.ConditionCategory == c)).ToList();

        // Chart 2 & 4: Last 6 months inspection count & avg road quality trend
        var now = DateTime.UtcNow;
        var monthStarts = Enumerable.Range(0, 6)
            .Select(offset => new DateTime(now.Year, now.Month, 1).AddMonths(-(5 - offset)))
            .ToList();

        var allInspections = await inspectionsQuery.ToListAsync();
        var monthlyLabels = monthStarts.Select(m => m.ToString("MMM yyyy")).ToList();
        var monthlyInspectionCounts = monthStarts
            .Select(m => allInspections.Count(i => i.InspectionDate.Year == m.Year && i.InspectionDate.Month == m.Month))
            .ToList();

        var qualityTrendScores = monthStarts
            .Select(m =>
            {
                var monthAssessments = allAssessments.Where(a => a.AssessedAt.Year == m.Year && a.AssessedAt.Month == m.Month).ToList();
                return monthAssessments.Count > 0 ? Math.Round(monthAssessments.Average(a => a.ConditionScore), 1) : 0m;
            })
            .ToList();

        // Chart 3: Pothole vs Crack breakdown by defect category
        var defectCategories = Enum.GetValues<DefectCategory>();
        var defectLabels = defectCategories.Select(c => c.ToString()).ToList();
        var defectCounts = defectCategories.Select(c => allDetections.Count(d => d.Category == c)).ToList();

        // Chart 5: Damage severity distribution
        var severities = new[] { DamageSeverity.Low, DamageSeverity.Medium, DamageSeverity.High, DamageSeverity.Critical };
        var severityLabels = severities.Select(s => s.ToString()).ToList();
        var severityCounts = severities.Select(s => allDetections.Count(d => d.Severity == s)).ToList();

        return new DashboardViewModel
        {
            TotalRoads = totalRoads,
            TotalInspections = totalInspections,
            TotalImagesAnalysed = totalImagesAnalysed,
            TotalPotholesDetected = totalPotholes,
            TotalCracksDetected = totalCracks,
            CriticalRoads = criticalRoadsCount,
            AverageConditionScore = avgScore,
            ConditionLabels = conditionLabels,
            ConditionCounts = conditionCounts,
            MonthlyLabels = monthlyLabels,
            MonthlyInspectionCounts = monthlyInspectionCounts,
            DefectComparisonLabels = defectLabels,
            DefectComparisonCounts = defectCounts,
            QualityTrendLabels = monthlyLabels,
            QualityTrendScores = qualityTrendScores,
            SeverityLabels = severityLabels,
            SeverityCounts = severityCounts,
            RecentInspections = allInspections.OrderByDescending(i => i.InspectionDate).Take(6).ToList(),
            RecentImages = await imagesQuery.OrderByDescending(img => img.UploadedAt).Take(6).ToListAsync(),
            CriticalRoadAlerts = latestPerRoad
                .Where(a => a.ConditionCategory is ConditionCategory.Critical or ConditionCategory.Poor)
                .OrderBy(a => a.ConditionScore)
                .Take(6)
                .ToList(),
            LatestActivity = await _db.AuditLogs
                .Include(l => l.User)
                .Where(l => !approvedRoadsOnly || (l.EntityName != "ApplicationUser" && l.EntityName != "AssessmentSetting"))
                .OrderByDescending(l => l.CreatedAt)
                .Take(8)
                .AsNoTracking()
                .ToListAsync()
        };
    }
}
