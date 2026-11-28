using System.ComponentModel.DataAnnotations;

namespace PavementVisionAI.Models;

public class AuditLog : BaseEntity
{
    public string? UserId { get; set; }
    public ApplicationUser? User { get; set; }

    [StringLength(150)]
    public string? UserEmail { get; set; }

    [Required]
    [StringLength(100)]
    public string Action { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string EntityName { get; set; } = string.Empty;

    [StringLength(60)]
    public string? EntityId { get; set; }

    [StringLength(2000)]
    public string? Details { get; set; }

    public string? OldValuesJson { get; set; }
    public string? NewValuesJson { get; set; }

    [StringLength(64)]
    public string? IpAddress { get; set; }
}
