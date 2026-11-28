using System.ComponentModel.DataAnnotations;
using PavementVisionAI.Models;

namespace PavementVisionAI.ViewModels;

public class RoadSelectOption
{
    public int Id { get; set; }
    public string DisplayText { get; set; } = string.Empty;
    public string DefaultLocation { get; set; } = string.Empty;
}

public class RoadFormViewModel
{
    public int? Id { get; set; }

    [Required]
    [StringLength(30)]
    [Display(Name = "Road ID / Code")]
    public string RoadCode { get; set; } = string.Empty;

    [Required]
    [StringLength(150)]
    [Display(Name = "Road Name")]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(200)]
    [Display(Name = "Road Location / Corridor")]
    public string Location { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string City { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string State { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Road Type")]
    public RoadType RoadType { get; set; } = RoadType.Arterial;

    [Required]
    [Range(0.01, 10000)]
    [Display(Name = "Road Length (km)")]
    public decimal LengthKm { get; set; } = 1.00m;

    [StringLength(80)]
    [Display(Name = "Surface Material")]
    public string? SurfaceMaterial { get; set; } = "Asphalt";

    [StringLength(1000)]
    [Display(Name = "Road Description")]
    public string? Description { get; set; }

    [Display(Name = "Approved for Public/Viewer Access")]
    public bool IsApproved { get; set; } = true;
}

public class RoadSummaryItemViewModel
{
    public int Id { get; set; }
    public string RoadCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Location { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public RoadType RoadType { get; set; }
    public decimal LengthKm { get; set; }
    public DateTime DateAdded { get; set; }
    public bool IsApproved { get; set; }
    public int InspectionCount { get; set; }
    public decimal? LatestConditionScore { get; set; }
    public ConditionCategory? LatestConditionCategory { get; set; }
}

public class RoadListViewModel
{
    public string? Search { get; set; }
    public string? Location { get; set; }
    public RoadType? RoadType { get; set; }
    public List<RoadSummaryItemViewModel> Roads { get; set; } = new();
    public List<string> AvailableLocations { get; set; } = new();
    public PaginationViewModel Pagination { get; set; } = new();
}

public class RoadDetailsViewModel
{
    public Road Road { get; set; } = new();
    public List<Inspection> Inspections { get; set; } = new();
    public List<PavementAssessment> Assessments { get; set; } = new();
    public decimal? AverageScore { get; set; }
    public int TotalDefectsFound { get; set; }
}
