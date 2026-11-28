using System.Net;
using System.Text;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using PavementVisionAI.Data;
using PavementVisionAI.Interfaces;
using PavementVisionAI.Models;
using PavementVisionAI.Services;
using PavementVisionAI.ViewModels;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace PavementVisionAI.Tests;

public class PavementVisionServiceTests
{
    private static ApplicationDbContext CreateInMemoryDb(string dbName)
    {
        var opts = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(dbName)
            .Options;
        return new ApplicationDbContext(opts);
    }

    private sealed class FakeEnv : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "PavementVisionAI";
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Testing";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; }

        public FakeEnv(string root)
        {
            ContentRootPath = root;
            WebRootPath = Path.Combine(root, "wwwroot");
            Directory.CreateDirectory(WebRootPath);
        }
    }

    private sealed class FakeAiService : IAIDetectionService
    {
        public Task<MLServiceHealthDto> CheckHealthAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new MLServiceHealthDto(true, "OPENCV_EXPERIMENTAL", false, "Test-OpenCV", "Online"));

        public Task<AIAnalysisResultDto> AnalyzeImageAsync(string imagePhysicalPath, bool allowDemoFallback, CancellationToken cancellationToken = default)
        {
            var detections = new List<DetectedDefectDto>
            {
                new(DefectCategory.Pothole, 0.85m, DamageSeverity.High, 50, 60, 80, 60, 4.5m, "Test pothole"),
                new(DefectCategory.LongitudinalCrack, 0.72m, DamageSeverity.Medium, 120, 40, 20, 150, 1.8m, "Test crack")
            };
            var dummyAnnotated = File.ReadAllBytes(imagePhysicalPath);
            return Task.FromResult(new AIAnalysisResultDto(
                true, null, AnalysisMode.OpenCvExperimental, false, "Test-OpenCV",
                "Experimental OpenCV test run.", 320, 240, 15.0, dummyAnnotated, detections));
        }
    }

    [Fact]
    public async Task RoadService_Crud_Search_Filter_And_SoftDelete_Works()
    {
        await using var db = CreateInMemoryDb(nameof(RoadService_Crud_Search_Filter_And_SoftDelete_Works));
        var user = new ApplicationUser { Id = "u1", UserName = "admin@test.ai", Email = "admin@test.ai", FullName = "Admin" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        var service = new RoadService(db, new AuditService(db));
        var created = await service.CreateRoadAsync(new RoadFormViewModel
        {
            RoadCode = "RD-900",
            Name = "Bayshore Test Corridor",
            Location = "MP 1 - 5",
            City = "Seattle",
            State = "WA",
            RoadType = RoadType.Arterial,
            LengthKm = 4.5m,
            IsApproved = true
        }, user.Id, "127.0.0.1");

        Assert.True(created.Id > 0);
        var list = await service.GetRoadsAsync("Bayshore", "Seattle, WA", RoadType.Arterial);
        Assert.Single(list.Roads);

        var updated = await service.UpdateRoadAsync(created.Id, new RoadFormViewModel
        {
            RoadCode = "RD-900",
            Name = "Bayshore Updated Corridor",
            Location = "MP 1 - 6",
            City = "Seattle",
            State = "WA",
            RoadType = RoadType.Highway,
            LengthKm = 5.2m,
            IsApproved = true
        }, user.Id, "127.0.0.1");
        Assert.True(updated);

        var details = await service.GetRoadDetailsAsync(created.Id);
        Assert.Equal("Bayshore Updated Corridor", details!.Road.Name);

        var insp = new Inspection
        {
            InspectionCode = "INSP-CASCADE-01",
            RoadId = created.Id,
            InspectorId = user.Id,
            InspectionLocation = "MP 1"
        };
        db.Inspections.Add(insp);
        await db.SaveChangesAsync();

        var img = new RoadImage
        {
            RoadId = created.Id,
            InspectionId = insp.Id,
            UploadedByUserId = user.Id,
            OriginalFileName = "c.jpg",
            StoredFileName = "c.jpg",
            RelativeFilePath = "/uploads/originals/c.jpg",
            ContentType = "image/jpeg"
        };
        db.RoadImages.Add(img);
        await db.SaveChangesAsync();

        db.PavementAssessments.Add(new PavementAssessment
        {
            RoadId = created.Id,
            InspectionId = insp.Id,
            RoadImageId = img.Id,
            InspectorId = user.Id,
            ConditionScore = 70m,
            ConditionCategory = ConditionCategory.Moderate,
            OverallSeverity = DamageSeverity.Medium
        });
        await db.SaveChangesAsync();

        Assert.True(await service.SoftDeleteRoadAsync(created.Id, user.Id, "127.0.0.1"));
        var afterDelete = await service.GetRoadsAsync(null, null, null);
        Assert.Empty(afterDelete.Roads);
        Assert.Empty(await db.Inspections.Where(i => i.RoadId == created.Id).ToListAsync());
        Assert.Empty(await db.RoadImages.Where(i => i.RoadId == created.Id).ToListAsync());
        Assert.Empty(await db.PavementAssessments.Where(a => a.RoadId == created.Id).ToListAsync());
    }

    [Fact]
    public async Task ImageStorageService_Rejects_Disguised_NonImage_And_Accepts_Real_Png()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "pv_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            var env = new FakeEnv(tempDir);
            var storage = new ImageStorageService(env, NullLogger<ImageStorageService>.Instance);

            // Disguised text file with .jpg extension
            var fakeBytes = Encoding.UTF8.GetBytes("Not a real JPEG file payload");
            await using var fakeStream = new MemoryStream(fakeBytes);
            var fakeFormFile = new FormFile(fakeStream, 0, fakeBytes.Length, "Photos", "malicious.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            };
            var failRes = await storage.SaveRoadImageAsync(fakeFormFile);
            Assert.False(failRes.Success);

            // Real PNG image
            await using var pngStream = new MemoryStream();
            using (var img = new Image<Rgba32>(120, 80))
            {
                await img.SaveAsPngAsync(pngStream);
            }
            pngStream.Position = 0;
            var realFormFile = new FormFile(pngStream, 0, pngStream.Length, "Photos", "road.png")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/png"
            };
            var okRes = await storage.SaveRoadImageAsync(realFormFile);
            Assert.True(okRes.Success);
            Assert.Equal(120, okRes.WidthPx);
            Assert.Equal(80, okRes.HeightPx);
            Assert.True(File.Exists(okRes.PhysicalFilePath));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task Assessment_Scoring_ManualReview_And_PdfReport_Generation_Work()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "pv_assess_" + Guid.NewGuid().ToString("N"));
        try
        {
            var env = new FakeEnv(tempDir);
            await using var db = CreateInMemoryDb(nameof(Assessment_Scoring_ManualReview_And_PdfReport_Generation_Work));
            var user = new ApplicationUser { Id = "insp1", UserName = "insp@test.ai", Email = "insp@test.ai", FullName = "Inspector One" };
            db.Users.Add(user);

            var road = new Road
            {
                RoadCode = "HWY-77",
                Name = "Test Interstate",
                Location = "KM 10",
                City = "Austin",
                State = "TX",
                RoadType = RoadType.Highway,
                LengthKm = 3.0m,
                CreatedByUserId = user.Id
            };
            db.Roads.Add(road);
            await db.SaveChangesAsync();

            var inspection = new Inspection
            {
                InspectionCode = "INSP-TEST-01",
                RoadId = road.Id,
                InspectorId = user.Id,
                InspectionLocation = "KM 10.2"
            };
            db.Inspections.Add(inspection);
            await db.SaveChangesAsync();

            var storage = new ImageStorageService(env, NullLogger<ImageStorageService>.Instance);
            await using var jpgStream = new MemoryStream();
            using (var img = new Image<Rgba32>(320, 240))
            {
                await img.SaveAsJpegAsync(jpgStream);
            }
            jpgStream.Position = 0;
            var stored = await storage.SaveRoadImageAsync(new FormFile(jpgStream, 0, jpgStream.Length, "Photos", "sample.jpg")
            {
                Headers = new HeaderDictionary(),
                ContentType = "image/jpeg"
            });

            var roadImage = new RoadImage
            {
                RoadId = road.Id,
                InspectionId = inspection.Id,
                UploadedByUserId = user.Id,
                OriginalFileName = "sample.jpg",
                StoredFileName = stored.StoredFileName,
                RelativeFilePath = stored.RelativeFilePath,
                ContentType = stored.ContentType,
                FileSizeBytes = stored.FileSizeBytes,
                WidthPx = stored.WidthPx,
                HeightPx = stored.HeightPx
            };
            db.RoadImages.Add(roadImage);
            await db.SaveChangesAsync();

            var audit = new AuditService(db);
            var notifications = new NotificationService(db);
            var assessmentService = new PavementAssessmentService(db, new FakeAiService(), storage, notifications, audit);

            var assessment = await assessmentService.RunAssessmentForImageAsync(roadImage.Id, user.Id, "127.0.0.1");
            Assert.Equal(2, assessment.TotalDamageCount);
            Assert.Equal(1, assessment.PotholeCount);
            Assert.Equal(1, assessment.CrackCount);
            Assert.InRange(assessment.ConditionScore, 0m, 100m);
            Assert.False(assessment.IsVerifiedAI);

            // Manual review override
            var reviewed = await assessmentService.ApplyManualReviewAsync(new ManualReviewViewModel
            {
                AssessmentId = assessment.Id,
                ConditionScore = 45.0m,
                ConditionCategory = ConditionCategory.Poor,
                OverallSeverity = DamageSeverity.High,
                ReviewNotes = "Confirmed severe edge spalling on site."
            }, user.Id, "127.0.0.1");
            Assert.True(reviewed);

            var updatedDetails = await assessmentService.GetAssessmentDetailsAsync(assessment.Id);
            Assert.True(updatedDetails!.Assessment.IsManuallyReviewed);
            Assert.Equal(45.0m, updatedDetails.Assessment.ConditionScore);
            Assert.NotEmpty(updatedDetails.ReviewAuditTrail);

            // PDF Generation
            var reportService = new ReportService(db, env, storage, audit);
            var report = await reportService.GeneratePdfReportAsync(assessment.Id, user.Id, "127.0.0.1");
            var pdfPath = reportService.ResolveReportPhysicalPath(report.FilePath);
            Assert.True(File.Exists(pdfPath));
            var pdfHeader = Encoding.ASCII.GetString(File.ReadAllBytes(pdfPath).Take(5).ToArray());
            Assert.Equal("%PDF-", pdfHeader);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task Dashboard_History_And_Notifications_Work_EndToEnd()
    {
        await using var db = CreateInMemoryDb(nameof(Dashboard_History_And_Notifications_Work_EndToEnd));
        var admin = new ApplicationUser { Id = "u-admin", UserName = "admin@t.ai", Email = "admin@t.ai", FullName = "Admin" };
        db.Users.Add(admin);

        var approvedRoad = new Road
        {
            RoadCode = "RD-APP",
            Name = "Approved Corridor",
            Location = "KM 1",
            City = "Boston",
            State = "MA",
            RoadType = RoadType.Arterial,
            LengthKm = 2.5m,
            IsApproved = true,
            CreatedByUserId = admin.Id
        };
        var unapprovedRoad = new Road
        {
            RoadCode = "RD-UNAPP",
            Name = "Unapproved Corridor",
            Location = "KM 2",
            City = "Boston",
            State = "MA",
            RoadType = RoadType.RuralRoad,
            LengthKm = 3.0m,
            IsApproved = false,
            CreatedByUserId = admin.Id
        };
        db.Roads.AddRange(approvedRoad, unapprovedRoad);
        await db.SaveChangesAsync();

        var insp1 = new Inspection { InspectionCode = "I-1", RoadId = approvedRoad.Id, InspectorId = admin.Id, InspectionLocation = "KM 1", InspectionDate = DateTime.UtcNow.AddDays(-20) };
        var insp2 = new Inspection { InspectionCode = "I-2", RoadId = approvedRoad.Id, InspectorId = admin.Id, InspectionLocation = "KM 1", InspectionDate = DateTime.UtcNow.AddDays(-1) };
        db.Inspections.AddRange(insp1, insp2);
        await db.SaveChangesAsync();

        var img1 = new RoadImage { RoadId = approvedRoad.Id, InspectionId = insp1.Id, UploadedByUserId = admin.Id, OriginalFileName = "a.jpg", StoredFileName = "a.jpg", RelativeFilePath = "/uploads/originals/a.jpg", ContentType = "image/jpeg", ProcessingStatus = ImageProcessingStatus.Completed };
        var img2 = new RoadImage { RoadId = approvedRoad.Id, InspectionId = insp2.Id, UploadedByUserId = admin.Id, OriginalFileName = "b.jpg", StoredFileName = "b.jpg", RelativeFilePath = "/uploads/originals/b.jpg", ContentType = "image/jpeg", ProcessingStatus = ImageProcessingStatus.Completed };
        db.RoadImages.AddRange(img1, img2);
        await db.SaveChangesAsync();

        var assessPrev = new PavementAssessment
        {
            RoadId = approvedRoad.Id,
            InspectionId = insp1.Id,
            RoadImageId = img1.Id,
            InspectorId = admin.Id,
            ConditionScore = 82.0m,
            ConditionCategory = ConditionCategory.Good,
            OverallSeverity = DamageSeverity.Low,
            TotalDamageCount = 1,
            CrackCount = 1,
            AssessedAt = DateTime.UtcNow.AddDays(-20),
            DamageDetections = new List<DamageDetection> { new() { Category = DefectCategory.LongitudinalCrack, Confidence = 0.7m, Severity = DamageSeverity.Low } }
        };
        var assessCurr = new PavementAssessment
        {
            RoadId = approvedRoad.Id,
            InspectionId = insp2.Id,
            RoadImageId = img2.Id,
            InspectorId = admin.Id,
            ConditionScore = 35.0m,
            ConditionCategory = ConditionCategory.Critical,
            OverallSeverity = DamageSeverity.Critical,
            TotalDamageCount = 2,
            PotholeCount = 1,
            CrackCount = 1,
            AssessedAt = DateTime.UtcNow.AddDays(-1),
            DamageDetections = new List<DamageDetection>
            {
                new() { Category = DefectCategory.Pothole, Confidence = 0.9m, Severity = DamageSeverity.Critical },
                new() { Category = DefectCategory.LongitudinalCrack, Confidence = 0.8m, Severity = DamageSeverity.High }
            }
        };
        db.PavementAssessments.AddRange(assessPrev, assessCurr);
        await db.SaveChangesAsync();

        // Dashboard aggregation & Viewer approvedOnly filter
        var dashboard = new DashboardService(db);
        var adminDash = await dashboard.GetDashboardDataAsync(approvedRoadsOnly: false);
        Assert.Equal(2, adminDash.TotalRoads);
        Assert.Equal(1, adminDash.CriticalRoads);
        Assert.Equal(1, adminDash.TotalPotholesDetected);
        Assert.Equal(2, adminDash.TotalCracksDetected);

        var viewerDash = await dashboard.GetDashboardDataAsync(approvedRoadsOnly: true);
        Assert.Equal(1, viewerDash.TotalRoads);

        // History comparison & deteriorating road detection
        var assessmentService = new PavementAssessmentService(db, new FakeAiService(), new ImageStorageService(new FakeEnv(Path.GetTempPath()), NullLogger<ImageStorageService>.Instance), new NotificationService(db), new AuditService(db));
        var history = await assessmentService.GetHistoryComparisonAsync(approvedRoad.Id, null, null, null, null, null, null, approvedRoadsOnly: true);
        Assert.Equal(2, history.Assessments.Count);
        Assert.Single(history.DeterioratingRoads);
        Assert.Equal(-47.0m, history.DeterioratingRoads[0].ScoreDelta);
        Assert.Equal(assessPrev.Id, history.CompareFromId);
        Assert.Equal(assessCurr.Id, history.CompareToId);

        // Viewer cannot bypass approvedRoadsOnly via explicit compareFromId/compareToId
        var unapprovedInsp = new Inspection { InspectionCode = "I-UNAPP", RoadId = unapprovedRoad.Id, InspectorId = admin.Id, InspectionLocation = "KM 2" };
        db.Inspections.Add(unapprovedInsp);
        await db.SaveChangesAsync();
        var unapprovedImg = new RoadImage { RoadId = unapprovedRoad.Id, InspectionId = unapprovedInsp.Id, UploadedByUserId = admin.Id, OriginalFileName = "u.jpg", StoredFileName = "u.jpg", RelativeFilePath = "/uploads/originals/u.jpg", ContentType = "image/jpeg", ProcessingStatus = ImageProcessingStatus.Completed };
        db.RoadImages.Add(unapprovedImg);
        await db.SaveChangesAsync();
        var unapprovedAssess = new PavementAssessment { RoadId = unapprovedRoad.Id, InspectionId = unapprovedInsp.Id, RoadImageId = unapprovedImg.Id, InspectorId = admin.Id, ConditionScore = 40m, ConditionCategory = ConditionCategory.Poor, OverallSeverity = DamageSeverity.High };
        db.PavementAssessments.Add(unapprovedAssess);
        await db.SaveChangesAsync();

        var viewerBypassAttempt = await assessmentService.GetHistoryComparisonAsync(null, null, null, null, null, unapprovedAssess.Id, assessCurr.Id, approvedRoadsOnly: true);
        Assert.Null(viewerBypassAttempt.CompareFromAssessment);
        Assert.NotNull(viewerBypassAttempt.CompareToAssessment);

        // Notifications unread count, Viewer unapproved-road isolation & mark read
        var notifService = new NotificationService(db);
        await notifService.CreateNotificationAsync(NotificationType.CriticalRoad, AlertSeverity.Critical, "Critical Road", "Test alert", targetRole: null);
        await notifService.CreateNotificationAsync(NotificationType.PendingReview, AlertSeverity.Info, "Admin Review", "Admin only", targetRole: AppRoles.Administrator);
        await notifService.CreateNotificationAsync(NotificationType.CriticalRoad, AlertSeverity.Critical, "Unapproved Road Alert", "Should stay hidden from Viewer", targetRole: null, relatedEntityType: "PavementAssessment", relatedEntityId: unapprovedAssess.Id);

        Assert.Equal(1, await notifService.GetUnreadCountAsync(admin.Id, new[] { AppRoles.Viewer }));
        Assert.Equal(3, await notifService.GetUnreadCountAsync(admin.Id, new[] { AppRoles.Administrator }));

        var adminOnlyNotif = await db.Notifications.FirstAsync(n => n.TargetRole == AppRoles.Administrator);
        Assert.False(await notifService.MarkAsReadForUserAsync(adminOnlyNotif.Id, admin.Id, new[] { AppRoles.Viewer }));

        await notifService.MarkAllAsReadAsync(admin.Id, new[] { AppRoles.Administrator });
        Assert.Equal(0, await notifService.GetUnreadCountAsync(admin.Id, new[] { AppRoles.Administrator }));

        // Notifications referencing soft-deleted assessments are filtered out
        await notifService.CreateNotificationAsync(
            NotificationType.NewlyDetectedPotholes,
            AlertSeverity.Warning,
            "Pothole on Soft-Deleted Assessment",
            "Should disappear when assessment is soft-deleted",
            targetRole: null,
            relatedEntityType: "PavementAssessment",
            relatedEntityId: assessCurr.Id,
            actionUrl: $"/Assessments/Details/{assessCurr.Id}");
        Assert.Equal(1, await notifService.GetUnreadCountAsync(admin.Id, new[] { AppRoles.Administrator }));

        assessCurr.IsDeleted = true;
        await db.SaveChangesAsync();
        Assert.Equal(0, await notifService.GetUnreadCountAsync(admin.Id, new[] { AppRoles.Administrator }));
        Assert.DoesNotContain(
            await notifService.GetNotificationsForUserAsync(admin.Id, new[] { AppRoles.Administrator }),
            n => n.RelatedEntityId == assessCurr.Id);

        // Referential integrity: invalid assessment/road IDs are rejected
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            notifService.CreateNotificationAsync(
                NotificationType.CriticalRoad,
                AlertSeverity.Critical,
                "Invalid Assessment Ref",
                "Should fail",
                pavementAssessmentId: 999999));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            notifService.CreateNotificationAsync(
                NotificationType.CriticalRoad,
                AlertSeverity.Critical,
                "Invalid Road Ref",
                "Should fail",
                roadId: 999999));

        // Pagination check for Roads, Assessments, and History (pageSize = 1)
        var roadService = new RoadService(db, new AuditService(db));
        var pagedRoads = await roadService.GetRoadsAsync(null, null, null, approvedOnly: false, page: 1, pageSize: 1);
        Assert.Single(pagedRoads.Roads);
        Assert.Equal(2, pagedRoads.Pagination.TotalItems);
        Assert.Equal(2, pagedRoads.Pagination.TotalPages);
        Assert.True(pagedRoads.Pagination.HasNextPage);

        var pagedAssess = await assessmentService.GetAssessmentsAsync(null, null, null, approvedRoadsOnly: false, page: 2, pageSize: 1);
        Assert.Single(pagedAssess.Assessments);
        Assert.Equal(2, pagedAssess.Pagination.TotalItems);
        Assert.Equal(2, pagedAssess.Pagination.CurrentPage);

        var pagedHistory = await assessmentService.GetHistoryComparisonAsync(null, null, null, null, null, null, null, approvedRoadsOnly: false, page: 1, pageSize: 1);
        Assert.Single(pagedHistory.Assessments);
        Assert.Equal(2, pagedHistory.Pagination.TotalItems);
    }
}

public class WebIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public WebIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task LandingPage_Loads_And_ProtectedEndpoints_Enforce_Authentication()
    {
        var client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var homeResp = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, homeResp.StatusCode);

        var privacyResp = await client.GetAsync("/Home/Privacy");
        Assert.Equal(HttpStatusCode.OK, privacyResp.StatusCode);
        var privacyHtml = await privacyResp.Content.ReadAsStringAsync();
        Assert.Contains("Privacy &amp; Road Inspection Data Policy", privacyHtml);

        var dashResp = await client.GetAsync("/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, dashResp.StatusCode);
        Assert.Contains("/Account/Login", dashResp.Headers.Location?.ToString());

        var uploadStaticResp = await client.GetAsync("/uploads/originals/seed_hwy101_prev.jpg");
        Assert.Equal(HttpStatusCode.Unauthorized, uploadStaticResp.StatusCode);
    }

    [Fact]
    public async Task RoleBasedAccess_Enforces_Admin_Inspector_And_Viewer_Permissions()
    {
        var viewerClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });

        await SignInAsync(viewerClient, "viewer@pavementvision.ai", "Viewer@12345");

        // Viewer can access Dashboard, Roads, Assessments, History, Reports, Notifications
        var viewerHomeHtml = await (await viewerClient.GetAsync("/")).Content.ReadAsStringAsync();
        Assert.Contains("View Assessments", viewerHomeHtml);
        Assert.DoesNotContain("Upload Road Photos", viewerHomeHtml);

        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/Dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/api/dashboard/stats")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/Roads")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/Assessments")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/History")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/Reports")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/Notifications")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await viewerClient.GetAsync("/Notifications/UnreadCount")).StatusCode);

        // Viewer is forbidden from Upload, Detection, Road Create, Users, Settings
        var uploadResp = await viewerClient.GetAsync("/Upload");
        Assert.Equal(HttpStatusCode.Redirect, uploadResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", uploadResp.Headers.Location?.ToString());

        var detectionResp = await viewerClient.GetAsync("/Detection");
        Assert.Equal(HttpStatusCode.Redirect, detectionResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", detectionResp.Headers.Location?.ToString());

        var usersResp = await viewerClient.GetAsync("/Users");
        Assert.Equal(HttpStatusCode.Redirect, usersResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", usersResp.Headers.Location?.ToString());

        var settingsResp = await viewerClient.GetAsync("/Settings");
        Assert.Equal(HttpStatusCode.Redirect, settingsResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", settingsResp.Headers.Location?.ToString());

        // RoadInspector can access Upload and Detection, but NOT Users or Settings
        var inspClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        await SignInAsync(inspClient, "inspector@pavementvision.ai", "Inspector@12345");
        Assert.Equal(HttpStatusCode.OK, (await inspClient.GetAsync("/Upload")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await inspClient.GetAsync("/Detection")).StatusCode);

        var inspUsersResp = await inspClient.GetAsync("/Users");
        Assert.Equal(HttpStatusCode.Redirect, inspUsersResp.StatusCode);
        Assert.Contains("/Account/AccessDenied", inspUsersResp.Headers.Location?.ToString());

        // Administrator can access Users and Settings
        var adminClient = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            HandleCookies = true
        });
        await SignInAsync(adminClient, "admin@pavementvision.ai", "Admin@12345");
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/Users")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await adminClient.GetAsync("/Settings")).StatusCode);
    }

    private static async Task SignInAsync(HttpClient client, string email, string password)
    {
        var loginGet = await client.GetAsync("/Account/Login");
        loginGet.EnsureSuccessStatusCode();
        var html = await loginGet.Content.ReadAsStringAsync();

        var tokenMatch = System.Text.RegularExpressions.Regex.Match(
            html,
            @"<input name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""");
        Assert.True(tokenMatch.Success, "Anti-forgery token not found on login page.");

        var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = tokenMatch.Groups[1].Value,
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false"
        });

        var postResp = await client.PostAsync("/Account/Login", form);
        Assert.Equal(HttpStatusCode.Redirect, postResp.StatusCode);
    }
}

public class EndToEndModuleTests : IAsyncLifetime
{
    private readonly string _testDbName = $"PavementVisionAITest_{Guid.NewGuid():N}";
    private WebApplicationFactory<Program> _factory = null!;
    private HashSet<string> _preExistingFiles = new(StringComparer.OrdinalIgnoreCase);

    public async Task InitializeAsync()
    {
        var connStr = $"Server=(localdb)\\MSSQLLocalDB;Database={_testDbName};Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.UseSetting("ConnectionStrings:DefaultConnection", connStr);
            });

        _preExistingFiles = SnapshotOutputFiles();
        using var _ = _factory.CreateClient();
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.EnsureDeletedAsync();
        }
        await _factory.DisposeAsync();

        foreach (var file in SnapshotOutputFiles().Except(_preExistingFiles, StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(file))
            {
                File.Delete(file);
            }
        }
    }

    private HashSet<string> SnapshotOutputFiles()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var contentRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "PavementVisionAI"));
        foreach (var dir in new[]
        {
            Path.Combine(contentRoot, "wwwroot", "uploads", "originals"),
            Path.Combine(contentRoot, "wwwroot", "uploads", "annotated"),
            Path.Combine(contentRoot, "App_Data", "Reports")
        })
        {
            if (Directory.Exists(dir))
            {
                foreach (var f in Directory.GetFiles(dir))
                {
                    set.Add(f);
                }
            }
        }
        return set;
    }

    [Fact]
    public async Task EndToEnd_AllModules_HttpWorkflows_Work()
    {
        var adminClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var inspClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        await SignInAsync(adminClient, "admin@pavementvision.ai", "Admin@12345");
        await SignInAsync(inspClient, "inspector@pavementvision.ai", "Inspector@12345");

        // 1. Roads: Create & Edit
        var createRoadToken = await ExtractAntiforgeryTokenAsync(adminClient, "/Roads/Create");
        var createRoadResp = await adminClient.PostAsync("/Roads/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = createRoadToken,
            ["RoadCode"] = "TST-999",
            ["Name"] = "Integration Test Corridor",
            ["Location"] = "KM 5.0 - 8.0",
            ["City"] = "Tacoma",
            ["State"] = "WA",
            ["RoadType"] = ((int)RoadType.Arterial).ToString(),
            ["LengthKm"] = "3.25",
            ["SurfaceMaterial"] = "Asphalt",
            ["IsApproved"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, createRoadResp.StatusCode);
        var roadDetailsUrl = createRoadResp.Headers.Location!.ToString();
        var roadId = int.Parse(roadDetailsUrl.Split('/').Last());

        var editRoadToken = await ExtractAntiforgeryTokenAsync(adminClient, $"/Roads/Edit/{roadId}");
        var editRoadResp = await adminClient.PostAsync($"/Roads/Edit/{roadId}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = editRoadToken,
            ["Id"] = roadId.ToString(),
            ["RoadCode"] = "TST-999",
            ["Name"] = "Integration Test Corridor Updated",
            ["Location"] = "KM 5.0 - 9.0",
            ["City"] = "Tacoma",
            ["State"] = "WA",
            ["RoadType"] = ((int)RoadType.Highway).ToString(),
            ["LengthKm"] = "4.00",
            ["SurfaceMaterial"] = "Asphalt",
            ["IsApproved"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, editRoadResp.StatusCode);

        // 2. Upload (queued) -> Road Details shows Inspection Surveys & Process Queue -> Detection AnalyzeImage
        var uploadToken = await ExtractAntiforgeryTokenAsync(inspClient, $"/Upload?roadId={roadId}");
        await using var pngStream = new MemoryStream();
        using (var img = new Image<Rgba32>(320, 240))
        {
            for (int y = 0; y < 240; y++)
                for (int x = 0; x < 320; x++)
                    img[x, y] = (x + y) % 2 == 0 ? new Rgba32(40, 40, 40, 255) : new Rgba32(150, 150, 150, 255);
            await img.SaveAsPngAsync(pngStream);
        }
        var pngBytes = pngStream.ToArray();

        using var multipart = new MultipartFormDataContent();
        multipart.Add(new StringContent(uploadToken), "__RequestVerificationToken");
        multipart.Add(new StringContent(roadId.ToString()), "RoadId");
        multipart.Add(new StringContent("KM 6.5 Lane 1"), "InspectionLocation");
        multipart.Add(new StringContent("Clear / Dry"), "WeatherCondition");
        multipart.Add(new StringContent("false"), "RunAnalysisImmediately");
        var fileContent = new ByteArrayContent(pngBytes);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        multipart.Add(fileContent, "Photos", "field_sample.png");

        var uploadPostResp = await inspClient.PostAsync("/Upload", multipart);
        Assert.Equal(HttpStatusCode.Redirect, uploadPostResp.StatusCode);
        Assert.Contains("/Detection", uploadPostResp.Headers.Location!.ToString());

        var roadDetailsHtml = await (await inspClient.GetAsync($"/Roads/Details/{roadId}")).Content.ReadAsStringAsync();
        Assert.Contains("Inspection Surveys (1)", roadDetailsHtml);
        Assert.Contains("Process Queue", roadDetailsHtml);

        var detectionHtml = await (await inspClient.GetAsync("/Detection")).Content.ReadAsStringAsync();
        var formMatch = System.Text.RegularExpressions.Regex.Match(detectionHtml, @"<form[^>]*action=""[^""]*AnalyzeImage""[^>]*>(.*?)</form>", System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(formMatch.Success, $"AnalyzeImage form not found on /Detection. Snippet: {detectionHtml[..Math.Min(1200, detectionHtml.Length)]}");
        var formBody = formMatch.Groups[1].Value;
        var detTokenMatch = System.Text.RegularExpressions.Regex.Match(formBody, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        var imgIdMatch = System.Text.RegularExpressions.Regex.Match(formBody, @"name=""roadImageId""[^>]*value=""(\d+)""");
        Assert.True(detTokenMatch.Success && imgIdMatch.Success, $"Inputs not found in AnalyzeImage form: {formBody}");

        var analyzeResp = await inspClient.PostAsync("/Detection/AnalyzeImage", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = detTokenMatch.Groups[1].Value,
            ["roadImageId"] = imgIdMatch.Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, analyzeResp.StatusCode);
        var assessmentUrl = analyzeResp.Headers.Location!.ToString();
        var assessmentId = int.Parse(assessmentUrl.Split('/').Last());

        // 3. Manual Engineering Review POST
        var reviewToken = await ExtractAntiforgeryTokenAsync(inspClient, assessmentUrl, formActionContains: "SubmitReview");
        var reviewResp = await inspClient.PostAsync($"/Assessments/SubmitReview", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = reviewToken,
            ["AssessmentId"] = assessmentId.ToString(),
            ["ConditionScore"] = "48.5",
            ["ConditionCategory"] = ((int)ConditionCategory.Poor).ToString(),
            ["OverallSeverity"] = ((int)DamageSeverity.High).ToString(),
            ["ReviewNotes"] = "Verified field spalling during integration test.",
            ["Recommendations"] = "Schedule mill-and-overlay."
        }));
        Assert.Equal(HttpStatusCode.Redirect, reviewResp.StatusCode);

        var reviewedHtml = await (await inspClient.GetAsync(assessmentUrl)).Content.ReadAsStringAsync();
        Assert.Contains("48.5", reviewedHtml);
        Assert.Contains("Engineer Reviewed", reviewedHtml);

        // 4. PDF Report Generate & Download
        var reportToken = await ExtractAntiforgeryTokenAsync(inspClient, assessmentUrl, formActionContains: "/Reports/Generate");
        var reportResp = await inspClient.PostAsync("/Reports/Generate", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = reportToken,
            ["assessmentId"] = assessmentId.ToString(),
            ["downloadImmediately"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, reportResp.StatusCode);
        var downloadResp = await inspClient.GetAsync(reportResp.Headers.Location!.ToString());
        Assert.Equal(HttpStatusCode.OK, downloadResp.StatusCode);
        Assert.Equal("application/pdf", downloadResp.Content.Headers.ContentType?.MediaType);
        var pdfBytes = await downloadResp.Content.ReadAsByteArrayAsync();
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes.Take(5).ToArray()));

        // 5. History & Dashboard
        Assert.Equal(HttpStatusCode.OK, (await inspClient.GetAsync($"/History?roadId={roadId}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await inspClient.GetAsync("/api/dashboard/stats")).StatusCode);

        // 6. Notifications Inspect link + MarkAllRead
        var notifPageHtml = await (await adminClient.GetAsync("/Notifications")).Content.ReadAsStringAsync();
        Assert.Contains($"/Assessments/Details/{assessmentId}", notifPageHtml);
        var inspectedAssessmentHtml = await (await adminClient.GetAsync($"/Assessments/Details/{assessmentId}")).Content.ReadAsStringAsync();
        Assert.Contains("Back to Notifications", inspectedAssessmentHtml);

        var notifToken = await ExtractAntiforgeryTokenAsync(adminClient, "/Notifications", formActionContains: "MarkAllRead");
        var markAllResp = await adminClient.PostAsync("/Notifications/MarkAllRead", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = notifToken,
            ["unreadOnly"] = "false"
        }));
        Assert.Equal(HttpStatusCode.Redirect, markAllResp.StatusCode);
        var unreadJson = await (await adminClient.GetAsync("/Notifications/UnreadCount")).Content.ReadAsStringAsync();
        Assert.Contains("\"count\":0", unreadJson);

        // 7. Settings Update
        var settingsToken = await ExtractAntiforgeryTokenAsync(adminClient, "/Settings");
        var settingsResp = await adminClient.PostAsync("/Settings", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = settingsToken,
            ["ProfileName"] = "Updated Test Profile",
            ["GoodMinScore"] = "82",
            ["ModerateMinScore"] = "62",
            ["PoorMinScore"] = "42",
            ["PotholePenaltyWeight"] = "13",
            ["AlligatorCrackPenaltyWeight"] = "10",
            ["LongitudinalCrackPenaltyWeight"] = "5.5",
            ["TransverseCrackPenaltyWeight"] = "5.5",
            ["SurfaceDeteriorationPenaltyWeight"] = "7.5",
            ["RoadPatchPenaltyWeight"] = "3.5",
            ["AffectedAreaMultiplier"] = "0.85",
            ["EnableDemoFallbackWhenMlOffline"] = "true"
        }));
        Assert.Equal(HttpStatusCode.Redirect, settingsResp.StatusCode);
        var settingsHtml = await (await adminClient.GetAsync("/Settings")).Content.ReadAsStringAsync();
        Assert.Contains("Updated Test Profile", settingsHtml);

        // 8. User Management Create + ChangeRole + ToggleActive
        var usersToken = await ExtractAntiforgeryTokenAsync(adminClient, "/Users", formActionContains: "/Users/Create");
        var createUserResp = await adminClient.PostAsync("/Users/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = usersToken,
            ["FullName"] = "QA Engineer",
            ["Email"] = "qa@pavementvision.ai",
            ["Department"] = "QA",
            ["JobTitle"] = "Tester",
            ["Role"] = AppRoles.Viewer,
            ["Password"] = "QaTest@12345"
        }));
        Assert.Equal(HttpStatusCode.Redirect, createUserResp.StatusCode);
        var usersHtml = await (await adminClient.GetAsync("/Users")).Content.ReadAsStringAsync();
        Assert.Contains("qa@pavementvision.ai", usersHtml);

        // 9. Self-Registration & Password Reset
        var anonClient = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var regToken = await ExtractAntiforgeryTokenAsync(anonClient, "/Account/Register");
        var regResp = await anonClient.PostAsync("/Account/Register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = regToken,
            ["FullName"] = "New Field Inspector",
            ["Role"] = AppRoles.RoadInspector,
            ["Email"] = "fieldnew@pavementvision.ai",
            ["Department"] = "Field",
            ["JobTitle"] = "Inspector",
            ["Password"] = "Field@12345",
            ["ConfirmPassword"] = "Field@12345"
        }));
        Assert.Equal(HttpStatusCode.Redirect, regResp.StatusCode);

        // 10. Soft Delete Road & verify notifications + missing assessment handling
        var delToken = await ExtractAntiforgeryTokenAsync(adminClient, "/Roads", formActionContains: "/Roads/Delete");
        var delResp = await adminClient.PostAsync("/Roads/Delete", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = delToken,
            ["id"] = roadId.ToString()
        }));
        Assert.Equal(HttpStatusCode.Redirect, delResp.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await adminClient.GetAsync($"/Roads/Details/{roadId}")).StatusCode);

        // Deleted or non-existent assessment returns styled Assessment Record Not Found view instead of bare browser 404
        var missingAssessResp = await adminClient.GetAsync($"/Assessments/Details/{assessmentId}");
        Assert.Equal(HttpStatusCode.NotFound, missingAssessResp.StatusCode);
        var missingAssessHtml = await missingAssessResp.Content.ReadAsStringAsync();
        Assert.Contains("Assessment Record Not Found", missingAssessHtml);
        Assert.Contains("Back to Notifications", missingAssessHtml);
    }

    private static async Task<string> ExtractAntiforgeryTokenAsync(HttpClient client, string url, string? formActionContains = null)
    {
        var resp = await client.GetAsync(url);
        resp.EnsureSuccessStatusCode();
        var html = await resp.Content.ReadAsStringAsync();

        string pattern = string.IsNullOrEmpty(formActionContains)
            ? @"<input name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)"""
            : $@"action=""[^""]*{System.Text.RegularExpressions.Regex.Escape(formActionContains)}[^""]*"".*?<input name=""__RequestVerificationToken"" type=""hidden"" value=""([^""]+)""";

        var match = System.Text.RegularExpressions.Regex.Match(html, pattern, System.Text.RegularExpressions.RegexOptions.Singleline);
        Assert.True(match.Success, $"Anti-forgery token not found at {url} (filter: {formActionContains ?? "none"}).");
        return match.Groups[1].Value;
    }

    private static async Task SignInAsync(HttpClient client, string email, string password)
    {
        var token = await ExtractAntiforgeryTokenAsync(client, "/Account/Login");
        var postResp = await client.PostAsync("/Account/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["Email"] = email,
            ["Password"] = password,
            ["RememberMe"] = "false"
        }));
        Assert.Equal(HttpStatusCode.Redirect, postResp.StatusCode);
    }
}
