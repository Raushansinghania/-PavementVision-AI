using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PavementVisionAI.Models;

public class DamageDetection : BaseEntity
{
    public int PavementAssessmentId { get; set; }
    public PavementAssessment? PavementAssessment { get; set; }

    public DefectCategory Category { get; set; }

    [Column(TypeName = "decimal(5,4)")]
    public decimal Confidence { get; set; }

    public DamageSeverity Severity { get; set; }

    public int BBoxX { get; set; }
    public int BBoxY { get; set; }
    public int BBoxWidth { get; set; }
    public int BBoxHeight { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal AffectedAreaPercentage { get; set; }

    [StringLength(500)]
    public string? Description { get; set; }
}
