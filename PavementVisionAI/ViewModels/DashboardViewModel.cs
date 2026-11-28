using PavementVisionAI.Models;

namespace PavementVisionAI.ViewModels;

public class DashboardViewModel
{
    // Top KPI cards (100% database-driven)
    public int TotalRoads { get; set; }
    public int TotalInspections { get; set; }
    public int TotalImagesAnalysed { get; set; }
    public int TotalPotholesDetected { get; set; }
    public int TotalCracksDetected { get; set; }
    public int CriticalRoads { get; set; }
    public decimal AverageConditionScore { get; set; }

    // Chart 1: Road condition distribution (Good, Moderate, Poor, Critical)
    public List<string> ConditionLabels { get; set; } = new();
    public List<int> ConditionCounts { get; set; } = new();

    // Chart 2: Monthly inspection statistics
    public List<string> MonthlyLabels { get; set; } = new();
    public List<int> MonthlyInspectionCounts { get; set; } = new();

    // Chart 3: Pothole vs Crack detection
    public List<string> DefectComparisonLabels { get; set; } = new();
    public List<int> DefectComparisonCounts { get; set; } = new();

    // Chart 4: Road quality trends (avg condition score over recent months)
    public List<string> QualityTrendLabels { get; set; } = new();
    public List<decimal> QualityTrendScores { get; set; } = new();

    // Chart 5: Damage severity distribution
    public List<string> SeverityLabels { get; set; } = new();
    public List<int> SeverityCounts { get; set; } = new();

    // Additional sections
    public List<Inspection> RecentInspections { get; set; } = new();
    public List<RoadImage> RecentImages { get; set; } = new();
    public List<PavementAssessment> CriticalRoadAlerts { get; set; } = new();
    public List<AuditLog> LatestActivity { get; set; } = new();
}
