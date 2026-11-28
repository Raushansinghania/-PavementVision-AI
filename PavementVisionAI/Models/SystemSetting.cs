using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PavementVisionAI.Models;

/// <summary>
/// Configurable engineering scoring weights and condition thresholds stored in SQL Server.
/// Thresholds are configurable for project evaluation and do not claim to replace an official highway engineering standard (e.g., ASTM D6433 PCI).
/// </summary>
public class AssessmentSetting : BaseEntity
{
    [Required]
    [StringLength(80)]
    public string ProfileName { get; set; } = "Default Configurable Profile";

    public int GoodMinScore { get; set; } = 80;
    public int ModerateMinScore { get; set; } = 60;
    public int PoorMinScore { get; set; } = 40;

    [Column(TypeName = "decimal(6,2)")]
    public decimal PotholePenaltyWeight { get; set; } = 12.0m;

    [Column(TypeName = "decimal(6,2)")]
    public decimal AlligatorCrackPenaltyWeight { get; set; } = 10.0m;

    [Column(TypeName = "decimal(6,2)")]
    public decimal LongitudinalCrackPenaltyWeight { get; set; } = 5.5m;

    [Column(TypeName = "decimal(6,2)")]
    public decimal TransverseCrackPenaltyWeight { get; set; } = 5.5m;

    [Column(TypeName = "decimal(6,2)")]
    public decimal SurfaceDeteriorationPenaltyWeight { get; set; } = 7.5m;

    [Column(TypeName = "decimal(6,2)")]
    public decimal RoadPatchPenaltyWeight { get; set; } = 3.5m;

    [Column(TypeName = "decimal(6,2)")]
    public decimal AffectedAreaMultiplier { get; set; } = 0.85m;

    public bool EnableDemoFallbackWhenMlOffline { get; set; } = true;
    public bool IsActive { get; set; } = true;
}
