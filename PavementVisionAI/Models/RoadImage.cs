using System.ComponentModel.DataAnnotations;

namespace PavementVisionAI.Models;

public class RoadImage : BaseEntity
{
    public int RoadId { get; set; }
    public Road? Road { get; set; }

    public int InspectionId { get; set; }
    public Inspection? Inspection { get; set; }

    [Required]
    public string UploadedByUserId { get; set; } = string.Empty;
    public ApplicationUser? UploadedByUser { get; set; }

    [Required]
    [StringLength(260)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [StringLength(260)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required]
    [StringLength(500)]
    public string RelativeFilePath { get; set; } = string.Empty;

    [StringLength(500)]
    public string? AnnotatedFilePath { get; set; }

    [Required]
    [StringLength(60)]
    public string ContentType { get; set; } = string.Empty;

    public long FileSizeBytes { get; set; }
    public int WidthPx { get; set; }
    public int HeightPx { get; set; }

    [StringLength(250)]
    public string? CaptureLocation { get; set; }

    [StringLength(1000)]
    public string? Notes { get; set; }

    public ImageProcessingStatus ProcessingStatus { get; set; } = ImageProcessingStatus.Pending;

    [StringLength(500)]
    public string? ProcessingError { get; set; }

    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; } = false;

    public ICollection<PavementAssessment> PavementAssessments { get; set; } = new List<PavementAssessment>();
}
