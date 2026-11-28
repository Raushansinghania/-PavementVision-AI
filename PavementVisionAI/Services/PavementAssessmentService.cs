using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Services;

public class PavementAssessmentService : IPavementAssessmentService
{
    private readonly ApplicationDbContext _db;
    private readonly IAIDetectionService _aiService;
    private readonly IImageStorageService _storage;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;

    public PavementAssessmentService(
        ApplicationDbContext db,
        IAIDetectionService aiService,
        IImageStorageService storage,
        INotificationService notifications,
        IAuditService audit)
    {
        _db = db;
        _aiService = aiService;
        _storage = storage;
        _notifications = notifications;
        _audit = audit;
    }

    public async Task<AssessmentSetting> GetActiveSettingsAsync()
    {
        var setting = await _db.AssessmentSettings.FirstOrDefaultAsync(s => s.IsActive);
        if (setting == null)
        {
            setting = new AssessmentSetting { IsActive = true };
            _db.AssessmentSettings.Add(setting);
            await _db.SaveChangesAsync();
        }
        return setting;
    }

    public async Task UpdateSettingsAsync(AssessmentSettingViewModel model, string userId, string? ipAddress)
    {
        var setting = await GetActiveSettingsAsync();
        var oldJson = JsonSerializer.Serialize(new
        {
            setting.ProfileName,
            setting.GoodMinScore,
            setting.ModerateMinScore,
            setting.PoorMinScore,
            setting.PotholePenaltyWeight,
            setting.AlligatorCrackPenaltyWeight,
            setting.LongitudinalCrackPenaltyWeight,
            setting.TransverseCrackPenaltyWeight,
            setting.SurfaceDeteriorationPenaltyWeight,
            setting.RoadPatchPenaltyWeight,
            setting.AffectedAreaMultiplier,
            setting.EnableDemoFallbackWhenMlOffline
        });

        setting.ProfileName = model.ProfileName.Trim();
        setting.GoodMinScore = model.GoodMinScore;
        setting.ModerateMinScore = model.ModerateMinScore;
        setting.PoorMinScore = model.PoorMinScore;
        setting.PotholePenaltyWeight = model.PotholePenaltyWeight;
        setting.AlligatorCrackPenaltyWeight = model.AlligatorCrackPenaltyWeight;
        setting.LongitudinalCrackPenaltyWeight = model.LongitudinalCrackPenaltyWeight;
        setting.TransverseCrackPenaltyWeight = model.TransverseCrackPenaltyWeight;
        setting.SurfaceDeteriorationPenaltyWeight = model.SurfaceDeteriorationPenaltyWeight;
        setting.RoadPatchPenaltyWeight = model.RoadPatchPenaltyWeight;
        setting.AffectedAreaMultiplier = model.AffectedAreaMultiplier;
        setting.EnableDemoFallbackWhenMlOffline = model.EnableDemoFallbackWhenMlOffline;

        await _db.SaveChangesAsync();

        var user = await _db.Users.FindAsync(userId);
        await _audit.LogAsync(userId, user?.Email, "UpdateSettings", "AssessmentSetting", setting.Id.ToString(),
            "Updated configurable pavement scoring weights and thresholds.", oldJson, JsonSerializer.Serialize(model), ipAddress);
    }

    public async Task<PavementAssessment> RunAssessmentForImageAsync(
        int roadImageId,
        string userId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var roadImage = await _db.RoadImages
            .Include(img => img.Road)
            .Include(img => img.Inspection)
            .FirstOrDefaultAsync(img => img.Id == roadImageId, cancellationToken)
            ?? throw new InvalidOperationException($"RoadImage {roadImageId} was not found.");

        var settings = await GetActiveSettingsAsync();
        roadImage.ProcessingStatus = ImageProcessingStatus.Processing;
        roadImage.ProcessingError = null;
        if (roadImage.Inspection != null)
        {
            roadImage.Inspection.Status = InspectionStatus.Processing;
        }
        await _db.SaveChangesAsync(cancellationToken);

        var physicalPath = _storage.ResolvePhysicalPath(roadImage.RelativeFilePath);
        var aiResult = await _aiService.AnalyzeImageAsync(physicalPath, settings.EnableDemoFallbackWhenMlOffline, cancellationToken);

        if (!aiResult.Success)
        {
            roadImage.ProcessingStatus = ImageProcessingStatus.Failed;
            roadImage.ProcessingError = aiResult.ErrorMessage;
            if (roadImage.Inspection != null)
            {
                roadImage.Inspection.Status = InspectionStatus.Failed;
            }
            await _db.SaveChangesAsync(cancellationToken);

            await _notifications.CreateNotificationAsync(
                NotificationType.ProcessingFailed,
                AlertSeverity.Critical,
                $"Image Processing Failed: {roadImage.Road?.RoadCode ?? "Road"}",
                aiResult.ErrorMessage ?? "AI/OpenCV analysis pipeline failed.",
                targetRole: AppRoles.Administrator,
                relatedEntityType: "RoadImage",
                relatedEntityId: roadImage.Id,
                actionUrl: "/Detection",
                roadId: roadImage.RoadId,
                roadImageId: roadImage.Id);

            throw new InvalidOperationException(aiResult.ErrorMessage ?? "Image analysis failed.");
        }

        if (aiResult.AnnotatedImageBytes is { Length: > 0 })
        {
            roadImage.AnnotatedFilePath = await _storage.SaveAnnotatedImageAsync(
                aiResult.AnnotatedImageBytes,
                roadImage.StoredFileName,
                cancellationToken);
        }

        roadImage.ProcessingStatus = ImageProcessingStatus.Completed;

        // Calculate configurable condition score
        decimal totalPenalty = 0m;
        decimal totalArea = 0m;

        foreach (var det in aiResult.Detections)
        {
            decimal baseWeight = det.Category switch
            {
                DefectCategory.Pothole => settings.PotholePenaltyWeight,
                DefectCategory.AlligatorCrack => settings.AlligatorCrackPenaltyWeight,
                DefectCategory.LongitudinalCrack => settings.LongitudinalCrackPenaltyWeight,
                DefectCategory.TransverseCrack => settings.TransverseCrackPenaltyWeight,
                DefectCategory.SurfaceDeterioration => settings.SurfaceDeteriorationPenaltyWeight,
                DefectCategory.RoadPatch => settings.RoadPatchPenaltyWeight,
                _ => 5.0m
            };

            decimal severityMult = det.Severity switch
            {
                DamageSeverity.Critical => 1.85m,
                DamageSeverity.High => 1.40m,
                DamageSeverity.Medium => 1.00m,
                _ => 0.60m
            };

            totalPenalty += baseWeight * severityMult;
            totalArea += det.AffectedAreaPercentage;
        }

        decimal clampedArea = Math.Min(100m, Math.Round(totalArea, 2));
        decimal areaPenalty = Math.Min(25m, clampedArea * settings.AffectedAreaMultiplier);
        decimal score = Math.Round(Math.Clamp(100m - totalPenalty - areaPenalty, 0m, 100m), 2);

        ConditionCategory category = score >= settings.GoodMinScore
            ? ConditionCategory.Good
            : score >= settings.ModerateMinScore
                ? ConditionCategory.Moderate
                : score >= settings.PoorMinScore
                    ? ConditionCategory.Poor
                    : ConditionCategory.Critical;

        int potholeCount = aiResult.Detections.Count(d => d.Category == DefectCategory.Pothole);
        int crackCount = aiResult.Detections.Count(d => d.Category is DefectCategory.LongitudinalCrack or DefectCategory.TransverseCrack or DefectCategory.AlligatorCrack);
        int otherCount = aiResult.Detections.Count - potholeCount - crackCount;

        DamageSeverity overallSeverity = DetermineOverallSeverity(aiResult.Detections, category);
        decimal avgConfidence = aiResult.Detections.Count > 0
            ? Math.Round(aiResult.Detections.Average(d => d.Confidence), 4)
            : 1.0000m;

        var summary = BuildSummary(roadImage.Road, aiResult, score, category, potholeCount, crackCount, otherCount);
        var recommendations = BuildRecommendations(category, potholeCount, crackCount, aiResult.IsVerifiedAI);

        var assessment = new PavementAssessment
        {
            RoadId = roadImage.RoadId,
            InspectionId = roadImage.InspectionId,
            RoadImageId = roadImage.Id,
            InspectorId = userId,
            ConditionScore = score,
            ConditionCategory = category,
            OverallSeverity = overallSeverity,
            TotalDamageCount = aiResult.Detections.Count,
            PotholeCount = potholeCount,
            CrackCount = crackCount,
            OtherDefectCount = otherCount,
            AffectedAreaPercentage = clampedArea,
            AverageConfidence = avgConfidence,
            AnalysisMode = aiResult.AnalysisMode,
            IsVerifiedAI = aiResult.IsVerifiedAI,
            ModelName = aiResult.ModelName,
            ProcessingTimeMs = aiResult.ProcessingTimeMs,
            Summary = summary,
            Recommendations = recommendations,
            AssessedAt = DateTime.UtcNow
        };

        foreach (var det in aiResult.Detections)
        {
            assessment.DamageDetections.Add(new DamageDetection
            {
                Category = det.Category,
                Confidence = det.Confidence,
                Severity = det.Severity,
                BBoxX = det.BBoxX,
                BBoxY = det.BBoxY,
                BBoxWidth = det.BBoxWidth,
                BBoxHeight = det.BBoxHeight,
                AffectedAreaPercentage = det.AffectedAreaPercentage,
                Description = det.Description
            });
        }

        _db.PavementAssessments.Add(assessment);

        if (roadImage.Inspection != null)
        {
            roadImage.Inspection.Status = !aiResult.IsVerifiedAI || category is ConditionCategory.Poor or ConditionCategory.Critical
                ? InspectionStatus.RequiresReview
                : InspectionStatus.Completed;
        }

        await _db.SaveChangesAsync(cancellationToken);

        var user = await _db.Users.FindAsync(new object[] { userId }, cancellationToken);
        await _audit.LogAsync(userId, user?.Email, "AnalyzeImage", "PavementAssessment", assessment.Id.ToString(),
            $"Assessed {roadImage.Road?.RoadCode} image #{roadImage.Id} using {assessment.AnalysisMode} ({assessment.ModelName}). Score={score} ({category}).",
            ipAddress: ipAddress);

        await TriggerAlertsAsync(assessment, roadImage.Road);

        return assessment;
    }

    public async Task<List<PavementAssessment>> RunAssessmentForInspectionAsync(
        int inspectionId,
        string userId,
        string? ipAddress,
        CancellationToken cancellationToken = default)
    {
        var images = await _db.RoadImages
            .Where(img => img.InspectionId == inspectionId)
            .OrderBy(img => img.Id)
            .ToListAsync(cancellationToken);

        var results = new List<PavementAssessment>();
        foreach (var img in images)
        {
            var assessment = await RunAssessmentForImageAsync(img.Id, userId, ipAddress, cancellationToken);
            results.Add(assessment);
        }
        return results;
    }

    public async Task<AssessmentResultViewModel?> GetAssessmentDetailsAsync(int assessmentId)
    {
        var assessment = await _db.PavementAssessments
            .Include(a => a.Road)
            .Include(a => a.Inspection).ThenInclude(i => i!.Inspector)
            .Include(a => a.RoadImage)
            .Include(a => a.Inspector)
            .Include(a => a.ReviewedByUser)
            .Include(a => a.DamageDetections)
            .Include(a => a.AssessmentReports)
            .AsSplitQuery()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assessmentId);

        if (assessment == null || assessment.Road == null || assessment.Inspection == null || assessment.RoadImage == null)
        {
            return null;
        }

        var auditTrail = await _db.AuditLogs
            .Include(l => l.User)
            .Where(l => l.EntityName == "PavementAssessment" && l.EntityId == assessment.Id.ToString())
            .OrderByDescending(l => l.CreatedAt)
            .AsNoTracking()
            .ToListAsync();

        var settings = await GetActiveSettingsAsync();

        return new AssessmentResultViewModel
        {
            Assessment = assessment,
            Road = assessment.Road,
            Inspection = assessment.Inspection,
            RoadImage = assessment.RoadImage,
            Detections = assessment.DamageDetections.OrderByDescending(d => d.Severity).ThenByDescending(d => d.Confidence).ToList(),
            ExistingReports = assessment.AssessmentReports.OrderByDescending(r => r.GeneratedAt).ToList(),
            ReviewAuditTrail = auditTrail,
            ScoringConfig = settings,
            ManualReview = new ManualReviewViewModel
            {
                AssessmentId = assessment.Id,
                ConditionScore = assessment.ConditionScore,
                ConditionCategory = assessment.ConditionCategory,
                OverallSeverity = assessment.OverallSeverity,
                ReviewNotes = assessment.ReviewNotes ?? string.Empty,
                Recommendations = assessment.Recommendations
            }
        };
    }

    public async Task<AssessmentListViewModel> GetAssessmentsAsync(
        ConditionCategory? condition,
        DamageSeverity? severity,
        string? search,
        bool approvedRoadsOnly = false,
        int page = 1,
        int pageSize = PaginationViewModel.DefaultPageSize)
    {
        var query = _db.PavementAssessments
            .Include(a => a.Road)
            .Include(a => a.Inspection)
            .Include(a => a.RoadImage)
            .Include(a => a.Inspector)
            .AsNoTracking()
            .AsQueryable();

        if (approvedRoadsOnly)
        {
            query = query.Where(a => a.Road != null && a.Road.IsApproved);
        }

        if (condition.HasValue)
        {
            query = query.Where(a => a.ConditionCategory == condition.Value);
        }

        if (severity.HasValue)
        {
            query = query.Where(a => a.OverallSeverity == severity.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(a =>
                (a.Road != null && (a.Road.Name.ToLower().Contains(term) || a.Road.RoadCode.ToLower().Contains(term) || a.Road.City.ToLower().Contains(term))) ||
                (a.Inspection != null && a.Inspection.InspectionCode.ToLower().Contains(term)));
        }

        var totalItems = await query.CountAsync();
        (page, pageSize) = PaginationViewModel.NormalizePage(page, totalItems, pageSize);

        var list = await query
            .OrderByDescending(a => a.AssessedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        return new AssessmentListViewModel
        {
            ConditionFilter = condition,
            SeverityFilter = severity,
            Search = search,
            Assessments = list,
            Pagination = new PaginationViewModel
            {
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                Controller = "Assessments",
                Action = "Index",
                RouteValues = new Dictionary<string, string?>
                {
                    ["condition"] = condition.HasValue ? ((int)condition.Value).ToString() : null,
                    ["severity"] = severity.HasValue ? ((int)severity.Value).ToString() : null,
                    ["search"] = search
                }
            }
        };
    }

    public async Task<bool> ApplyManualReviewAsync(ManualReviewViewModel model, string reviewerUserId, string? ipAddress)
    {
        var assessment = await _db.PavementAssessments
            .Include(a => a.Inspection)
            .FirstOrDefaultAsync(a => a.Id == model.AssessmentId);

        if (assessment == null) return false;

        var oldState = JsonSerializer.Serialize(new
        {
            assessment.ConditionScore,
            assessment.ConditionCategory,
            assessment.OverallSeverity,
            assessment.Recommendations
        });

        if (!assessment.IsManuallyReviewed)
        {
            assessment.OriginalConditionScore = assessment.ConditionScore;
            assessment.OriginalConditionCategory = assessment.ConditionCategory;
        }

        assessment.ConditionScore = Math.Clamp(model.ConditionScore, 0m, 100m);
        assessment.ConditionCategory = model.ConditionCategory;
        assessment.OverallSeverity = model.OverallSeverity;
        assessment.ReviewNotes = model.ReviewNotes.Trim();
        if (!string.IsNullOrWhiteSpace(model.Recommendations))
        {
            assessment.Recommendations = model.Recommendations.Trim();
        }
        assessment.IsManuallyReviewed = true;
        assessment.ReviewedByUserId = reviewerUserId;
        assessment.ReviewedAt = DateTime.UtcNow;

        if (assessment.Inspection != null)
        {
            assessment.Inspection.Status = InspectionStatus.Reviewed;
        }

        await _db.SaveChangesAsync();

        var reviewer = await _db.Users.FindAsync(reviewerUserId);
        var newState = JsonSerializer.Serialize(new
        {
            assessment.ConditionScore,
            assessment.ConditionCategory,
            assessment.OverallSeverity,
            assessment.ReviewNotes
        });

        await _audit.LogAsync(reviewerUserId, reviewer?.Email, "ManualReviewOverride", "PavementAssessment", assessment.Id.ToString(),
            $"Engineer reviewed & updated assessment #{assessment.Id}. Notes: {assessment.ReviewNotes}",
            oldState, newState, ipAddress);

        return true;
    }

    public async Task<HistoryComparisonViewModel> GetHistoryComparisonAsync(
        int? roadId,
        DateTime? fromDate,
        DateTime? toDate,
        string? location,
        ConditionCategory? condition,
        int? compareFromId,
        int? compareToId,
        bool approvedRoadsOnly = false,
        int page = 1,
        int pageSize = PaginationViewModel.DefaultPageSize)
    {
        var baseQuery = _db.PavementAssessments
            .AsNoTracking()
            .AsQueryable();

        if (approvedRoadsOnly)
        {
            baseQuery = baseQuery.Where(a => a.Road != null && a.Road.IsApproved);
        }

        if (roadId.HasValue)
        {
            baseQuery = baseQuery.Where(a => a.RoadId == roadId.Value);
        }

        if (fromDate.HasValue)
        {
            baseQuery = baseQuery.Where(a => a.AssessedAt >= fromDate.Value.Date);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.Date.AddDays(1);
            baseQuery = baseQuery.Where(a => a.AssessedAt < end);
        }

        if (!string.IsNullOrWhiteSpace(location))
        {
            var loc = location.Trim().ToLower();
            baseQuery = baseQuery.Where(a => a.Road != null &&
                (a.Road.City.ToLower().Contains(loc) || a.Road.State.ToLower().Contains(loc) || a.Road.Location.ToLower().Contains(loc)));
        }

        if (condition.HasValue)
        {
            baseQuery = baseQuery.Where(a => a.ConditionCategory == condition.Value);
        }

        var totalItems = await baseQuery.CountAsync();
        (page, pageSize) = PaginationViewModel.NormalizePage(page, totalItems, pageSize);

        var assessments = await baseQuery
            .Include(a => a.Road)
            .Include(a => a.Inspection)
            .Include(a => a.RoadImage)
            .Include(a => a.Inspector)
            .OrderByDescending(a => a.AssessedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var roads = await _db.Roads
            .Where(r => !approvedRoadsOnly || r.IsApproved)
            .OrderBy(r => r.Name)
            .Select(r => new RoadSelectOption
            {
                Id = r.Id,
                DisplayText = $"{r.RoadCode} — {r.Name} ({r.City})",
                DefaultLocation = r.Location
            })
            .AsNoTracking()
            .ToListAsync();

        PavementAssessment? compareFrom = null;
        PavementAssessment? compareTo = null;
        if (compareFromId.HasValue && compareToId.HasValue)
        {
            compareFrom = assessments.FirstOrDefault(a => a.Id == compareFromId.Value)
                ?? await _db.PavementAssessments
                    .Include(a => a.Road).Include(a => a.RoadImage).Include(a => a.Inspection)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == compareFromId.Value && (!approvedRoadsOnly || (a.Road != null && a.Road.IsApproved)));
            compareTo = assessments.FirstOrDefault(a => a.Id == compareToId.Value)
                ?? await _db.PavementAssessments
                    .Include(a => a.Road).Include(a => a.RoadImage).Include(a => a.Inspection)
                    .AsNoTracking()
                    .FirstOrDefaultAsync(a => a.Id == compareToId.Value && (!approvedRoadsOnly || (a.Road != null && a.Road.IsApproved)));
        }
        else if (assessments.Count >= 2)
        {
            compareTo = assessments[0];
            compareFrom = assessments[1];
        }

        // Identify deteriorating roads (latest score < previous score) via lightweight projection
        var allRoadHistories = await _db.PavementAssessments
            .Where(a => !approvedRoadsOnly || (a.Road != null && a.Road.IsApproved))
            .OrderByDescending(a => a.AssessedAt)
            .Select(a => new
            {
                a.RoadId,
                RoadCode = a.Road != null ? a.Road.RoadCode : "",
                RoadName = a.Road != null ? a.Road.Name : "",
                a.ConditionScore,
                a.ConditionCategory
            })
            .AsNoTracking()
            .ToListAsync();

        var deteriorating = allRoadHistories
            .GroupBy(a => a.RoadId)
            .Select(g => g.Take(2).ToList())
            .Where(pair => pair.Count == 2 && pair[0].ConditionScore < pair[1].ConditionScore)
            .Select(pair => new DeterioratingRoadItem
            {
                RoadId = pair[0].RoadId,
                RoadCode = pair[0].RoadCode,
                RoadName = pair[0].RoadName,
                LatestScore = pair[0].ConditionScore,
                PreviousScore = pair[1].ConditionScore,
                ScoreDelta = Math.Round(pair[0].ConditionScore - pair[1].ConditionScore, 2),
                LatestCondition = pair[0].ConditionCategory
            })
            .OrderBy(d => d.ScoreDelta)
            .ToList();

        var trendRows = await baseQuery
            .OrderBy(a => a.AssessedAt)
            .Select(a => new
            {
                a.AssessedAt,
                RoadCode = a.Road != null ? a.Road.RoadCode : "",
                a.ConditionScore,
                a.TotalDamageCount
            })
            .ToListAsync();

        return new HistoryComparisonViewModel
        {
            RoadId = roadId,
            FromDate = fromDate,
            ToDate = toDate,
            Location = location,
            Condition = condition,
            CompareFromId = compareFrom?.Id,
            CompareToId = compareTo?.Id,
            Roads = roads,
            Assessments = assessments,
            CompareFromAssessment = compareFrom,
            CompareToAssessment = compareTo,
            DeterioratingRoads = deteriorating,
            TrendLabels = trendRows.Select(a => $"{a.AssessedAt:MMM dd} ({a.RoadCode})").ToList(),
            TrendScores = trendRows.Select(a => a.ConditionScore).ToList(),
            TrendDamageCounts = trendRows.Select(a => a.TotalDamageCount).ToList(),
            Pagination = new PaginationViewModel
            {
                CurrentPage = page,
                PageSize = pageSize,
                TotalItems = totalItems,
                Controller = "History",
                Action = "Index",
                RouteValues = new Dictionary<string, string?>
                {
                    ["roadId"] = roadId?.ToString(),
                    ["fromDate"] = fromDate?.ToString("yyyy-MM-dd"),
                    ["toDate"] = toDate?.ToString("yyyy-MM-dd"),
                    ["location"] = location,
                    ["condition"] = condition.HasValue ? ((int)condition.Value).ToString() : null,
                    ["compareFromId"] = compareFrom?.Id.ToString(),
                    ["compareToId"] = compareTo?.Id.ToString()
                }
            }
        };
    }

    private static DamageSeverity DetermineOverallSeverity(List<DetectedDefectDto> detections, ConditionCategory category)
    {
        if (category == ConditionCategory.Critical || detections.Any(d => d.Severity == DamageSeverity.Critical))
            return DamageSeverity.Critical;
        if (category == ConditionCategory.Poor || detections.Any(d => d.Severity == DamageSeverity.High))
            return DamageSeverity.High;
        if (category == ConditionCategory.Moderate || detections.Any(d => d.Severity == DamageSeverity.Medium))
            return DamageSeverity.Medium;
        return DamageSeverity.Low;
    }

    private static string BuildSummary(
        Road? road,
        AIAnalysisResultDto aiResult,
        decimal score,
        ConditionCategory category,
        int potholes,
        int cracks,
        int others)
    {
        string modeLabel = aiResult.AnalysisMode switch
        {
            AnalysisMode.YoloModel => $"Verified YOLO Model ({aiResult.ModelName})",
            AnalysisMode.OpenCvExperimental => $"Experimental OpenCV Analysis ({aiResult.ModelName} - unverified heuristic)",
            _ => "Demo Fallback Mode (ML Service offline - simulated)"
        };

        return $"Automated pavement analysis of {road?.Name ?? "selected road"} ({road?.RoadCode}) completed via {modeLabel}. " +
               $"Computed configurable condition score: {score:F1}/100 ({category}). " +
               $"Identified {potholes} pothole(s), {cracks} crack defect(s), and {others} surface/patch anomaly(s).";
    }

    private static string BuildRecommendations(ConditionCategory category, int potholes, int cracks, bool isVerifiedAi)
    {
        var recs = new List<string>();
        if (category == ConditionCategory.Critical)
            recs.Add("URGENT: Dispatch maintenance crew for immediate full-depth patching and temporary traffic safety signage.");
        else if (category == ConditionCategory.Poor)
            recs.Add("Schedule priority surface rehabilitation / mill-and-overlay within 30 days.");
        else if (category == ConditionCategory.Moderate)
            recs.Add("Plan preventive crack sealing and localized pothole repair within the current quarter.");
        else
            recs.Add("Road surface is in good condition. Continue routine periodic visual monitoring.");

        if (potholes > 0)
            recs.Add($"Repair {potholes} detected pothole region(s) using hot-mix asphalt compaction.");
        if (cracks > 0)
            recs.Add($"Apply bituminous crack sealant to {cracks} crack formation(s) to prevent water ingress.");
        if (!isVerifiedAi)
            recs.Add("Note: Findings were generated without a trained YOLO model (Experimental OpenCV / Demo mode); perform engineering review before issuing work orders.");

        return string.Join(" ", recs);
    }

    private async Task TriggerAlertsAsync(PavementAssessment assessment, Road? road)
    {
        string roadTitle = road != null ? $"{road.RoadCode} ({road.Name})" : $"Road #{assessment.RoadId}";

        if (assessment.ConditionCategory == ConditionCategory.Critical)
        {
            await _notifications.CreateNotificationAsync(
                NotificationType.CriticalRoad,
                AlertSeverity.Critical,
                $"CRITICAL Road Condition: {roadTitle}",
                $"Condition score dropped to {assessment.ConditionScore:F1}/100 with {assessment.TotalDamageCount} detected defect(s).",
                targetRole: null,
                relatedEntityType: "PavementAssessment",
                relatedEntityId: assessment.Id,
                actionUrl: $"/Assessments/Details/{assessment.Id}",
                roadId: assessment.RoadId,
                pavementAssessmentId: assessment.Id,
                roadImageId: assessment.RoadImageId);
        }
        else if (assessment.OverallSeverity == DamageSeverity.High)
        {
            await _notifications.CreateNotificationAsync(
                NotificationType.HighSeverityDamage,
                AlertSeverity.Warning,
                $"High Severity Pavement Damage: {roadTitle}",
                $"Assessment #{assessment.Id} flagged High overall severity ({assessment.ConditionScore:F1}/100).",
                targetRole: null,
                relatedEntityType: "PavementAssessment",
                relatedEntityId: assessment.Id,
                actionUrl: $"/Assessments/Details/{assessment.Id}",
                roadId: assessment.RoadId,
                pavementAssessmentId: assessment.Id,
                roadImageId: assessment.RoadImageId);
        }

        if (assessment.PotholeCount > 0)
        {
            await _notifications.CreateNotificationAsync(
                NotificationType.NewlyDetectedPotholes,
                assessment.PotholeCount >= 2 ? AlertSeverity.Critical : AlertSeverity.Warning,
                $"Pothole(s) Detected on {roadTitle}",
                $"{assessment.PotholeCount} pothole defect(s) detected during assessment #{assessment.Id}.",
                targetRole: null,
                relatedEntityType: "PavementAssessment",
                relatedEntityId: assessment.Id,
                actionUrl: $"/Assessments/Details/{assessment.Id}",
                roadId: assessment.RoadId,
                pavementAssessmentId: assessment.Id,
                roadImageId: assessment.RoadImageId);
        }

        if (!assessment.IsVerifiedAI)
        {
            await _notifications.CreateNotificationAsync(
                NotificationType.PendingReview,
                AlertSeverity.Info,
                $"Engineering Review Recommended: {roadTitle}",
                $"Assessment #{assessment.Id} ran in {assessment.AnalysisMode} mode and awaits engineer verification.",
                targetRole: AppRoles.Administrator,
                relatedEntityType: "PavementAssessment",
                relatedEntityId: assessment.Id,
                actionUrl: $"/Assessments/Details/{assessment.Id}",
                roadId: assessment.RoadId,
                pavementAssessmentId: assessment.Id,
                roadImageId: assessment.RoadImageId);
        }
    }
}
