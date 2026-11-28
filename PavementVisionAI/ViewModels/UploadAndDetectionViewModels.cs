using System.ComponentModel.DataAnnotations;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;

namespace PavementVisionAI.ViewModels;

public class ImageUploadViewModel
{
    [Required(ErrorMessage = "Please select a road.")]
    [Display(Name = "Associated Road")]
    public int RoadId { get; set; }

    [Required(ErrorMessage = "Inspection location is required.")]
    [StringLength(250)]
    [Display(Name = "Inspection Location / Chainage")]
    public string InspectionLocation { get; set; } = string.Empty;

    [StringLength(60)]
    [Display(Name = "Weather Condition")]
    public string? WeatherCondition { get; set; } = "Clear / Dry";

    [StringLength(2000)]
    [Display(Name = "Inspection Notes")]
    public string? Notes { get; set; }

    [Display(Name = "Run AI Pavement Analysis Immediately")]
    public bool RunAnalysisImmediately { get; set; } = true;

    [Required(ErrorMessage = "Please select at least one road photograph (JPG, JPEG, or PNG).")]
    [Display(Name = "Road Photographs")]
    public List<IFormFile> Photos { get; set; } = new();

    public List<RoadSelectOption> Roads { get; set; } = new();
    public MLServiceHealthDto? MLHealth { get; set; }
}

public class AIDetectionHubViewModel
{
    public MLServiceHealthDto MLHealth { get; set; } = new(false, "UNKNOWN", false, "None", string.Empty);
    public List<RoadImage> PendingImages { get; set; } = new();
    public List<PavementAssessment> RecentAssessments { get; set; } = new();
}
