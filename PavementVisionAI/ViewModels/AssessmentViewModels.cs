using System.ComponentModel.DataAnnotations;
using PavementVisionAI.Models;

namespace PavementVisionAI.ViewModels;

public class AssessmentResultViewModel
{
    public PavementAssessment Assessment { get; set; } = new();
    public Road Road { get; set; } = new();
    public Inspection Inspection { get; set; } = new();
    public RoadImage RoadImage { get; set; } = new();
    public List<DamageDetection> Detections { get; set; } = new();
    public List<AssessmentReport> ExistingReports { get; set; } = new();
    public List<AuditLog> ReviewAuditTrail { get; set; } = new();
    public ManualReviewViewModel ManualReview { get; set; } = new();
    public AssessmentSetting ScoringConfig { get; set; } = new();
}

public class AssessmentListViewModel
{
    public ConditionCategory? ConditionFilter { get; set; }
    public DamageSeverity? SeverityFilter { get; set; }
    public string? Search { get; set; }
    public List<PavementAssessment> Assessments { get; set; } = new();
    public PaginationViewModel Pagination { get; set; } = new();
}

public class ReportListViewModel
{
    public string? Search { get; set; }
    public List<AssessmentReport> Reports { get; set; } = new();
    public PaginationViewModel Pagination { get; set; } = new();
}

public class ManualReviewViewModel
{
    public int AssessmentId { get; set; }

    [Required]
    [Range(0, 100)]
    [Display(Name = "Verified Condition Score (0–100)")]
    public decimal ConditionScore { get; set; }

    [Required]
    [Display(Name = "Verified Condition Category")]
    public ConditionCategory ConditionCategory { get; set; }

    [Required]
    [Display(Name = "Verified Overall Severity")]
    public DamageSeverity OverallSeverity { get; set; }

    [Required]
    [StringLength(1500)]
    [Display(Name = "Engineering Review & Override Justification")]
    public string ReviewNotes { get; set; } = string.Empty;

    [StringLength(2000)]
    [Display(Name = "Updated Recommendations")]
    public string? Recommendations { get; set; }
}

public class AssessmentSettingViewModel
{
    [Required]
    [StringLength(80)]
    [Display(Name = "Scoring Profile Name")]
    public string ProfileName { get; set; } = "Default Configurable Profile";

    [Range(70, 99)]
    [Display(Name = "GOOD Minimum Score")]
    public int GoodMinScore { get; set; } = 80;

    [Range(40, 85)]
    [Display(Name = "MODERATE Minimum Score")]
    public int ModerateMinScore { get; set; } = 60;

    [Range(10, 65)]
    [Display(Name = "POOR Minimum Score")]
    public int PoorMinScore { get; set; } = 40;

    [Range(1, 40)]
    [Display(Name = "Pothole Weight (pts/defect)")]
    public decimal PotholePenaltyWeight { get; set; } = 12.0m;

    [Range(1, 40)]
    [Display(Name = "Alligator Crack Weight (pts/defect)")]
    public decimal AlligatorCrackPenaltyWeight { get; set; } = 10.0m;

    [Range(1, 30)]
    [Display(Name = "Longitudinal Crack Weight (pts/defect)")]
    public decimal LongitudinalCrackPenaltyWeight { get; set; } = 5.5m;

    [Range(1, 30)]
    [Display(Name = "Transverse Crack Weight (pts/defect)")]
    public decimal TransverseCrackPenaltyWeight { get; set; } = 5.5m;

    [Range(1, 30)]
    [Display(Name = "Surface Deterioration Weight (pts/defect)")]
    public decimal SurfaceDeteriorationPenaltyWeight { get; set; } = 7.5m;

    [Range(0.5, 25)]
    [Display(Name = "Road Patch Weight (pts/defect)")]
    public decimal RoadPatchPenaltyWeight { get; set; } = 3.5m;

    [Range(0.1, 5)]
    [Display(Name = "Affected Area (%) Penalty Multiplier")]
    public decimal AffectedAreaMultiplier { get; set; } = 0.85m;

    [Display(Name = "Allow Labelled Demo Fallback When Python ML Service Is Offline")]
    public bool EnableDemoFallbackWhenMlOffline { get; set; } = true;
}

public class HistoryComparisonViewModel
{
    public int? RoadId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public string? Location { get; set; }
    public ConditionCategory? Condition { get; set; }
    public int? CompareFromId { get; set; }
    public int? CompareToId { get; set; }

    public List<RoadSelectOption> Roads { get; set; } = new();
    public List<PavementAssessment> Assessments { get; set; } = new();
    public PavementAssessment? CompareFromAssessment { get; set; }
    public PavementAssessment? CompareToAssessment { get; set; }
    public List<DeterioratingRoadItem> DeterioratingRoads { get; set; } = new();

    public List<string> TrendLabels { get; set; } = new();
    public List<decimal> TrendScores { get; set; } = new();
    public List<int> TrendDamageCounts { get; set; } = new();
    public PaginationViewModel Pagination { get; set; } = new();
}

public class DeterioratingRoadItem
{
    public int RoadId { get; set; }
    public string RoadCode { get; set; } = string.Empty;
    public string RoadName { get; set; } = string.Empty;
    public decimal PreviousScore { get; set; }
    public decimal LatestScore { get; set; }
    public decimal ScoreDelta { get; set; }
    public ConditionCategory LatestCondition { get; set; }
}
