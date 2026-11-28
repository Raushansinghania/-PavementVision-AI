using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PavementVisionAI.Models;

public class PavementAssessment : BaseEntity
{
    public int RoadId { get; set; }
    public Road? Road { get; set; }

    public int InspectionId { get; set; }
    public Inspection? Inspection { get; set; }

    public int RoadImageId { get; set; }
    public RoadImage? RoadImage { get; set; }

    [Required]
    public string InspectorId { get; set; } = string.Empty;
    public ApplicationUser? Inspector { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal ConditionScore { get; set; }

    public ConditionCategory ConditionCategory { get; set; }
    public DamageSeverity OverallSeverity { get; set; }

    public int TotalDamageCount { get; set; }
    public int PotholeCount { get; set; }
    public int CrackCount { get; set; }
    public int OtherDefectCount { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal AffectedAreaPercentage { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal AverageConfidence { get; set; }

    public AnalysisMode AnalysisMode { get; set; } = AnalysisMode.OpenCvExperimental;
    public bool IsVerifiedAI { get; set; } = false;

    [StringLength(120)]
    public string ModelName { get; set; } = string.Empty;

    public double ProcessingTimeMs { get; set; }

    [StringLength(2000)]
    public string Summary { get; set; } = string.Empty;

    [StringLength(2000)]
    public string Recommendations { get; set; } = string.Empty;

    public DateTime AssessedAt { get; set; } = DateTime.UtcNow;

    // Manual engineering review & override tracking
    public bool IsManuallyReviewed { get; set; } = false;
    public string? ReviewedByUserId { get; set; }
    public ApplicationUser? ReviewedByUser { get; set; }
    public DateTime? ReviewedAt { get; set; }

    [StringLength(1500)]
    public string? ReviewNotes { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal? OriginalConditionScore { get; set; }
    public ConditionCategory? OriginalConditionCategory { get; set; }

    public bool IsDeleted { get; set; } = false;

    public ICollection<DamageDetection> DamageDetections { get; set; } = new List<DamageDetection>();
    public ICollection<AssessmentReport> AssessmentReports { get; set; } = new List<AssessmentReport>();
}
