using System.ComponentModel.DataAnnotations;

namespace PavementVisionAI.Models;

public class Notification : BaseEntity
{
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [StringLength(50)]
    public string? TargetRole { get; set; }

    public NotificationType Type { get; set; }
    public AlertSeverity Severity { get; set; }

    [Required]
    [StringLength(160)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(1000)]
    public string Message { get; set; } = string.Empty;

    [StringLength(60)]
    public string? RelatedEntityType { get; set; }

    public int? RelatedEntityId { get; set; }

    public int? RoadId { get; set; }
    public Road? Road { get; set; }

    public int? PavementAssessmentId { get; set; }
    public PavementAssessment? PavementAssessment { get; set; }

    public int? RoadImageId { get; set; }
    public RoadImage? RoadImage { get; set; }

    [StringLength(300)]
    public string? ActionUrl { get; set; }

    public bool IsRead { get; set; } = false;
    public DateTime? ReadAt { get; set; }
}
