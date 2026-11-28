using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace PavementVisionAI.Services;

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _db;
    private readonly IWebHostEnvironment _env;
    private readonly IImageStorageService _storage;
    private readonly IAuditService _audit;

    static ReportService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public ReportService(
        ApplicationDbContext db,
        IWebHostEnvironment env,
        IImageStorageService storage,
        IAuditService audit)
    {
        _db = db;
        _env = env;
        _storage = storage;
        _audit = audit;
    }

    public async Task<AssessmentReport> GeneratePdfReportAsync(int assessmentId, string userId, string? ipAddress)
    {
        var assessment = await _db.PavementAssessments
            .Include(a => a.Road)
            .Include(a => a.Inspection).ThenInclude(i => i!.Inspector)
            .Include(a => a.RoadImage)
            .Include(a => a.Inspector)
            .Include(a => a.ReviewedByUser)
            .Include(a => a.DamageDetections)
            .FirstOrDefaultAsync(a => a.Id == assessmentId)
            ?? throw new InvalidOperationException($"Assessment #{assessmentId} was not found.");

        var generatedBy = await _db.Users.FindAsync(userId);
        var generatedAt = DateTime.UtcNow;
        var reportCode = $"RPT-{generatedAt:yyyyMMdd}-{assessment.Id:D4}-{Guid.NewGuid().ToString("N")[..4].ToUpperInvariant()}";

        var reportsDir = Path.Combine(_env.ContentRootPath, "App_Data", "Reports");
        Directory.CreateDirectory(reportsDir);

        var fileName = $"{reportCode}.pdf";
        var physicalPath = Path.Combine(reportsDir, fileName);

        byte[]? originalImgBytes = null;
        if (assessment.RoadImage != null && !string.IsNullOrEmpty(assessment.RoadImage.RelativeFilePath))
        {
            var p = _storage.ResolvePhysicalPath(assessment.RoadImage.RelativeFilePath);
            if (File.Exists(p)) originalImgBytes = await File.ReadAllBytesAsync(p);
        }

        byte[]? annotatedImgBytes = null;
        if (assessment.RoadImage != null && !string.IsNullOrEmpty(assessment.RoadImage.AnnotatedFilePath))
        {
            var p = _storage.ResolvePhysicalPath(assessment.RoadImage.AnnotatedFilePath);
            if (File.Exists(p)) annotatedImgBytes = await File.ReadAllBytesAsync(p);
        }

        string statusHex = assessment.ConditionCategory switch
        {
            ConditionCategory.Good => "#15803D",
            ConditionCategory.Moderate => "#D97706",
            ConditionCategory.Poor => "#EA580C",
            _ => "#DC2626"
        };

        string aiModeLabel = assessment.IsVerifiedAI
            ? $"Verified YOLO AI Model ({assessment.ModelName})"
            : $"{assessment.AnalysisMode} ({assessment.ModelName}) — Unverified / Experimental";

        Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(28);
                page.PageColor(Colors.White);
                page.DefaultTextStyle(x => x.FontSize(9.5f).FontColor("#1E293B"));

                // 1. Header with Project Title & SVG Logo
                page.Header().Column(headerCol =>
                {
                    headerCol.Item().Row(row =>
                    {
                        row.ConstantItem(42).Height(42).Svg("""
                            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64">
                              <rect width="64" height="64" rx="12" fill="#0F2744"/>
                              <path d="M18 52 L27 12 H37 L46 52 Z" fill="#1E4E8C"/>
                              <line x1="32" y1="16" x2="32" y2="24" stroke="#38BDF8" stroke-width="3" stroke-linecap="round"/>
                              <line x1="32" y1="30" x2="32" y2="38" stroke="#38BDF8" stroke-width="3" stroke-linecap="round"/>
                              <line x1="32" y1="44" x2="32" y2="50" stroke="#38BDF8" stroke-width="3" stroke-linecap="round"/>
                            </svg>
                            """);

                        row.RelativeItem().PaddingLeft(12).Column(titleCol =>
                        {
                            titleCol.Item().Text("PavementVision AI").FontSize(18).Bold().FontColor("#0F2744");
                            titleCol.Item().Text("Automatic Assessment of Pavement Condition Based on Road Photographs")
                                .FontSize(9).FontColor("#475569");
                        });

                        row.ConstantItem(155).AlignRight().Column(metaCol =>
                        {
                            metaCol.Item().AlignRight().Text($"Report: {reportCode}").Bold().FontSize(9.5f).FontColor("#0F2744");
                            metaCol.Item().AlignRight().Text($"Inspection: {assessment.Inspection?.InspectionCode}").FontSize(8.5f).FontColor("#475569");
                            metaCol.Item().AlignRight().Text($"Generated: {generatedAt:yyyy-MM-dd HH:mm} UTC").FontSize(8).FontColor("#64748B");
                        });
                    });

                    headerCol.Item().PaddingTop(8).LineHorizontal(1.5f).LineColor("#0F2744");
                });

                // Body
                page.Content().PaddingVertical(12).Column(col =>
                {
                    col.Spacing(10);

                    // Road & Inspector Details + Score Banner
                    col.Item().Row(row =>
                    {
                        row.RelativeItem(2).Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(10).Column(info =>
                        {
                            info.Spacing(3);
                            info.Item().Text("ROAD & INSPECTION METADATA").Bold().FontSize(9).FontColor("#0F2744");
                            info.Item().Text($"Road: {assessment.Road?.RoadCode} — {assessment.Road?.Name}").SemiBold();
                            info.Item().Text($"Location: {assessment.Road?.Location}, {assessment.Road?.City}, {assessment.Road?.State}");
                            info.Item().Text($"Road Type: {assessment.Road?.RoadType} | Length: {assessment.Road?.LengthKm:F2} km");
                            info.Item().Text($"Inspection Site: {assessment.Inspection?.InspectionLocation}");
                            info.Item().Text($"Inspection Date: {assessment.Inspection?.InspectionDate:yyyy-MM-dd HH:mm} UTC");
                            info.Item().Text($"Inspector: {assessment.Inspector?.FullName ?? assessment.Inspector?.Email ?? "N/A"}");
                            info.Item().Text($"Detection Engine: {aiModeLabel}").FontSize(8.5f).FontColor("#1E4E8C");
                        });

                        row.ConstantItem(10);

                        row.RelativeItem(1).Border(1.5f).BorderColor(statusHex).Background("#FFFFFF").Padding(10).Column(scoreBox =>
                        {
                            scoreBox.Spacing(3);
                            scoreBox.Item().AlignCenter().Text("CONDITION SCORE").Bold().FontSize(8.5f).FontColor("#475569");
                            scoreBox.Item().AlignCenter().Text($"{assessment.ConditionScore:F1} / 100").Bold().FontSize(22).FontColor(statusHex);
                            scoreBox.Item().AlignCenter().Background(statusHex).PaddingHorizontal(10).PaddingVertical(3)
                                .Text(assessment.ConditionCategory.ToString().ToUpperInvariant()).Bold().FontSize(10).FontColor(Colors.White);
                            scoreBox.Item().PaddingTop(4).AlignCenter().Text($"Severity: {assessment.OverallSeverity}").SemiBold();
                            scoreBox.Item().AlignCenter().Text($"Defects: {assessment.TotalDamageCount} | Area: {assessment.AffectedAreaPercentage:F1}%").FontSize(8.5f);
                            scoreBox.Item().AlignCenter().Text($"Avg Confidence: {assessment.AverageConfidence * 100:F1}%").FontSize(8.5f);
                        });
                    });

                    // Original & Annotated Photographs
                    col.Item().Text("VISUAL INSPECTION & AI ANNOTATION").Bold().FontSize(10).FontColor("#0F2744");
                    col.Item().Row(imgRow =>
                    {
                        imgRow.RelativeItem().Border(1).BorderColor("#CBD5E1").Padding(6).Column(c =>
                        {
                            c.Item().Text("Original Road Photograph").SemiBold().FontSize(8.5f).FontColor("#475569");
                            if (originalImgBytes != null)
                                c.Item().PaddingTop(4).Height(155).Image(originalImgBytes).FitArea();
                            else
                                c.Item().PaddingTop(20).AlignCenter().Text("Original photograph unavailable").Italic();
                        });

                        imgRow.ConstantItem(10);

                        imgRow.RelativeItem().Border(1).BorderColor("#CBD5E1").Padding(6).Column(c =>
                        {
                            c.Item().Text("Annotated Defect Detection Photograph").SemiBold().FontSize(8.5f).FontColor("#475569");
                            if (annotatedImgBytes != null)
                                c.Item().PaddingTop(4).Height(155).Image(annotatedImgBytes).FitArea();
                            else
                                c.Item().PaddingTop(20).AlignCenter().Text("Annotated photograph unavailable").Italic();
                        });
                    });

                    // Detected Damage Categories & Confidence Table
                    col.Item().Text("DETECTED DEFECT BREAKDOWN & SEVERITY ANALYSIS").Bold().FontSize(10).FontColor("#0F2744");
                    if (assessment.DamageDetections.Any())
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(columns =>
                            {
                                columns.ConstantColumn(28);
                                columns.RelativeColumn(2.2f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(1.2f);
                                columns.RelativeColumn(2.4f);
                            });

                            table.Header(header =>
                            {
                                string[] cols = { "#", "Defect Category", "Confidence", "Severity", "Area (%)", "Bounding Box / Notes" };
                                foreach (var label in cols)
                                {
                                    header.Cell().Background("#0F2744").Padding(5).Text(label).Bold().FontSize(8.5f).FontColor(Colors.White);
                                }
                            });

                            int idx = 1;
                            foreach (var det in assessment.DamageDetections.OrderByDescending(d => d.Severity))
                            {
                                var bg = idx % 2 == 0 ? "#F8FAFC" : "#FFFFFF";
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(idx.ToString());
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(det.Category.ToString()).SemiBold();
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text($"{det.Confidence * 100:F1}%");
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text(det.Severity.ToString());
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4).Text($"{det.AffectedAreaPercentage:F2}%");
                                table.Cell().Background(bg).BorderBottom(0.5f).BorderColor("#E2E8F0").Padding(4)
                                    .Text($"[{det.BBoxX},{det.BBoxY},{det.BBoxWidth}x{det.BBoxHeight}] {det.Description}").FontSize(8);
                                idx++;
                            }
                        });
                    }
                    else
                    {
                        col.Item().Border(1).BorderColor("#BBF7D0").Background("#F0FDF4").Padding(8)
                            .Text("No significant pavement defects were detected in this photograph.");
                    }

                    // Assessment Summary & Recommendations
                    col.Item().Border(1).BorderColor("#CBD5E1").Background("#F8FAFC").Padding(9).Column(sumCol =>
                    {
                        sumCol.Spacing(4);
                        sumCol.Item().Text("ASSESSMENT SUMMARY").Bold().FontSize(9).FontColor("#0F2744");
                        sumCol.Item().Text(assessment.Summary);

                        if (assessment.IsManuallyReviewed)
                        {
                            sumCol.Item().PaddingTop(4).Text($"ENGINEER REVIEW APPLIED ({assessment.ReviewedAt:yyyy-MM-dd HH:mm} UTC by {assessment.ReviewedByUser?.FullName ?? "Reviewer"}):")
                                .Bold().FontSize(8.5f).FontColor("#1E4E8C");
                            sumCol.Item().Text(assessment.ReviewNotes ?? string.Empty).Italic();
                        }

                        sumCol.Item().PaddingTop(4).Text("ENGINEERING RECOMMENDATIONS").Bold().FontSize(9).FontColor("#0F2744");
                        sumCol.Item().Text(assessment.Recommendations);
                    });

                    // Explicit Methodology Disclosure
                    col.Item().Border(1).BorderColor("#E2E8F0").Background("#FFFBEB").Padding(7)
                        .Text("Methodology Note: Condition scores (GOOD 80-100, MODERATE 60-79, POOR 40-59, CRITICAL 0-39) are computed using PavementVision AI's configurable project scoring weights and do not claim to represent an official highway engineering standard (such as ASTM D6433 PCI). " +
                              (assessment.IsVerifiedAI ? "Detections were produced by a loaded YOLO model." : "Detections were generated using experimental OpenCV / Demo fallback mode and require human engineering verification."))
                        .FontSize(7.8f).FontColor("#78350F");
                });

                page.Footer().AlignCenter().Text(x =>
                {
                    x.Span("PavementVision AI Inspection Report | Generated by ");
                    x.Span(generatedBy?.FullName ?? generatedBy?.Email ?? "System").SemiBold();
                    x.Span($" on {generatedAt:yyyy-MM-dd HH:mm} UTC | Page ");
                    x.CurrentPageNumber();
                    x.Span(" of ");
                    x.TotalPages();
                });
            });
        }).GeneratePdf(physicalPath);

        var fileInfo = new FileInfo(physicalPath);
        var report = new AssessmentReport
        {
            ReportCode = reportCode,
            InspectionId = assessment.InspectionId,
            PavementAssessmentId = assessment.Id,
            GeneratedByUserId = userId,
            Title = $"Pavement Inspection Report — {assessment.Road?.RoadCode} ({assessment.Road?.Name})",
            FileName = fileName,
            FilePath = Path.Combine("App_Data", "Reports", fileName),
            FileSizeBytes = fileInfo.Length,
            GeneratedAt = generatedAt
        };

        _db.AssessmentReports.Add(report);
        await _db.SaveChangesAsync();

        await _audit.LogAsync(userId, generatedBy?.Email, "GenerateReport", "AssessmentReport", report.Id.ToString(),
            $"Generated PDF inspection report {report.ReportCode} for Assessment #{assessment.Id}.", ipAddress: ipAddress);

        return report;
    }

    public async Task<ReportListViewModel> GetReportsAsync(
        string? search,
        bool approvedRoadsOnly = false,
        int page = 1,
        int pageSize = PaginationViewModel.DefaultPageSize)
    {
        var query = _db.AssessmentReports
            .Include(r => r.Inspection).ThenInclude(i => i!.Road)
            .Include(r => r.PavementAssessment)
            .Include(r => r.GeneratedByUser)
            .AsNoTracking()
            .AsQueryable();

        if (approvedRoadsOnly)
        {
            query = query.Where(r => r.Inspection != null && r.Inspection.Road != null && r.Inspection.Road.IsApproved);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(r =>
                r.ReportCode.ToLower().Contains(term) ||
                r.Title.ToLower().Contains(term) ||
                (r.Inspection != null && r.Inspection.Road != null &&
                 (r.Inspection.Road.Name.ToLower().Contains(term) || r.Inspection.Road.RoadCode.ToLower().Contains(term))));
        }

        var totalItems = await query.CountAsync();
        (page, pageSize) = PaginationViewModel.NormalizePage(page, totalItems, pageSize);

        var reports = await query
            .OrderByDescending(r => r.GeneratedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new ReportListViewModel
        {
            Search = search,
            Reports = reports,
            Pagination = new PaginationViewModel
            {
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                Controller = "Reports",
                Action = "Index",
                RouteValues = new Dictionary<string, string?>
                {
                    ["search"] = search
                }
            }
        };
    }

    public async Task<AssessmentReport?> GetReportByIdAsync(int reportId)
    {
        return await _db.AssessmentReports
            .Include(r => r.Inspection).ThenInclude(i => i!.Road)
            .FirstOrDefaultAsync(r => r.Id == reportId);
    }

    public string ResolveReportPhysicalPath(string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(_env.ContentRootPath, relativePath));
        var reportsRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "App_Data", "Reports"));
        if (!full.StartsWith(reportsRoot, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Invalid report path.");
        }
        return full;
    }
}
