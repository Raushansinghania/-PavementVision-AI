using System.ComponentModel.DataAnnotations;

namespace PavementVisionAI.Models;

public class Inspection : BaseEntity
{
    [Required]
    [StringLength(40)]
    public string InspectionCode { get; set; } = string.Empty;

    public int RoadId { get; set; }
    public Road? Road { get; set; }

    [Required]
    public string InspectorId { get; set; } = string.Empty;
    public ApplicationUser? Inspector { get; set; }

    public DateTime InspectionDate { get; set; } = DateTime.UtcNow;

    [Required]
    [StringLength(250)]
    public string InspectionLocation { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Notes { get; set; }

    [StringLength(60)]
    public string? WeatherCondition { get; set; }

    public InspectionStatus Status { get; set; } = InspectionStatus.Pending;

    public bool IsDeleted { get; set; } = false;

    public ICollection<RoadImage> RoadImages { get; set; } = new List<RoadImage>();
    public ICollection<PavementAssessment> PavementAssessments { get; set; } = new List<PavementAssessment>();
    public ICollection<AssessmentReport> AssessmentReports { get; set; } = new List<AssessmentReport>();
}
