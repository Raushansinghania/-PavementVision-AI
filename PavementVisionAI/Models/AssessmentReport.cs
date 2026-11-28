using System.ComponentModel.DataAnnotations;

namespace PavementVisionAI.Models;

public class AssessmentReport : BaseEntity
{
    [Required]
    [StringLength(40)]
    public string ReportCode { get; set; } = string.Empty;

    public int InspectionId { get; set; }
    public Inspection? Inspection { get; set; }

    public int PavementAssessmentId { get; set; }
    public PavementAssessment? PavementAssessment { get; set; }

    [Required]
    public string GeneratedByUserId { get; set; } = string.Empty;
    public ApplicationUser? GeneratedByUser { get; set; }

    [Required]
    [StringLength(200)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(260)]
    public string FileName { get; set; } = string.Empty;

    [Required]
    [StringLength(500)]
    public string FilePath { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; } = false;
}
