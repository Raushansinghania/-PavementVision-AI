using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace PavementVisionAI.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var env = scope.ServiceProvider.GetRequiredService<IWebHostEnvironment>();

        await db.Database.MigrateAsync();

        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        var admin = await EnsureUserAsync(userManager,
            "admin@pavementvision.ai", "Admin@12345",
            "Dr. Elena Vance", "Infrastructure Analytics HQ", "Chief Pavement Administrator", AppRoles.Administrator);

        var inspector = await EnsureUserAsync(userManager,
            "inspector@pavementvision.ai", "Inspector@12345",
            "Marcus Thorne, PE", "Field Inspection Unit", "Senior Road Inspector", AppRoles.RoadInspector);

        var viewer = await EnsureUserAsync(userManager,
            "viewer@pavementvision.ai", "Viewer@12345",
            "Claire Bennett", "Municipal Planning Office", "Infrastructure Analyst", AppRoles.Viewer);

        if (!await db.AssessmentSettings.AnyAsync())
        {
            db.AssessmentSettings.Add(new AssessmentSetting
            {
                ProfileName = "Default Configurable Profile",
                GoodMinScore = 80,
                ModerateMinScore = 60,
                PoorMinScore = 40,
                PotholePenaltyWeight = 12.0m,
                AlligatorCrackPenaltyWeight = 10.0m,
                LongitudinalCrackPenaltyWeight = 5.5m,
                TransverseCrackPenaltyWeight = 5.5m,
                SurfaceDeteriorationPenaltyWeight = 7.5m,
                RoadPatchPenaltyWeight = 3.5m,
                AffectedAreaMultiplier = 0.85m,
                EnableDemoFallbackWhenMlOffline = true,
                IsActive = true
            });
            await db.SaveChangesAsync();
        }

        if (await db.Roads.AnyAsync())
        {
            return;
        }

        var now = DateTime.UtcNow;

        var roads = new List<Road>
        {
            new()
            {
                RoadCode = "HWY-101",
                Name = "Pacific Coastal Expressway — Sector A",
                Location = "Milepost 14.2 – 22.8, Northbound",
                City = "San Jose",
                State = "CA",
                RoadType = RoadType.Expressway,
                LengthKm = 13.80m,
                SurfaceMaterial = "Asphalt Concrete",
                Description = "High-volume commuter expressway carrying heavy freight traffic.",
                DateAdded = now.AddDays(-95),
                IsApproved = true,
                CreatedByUserId = admin.Id
            },
            new()
            {
                RoadCode = "ART-204",
                Name = "Oakridge Industrial Arterial",
                Location = "Junction 4th Ave to Freight Terminal",
                City = "Austin",
                State = "TX",
                RoadType = RoadType.IndustrialRoad,
                LengthKm = 6.45m,
                SurfaceMaterial = "Heavy-Duty Asphalt",
                Description = "Primary logistics corridor serving port and warehouse depots.",
                DateAdded = now.AddDays(-75),
                IsApproved = true,
                CreatedByUserId = admin.Id
            },
            new()
            {
                RoadCode = "COL-312",
                Name = "Riverfront Collector Boulevard",
                Location = "Bridge Approach East to Civic Plaza",
                City = "Portland",
                State = "OR",
                RoadType = RoadType.Collector,
                LengthKm = 4.20m,
                SurfaceMaterial = "Asphalt",
                Description = "Urban collector subject to seasonal freeze-thaw moisture cycles.",
                DateAdded = now.AddDays(-52),
                IsApproved = true,
                CreatedByUserId = inspector.Id
            },
            new()
            {
                RoadCode = "LOC-409",
                Name = "Maple Crest Neighborhood Avenue",
                Location = "Block 100 – 900 Residential Zone",
                City = "Denver",
                State = "CO",
                RoadType = RoadType.LocalStreet,
                LengthKm = 2.75m,
                SurfaceMaterial = "Chip Seal Asphalt",
                Description = "Recently resurfaced municipal neighborhood street.",
                DateAdded = now.AddDays(-30),
                IsApproved = true,
                CreatedByUserId = inspector.Id
            },
            new()
            {
                RoadCode = "RUR-518",
                Name = "Valley Ridge Rural Connector",
                Location = "KM 0.0 – KM 9.5 County Line",
                City = "Boise",
                State = "ID",
                RoadType = RoadType.RuralRoad,
                LengthKm = 9.50m,
                SurfaceMaterial = "Asphalt",
                Description = "Two-lane agricultural connector requiring seasonal drainage review.",
                DateAdded = now.AddDays(-18),
                IsApproved = false,
                CreatedByUserId = inspector.Id
            }
        };

        db.Roads.AddRange(roads);
        await db.SaveChangesAsync();

        // Generate real road sample images on disk so seeded assessments display real photos
        var originalsDir = Path.Combine(env.WebRootPath, "uploads", "originals");
        var annotatedDir = Path.Combine(env.WebRootPath, "uploads", "annotated");
        Directory.CreateDirectory(originalsDir);
        Directory.CreateDirectory(annotatedDir);

        var seedSpecs = new[]
        {
            new { Road = roads[0], DaysAgo = 62, Code = "INSP-2026-001", Loc = "Milepost 16.4 NB Lane 2", Score = 74.5m, Cat = ConditionCategory.Moderate, Sev = DamageSeverity.Medium, Potholes = 1, Cracks = 2, File = "seed_hwy101_prev.jpg" },
            new { Road = roads[0], DaysAgo = 6,  Code = "INSP-2026-004", Loc = "Milepost 16.4 NB Lane 2", Score = 56.0m, Cat = ConditionCategory.Poor,     Sev = DamageSeverity.High,   Potholes = 2, Cracks = 3, File = "seed_hwy101_curr.jpg" },
            new { Road = roads[1], DaysAgo = 24, Code = "INSP-2026-002", Loc = "Freight Gate B Approach", Score = 31.5m, Cat = ConditionCategory.Critical, Sev = DamageSeverity.Critical, Potholes = 3, Cracks = 4, File = "seed_art204_crit.jpg" },
            new { Road = roads[2], DaysAgo = 14, Code = "INSP-2026-003", Loc = "East Bridge Deck Joint",  Score = 64.0m, Cat = ConditionCategory.Moderate, Sev = DamageSeverity.Medium, Potholes = 1, Cracks = 2, File = "seed_col312_mod.jpg" },
            new { Road = roads[3], DaysAgo = 4,  Code = "INSP-2026-005", Loc = "Block 400 Mid-Span",     Score = 91.5m, Cat = ConditionCategory.Good,     Sev = DamageSeverity.Low,    Potholes = 0, Cracks = 1, File = "seed_loc409_good.jpg" }
        };

        foreach (var spec in seedSpecs)
        {
            var origPath = Path.Combine(originalsDir, spec.File);
            var annFile = Path.GetFileNameWithoutExtension(spec.File) + "_annotated.jpg";
            var annPath = Path.Combine(annotatedDir, annFile);

            await CreateSyntheticRoadSampleAsync(origPath, annPath, spec.Potholes, spec.Cracks);

            var inspDate = now.AddDays(-spec.DaysAgo);
            var inspection = new Inspection
            {
                InspectionCode = spec.Code,
                RoadId = spec.Road.Id,
                InspectorId = inspector.Id,
                InspectionDate = inspDate,
                InspectionLocation = spec.Loc,
                WeatherCondition = "Clear / Dry",
                Notes = "Baseline photographic survey imported during initial system setup.",
                Status = spec.Cat == ConditionCategory.Critical || spec.Cat == ConditionCategory.Poor
                    ? InspectionStatus.RequiresReview
                    : InspectionStatus.Reviewed
            };
            db.Inspections.Add(inspection);
            await db.SaveChangesAsync();

            var img = new RoadImage
            {
                RoadId = spec.Road.Id,
                InspectionId = inspection.Id,
                UploadedByUserId = inspector.Id,
                OriginalFileName = spec.File,
                StoredFileName = spec.File,
                RelativeFilePath = $"/uploads/originals/{spec.File}",
                AnnotatedFilePath = $"/uploads/annotated/{annFile}",
                ContentType = "image/jpeg",
                FileSizeBytes = new FileInfo(origPath).Length,
                WidthPx = 800,
                HeightPx = 500,
                CaptureLocation = spec.Loc,
                Notes = "Field camera capture (800x500)",
                ProcessingStatus = ImageProcessingStatus.Completed,
                UploadedAt = inspDate
            };
            db.RoadImages.Add(img);
            await db.SaveChangesAsync();

            var assessment = new PavementAssessment
            {
                RoadId = spec.Road.Id,
                InspectionId = inspection.Id,
                RoadImageId = img.Id,
                InspectorId = inspector.Id,
                ConditionScore = spec.Score,
                ConditionCategory = spec.Cat,
                OverallSeverity = spec.Sev,
                TotalDamageCount = spec.Potholes + spec.Cracks,
                PotholeCount = spec.Potholes,
                CrackCount = spec.Cracks,
                OtherDefectCount = 0,
                AffectedAreaPercentage = Math.Round((spec.Potholes * 2.4m) + (spec.Cracks * 1.1m), 2),
                AverageConfidence = 0.7420m,
                AnalysisMode = AnalysisMode.OpenCvExperimental,
                IsVerifiedAI = false,
                ModelName = "OpenCV-Experimental-Heuristic-v1",
                ProcessingTimeMs = 42.5,
                Summary = $"Baseline assessment for {spec.Road.Name} ({spec.Loc}). Score: {spec.Score:F1}/100 ({spec.Cat}).",
                Recommendations = spec.Cat == ConditionCategory.Critical
                    ? "URGENT: Immediate structural patching and safety signage required."
                    : spec.Cat == ConditionCategory.Poor
                        ? "Schedule priority rehabilitation within 30 days."
                        : spec.Cat == ConditionCategory.Moderate
                            ? "Schedule preventive crack sealing and localized repair."
                            : "Continue routine monitoring.",
                AssessedAt = inspDate,
                IsManuallyReviewed = spec.Cat is ConditionCategory.Good or ConditionCategory.Moderate,
                ReviewedByUserId = spec.Cat is ConditionCategory.Good or ConditionCategory.Moderate ? admin.Id : null,
                ReviewedAt = spec.Cat is ConditionCategory.Good or ConditionCategory.Moderate ? inspDate.AddHours(2) : null,
                ReviewNotes = spec.Cat is ConditionCategory.Good or ConditionCategory.Moderate ? "Verified during baseline onboarding." : null
            };

            for (int p = 0; p < spec.Potholes; p++)
            {
                assessment.DamageDetections.Add(new DamageDetection
                {
                    Category = DefectCategory.Pothole,
                    Confidence = 0.76m - (p * 0.04m),
                    Severity = spec.Cat == ConditionCategory.Critical ? DamageSeverity.Critical : DamageSeverity.High,
                    BBoxX = 140 + (p * 170),
                    BBoxY = 240 + (p * 30),
                    BBoxWidth = 110,
                    BBoxHeight = 85,
                    AffectedAreaPercentage = 2.34m,
                    Description = "Seeded sample dark depression pothole candidate."
                });
            }

            for (int c = 0; c < spec.Cracks; c++)
            {
                var crackCat = c % 2 == 0 ? DefectCategory.TransverseCrack : DefectCategory.LongitudinalCrack;
                assessment.DamageDetections.Add(new DamageDetection
                {
                    Category = crackCat,
                    Confidence = 0.71m - (c * 0.03m),
                    Severity = DamageSeverity.Medium,
                    BBoxX = 80 + (c * 130),
                    BBoxY = 140 + (c * 45),
                    BBoxWidth = crackCat == DefectCategory.TransverseCrack ? 190 : 36,
                    BBoxHeight = crackCat == DefectCategory.TransverseCrack ? 28 : 140,
                    AffectedAreaPercentage = 1.15m,
                    Description = $"Seeded sample {crackCat} candidate."
                });
            }

            db.PavementAssessments.Add(assessment);
            await db.SaveChangesAsync();

            if (spec.Cat == ConditionCategory.Critical)
            {
                db.Notifications.Add(new Notification
                {
                    Type = NotificationType.CriticalRoad,
                    Severity = AlertSeverity.Critical,
                    Title = $"CRITICAL Road Condition: {spec.Road.RoadCode}",
                    Message = $"{spec.Road.Name} scored {spec.Score:F1}/100 with {spec.Potholes} potholes and {spec.Cracks} cracks.",
                    RelatedEntityType = "PavementAssessment",
                    RelatedEntityId = assessment.Id,
                    RoadId = spec.Road.Id,
                    PavementAssessmentId = assessment.Id,
                    RoadImageId = img.Id,
                    ActionUrl = $"/Assessments/Details/{assessment.Id}"
                });
            }
        }

        db.AuditLogs.Add(new AuditLog
        {
            UserId = admin.Id,
            UserEmail = admin.Email,
            Action = "SystemSeed",
            EntityName = "Database",
            EntityId = "Initial",
            Details = "Initialized PavementVision AI database with roles, accounts, configurable scoring profile, and baseline road inspections."
        });

        await db.SaveChangesAsync();
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string password,
        string fullName,
        string department,
        string jobTitle,
        string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FullName = fullName,
                Department = department,
                JobTitle = jobTitle,
                IsActive = true
            };
            var res = await userManager.CreateAsync(user, password);
            if (!res.Succeeded)
            {
                throw new InvalidOperationException($"Failed creating seed user {email}: {string.Join(", ", res.Errors.Select(e => e.Description))}");
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            await userManager.AddToRoleAsync(user, role);
        }

        return user;
    }

    private static async Task CreateSyntheticRoadSampleAsync(string origPath, string annPath, int potholes, int cracks)
    {
        const int w = 800;
        const int h = 500;
        using var img = new Image<Rgba32>(w, h);
        var rng = new Random(potholes * 101 + cracks * 37);

        // Asphalt surface base with realistic aggregate grain
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte noise = (byte)rng.Next(-14, 15);
                int baseShade = 84 + noise + (y < 60 ? 18 : 0);
                byte val = (byte)Math.Clamp(baseShade, 35, 145);
                img[x, y] = new Rgba32(val, val, (byte)Math.Min(255, val + 3), 255);
            }
        }

        // Yellow dashed center lane marking
        for (int y = 80; y < h - 40; y += 90)
        {
            for (int dy = 0; dy < 48 && y + dy < h; dy++)
            {
                for (int x = 392; x < 408; x++)
                {
                    img[x, y + dy] = new Rgba32(225, 185, 45, 255);
                }
            }
        }

        // Draw synthetic cracks
        for (int c = 0; c < cracks; c++)
        {
            int sx = 90 + (c * 130);
            int sy = 150 + (c * 45);
            if (c % 2 == 0)
            {
                for (int dx = 0; dx < 180 && sx + dx < w; dx++)
                {
                    int cy = Math.Clamp(sy + (int)(Math.Sin(dx * 0.12) * 5), 0, h - 1);
                    for (int t = -1; t <= 1; t++)
                    {
                        int py = Math.Clamp(cy + t, 0, h - 1);
                        img[sx + dx, py] = new Rgba32(28, 28, 30, 255);
                    }
                }
            }
            else
            {
                for (int dy = 0; dy < 130 && sy + dy < h; dy++)
                {
                    int cx = Math.Clamp(sx + (int)(Math.Cos(dy * 0.14) * 5), 0, w - 1);
                    for (int t = -1; t <= 1; t++)
                    {
                        int px = Math.Clamp(cx + t, 0, w - 1);
                        img[px, sy + dy] = new Rgba32(28, 28, 30, 255);
                    }
                }
            }
        }

        // Draw synthetic dark potholes
        for (int p = 0; p < potholes; p++)
        {
            int cx = 195 + (p * 170);
            int cy = 282 + (p * 30);
            int rx = 50;
            int ry = 36;
            for (int y = Math.Max(0, cy - ry); y < Math.Min(h, cy + ry); y++)
            {
                for (int x = Math.Max(0, cx - rx); x < Math.Min(w, cx + rx); x++)
                {
                    double dist = Math.Pow((x - cx) / (double)rx, 2) + Math.Pow((y - cy) / (double)ry, 2);
                    if (dist <= 1.0)
                    {
                        byte shade = dist > 0.72 ? (byte)55 : (byte)(30 + rng.Next(0, 14));
                        img[x, y] = new Rgba32(shade, shade, shade, 255);
                    }
                }
            }
        }

        await img.SaveAsJpegAsync(origPath);

        // Save annotated copy with bounding boxes
        for (int p = 0; p < potholes; p++)
        {
            DrawBox(img, 140 + (p * 170), 240 + (p * 30), 110, 85, new Rgba32(220, 38, 38, 255));
        }
        for (int c = 0; c < cracks; c++)
        {
            bool horiz = c % 2 == 0;
            DrawBox(img, 80 + (c * 130), 140 + (c * 45), horiz ? 190 : 36, horiz ? 28 : 140, new Rgba32(245, 158, 11, 255));
        }

        await img.SaveAsJpegAsync(annPath);
    }

    private static void DrawBox(Image<Rgba32> img, int x, int y, int bw, int bh, Rgba32 color)
    {
        int x1 = Math.Clamp(x, 0, img.Width - 1);
        int y1 = Math.Clamp(y, 0, img.Height - 1);
        int x2 = Math.Clamp(x + bw, 0, img.Width - 1);
        int y2 = Math.Clamp(y + bh, 0, img.Height - 1);

        for (int t = 0; t < 3; t++)
        {
            for (int px = x1; px <= x2; px++)
            {
                img[px, Math.Clamp(y1 + t, 0, img.Height - 1)] = color;
                img[px, Math.Clamp(y2 - t, 0, img.Height - 1)] = color;
            }
            for (int py = y1; py <= y2; py++)
            {
                img[Math.Clamp(x1 + t, 0, img.Width - 1), py] = color;
                img[Math.Clamp(x2 - t, 0, img.Width - 1), py] = color;
            }
        }
    }
}
