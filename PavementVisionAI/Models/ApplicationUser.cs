using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;

namespace PavementVisionAI.Models;

public class ApplicationUser : IdentityUser
{
    [Required]
    [StringLength(120)]
    public string FullName { get; set; } = string.Empty;

    [StringLength(120)]
    public string? Department { get; set; }

    [StringLength(100)]
    public string? JobTitle { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Road> CreatedRoads { get; set; } = new List<Road>();
    public ICollection<Inspection> Inspections { get; set; } = new List<Inspection>();
    public ICollection<RoadImage> UploadedImages { get; set; } = new List<RoadImage>();
    public ICollection<PavementAssessment> AssessmentsConducted { get; set; } = new List<PavementAssessment>();
    public ICollection<PavementAssessment> AssessmentsReviewed { get; set; } = new List<PavementAssessment>();
    public ICollection<AssessmentReport> GeneratedReports { get; set; } = new List<AssessmentReport>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
