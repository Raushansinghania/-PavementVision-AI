using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PavementVisionAI.Models;

public class Road : BaseEntity
{
    [Required]
    [StringLength(30)]
    public string RoadCode { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    public string Location { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string State { get; set; } = string.Empty;

    [Required]
    public RoadType RoadType { get; set; }

    [Range(0.01, 10000)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal LengthKm { get; set; }

    [StringLength(80)]
    public string? SurfaceMaterial { get; set; } = "Asphalt";

    [StringLength(1000)]
    public string? Description { get; set; }

    public DateTime DateAdded { get; set; } = DateTime.UtcNow;

    public bool IsApproved { get; set; } = true;
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAt { get; set; }

    public string? CreatedByUserId { get; set; }
    public ApplicationUser? CreatedByUser { get; set; }

    public ICollection<RoadImage> RoadImages { get; set; } = new List<RoadImage>();
    public ICollection<Inspection> Inspections { get; set; } = new List<Inspection>();
    public ICollection<PavementAssessment> PavementAssessments { get; set; } = new List<PavementAssessment>();
}
