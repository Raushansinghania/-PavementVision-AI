# PavementVision AI — Database Documentation

## 1. Database Overview

**PavementVision AI** uses a relational **Microsoft SQL Server** database managed through **Entity Framework Core 10** (Code-First approach with Migrations) and **ASP.NET Core Identity**. It stores road inventory, field inspection metadata, uploaded photograph references (original and AI-annotated image paths), automated and manually reviewed pavement condition assessments, individual defect bounding boxes, PDF inspection report metadata, configurable scoring weights, user notifications, and security/engineering audit logs.

| Configuration Item | Verified Value |
| :--- | :--- |
| **Database Name** | `PavementVisionAIDb` |
| **SQL Server Instance** | `(localdb)\MSSQLLocalDB` (SQL Server LocalDB v17.0.4025.3) |
| **Authentication Method** | Windows Integrated Authentication (`Trusted_Connection=True`) |
| **Database Provider** | `Microsoft.EntityFrameworkCore.SqlServer` (`10.0.0`) |
| **Identity Provider** | `Microsoft.AspNetCore.Identity.EntityFrameworkCore` (`10.0.0`) |
| **DbContext Class** | `PavementVisionAI.Data.ApplicationDbContext` |
| **Connection String Key** | `ConnectionStrings:DefaultConnection` in `PavementVisionAI/appsettings.json` |
| **Applied Migration** | `20261125093531_InitialCreate` (verified in `__EFMigrationsHistory`) |
| **Total Database Tables** | **17 tables** (9 domain tables + 7 ASP.NET Core Identity tables + 1 EF migration history table) |

---

## 2. Actual Database Tables & Row Counts

> Counts below were queried directly from `PavementVisionAIDb` on `(localdb)\MSSQLLocalDB` using `sys.tables` and `sys.partitions`.

### A. Core Domain Tables

| # | Table Name | Primary Key | Foreign Keys | Important Columns & SQL Data Types | Purpose | Records (Total / Active) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | `ApplicationUsers` | `Id` (`nvarchar(450)`) | *(Identity root)* | `FullName` (`nvarchar(120)`), `Email` (`nvarchar(256)`), `Department` (`nvarchar(120)`), `JobTitle` (`nvarchar(100)`), `IsActive` (`bit`), `CreatedAt` (`datetime2`), `UpdatedAt` (`datetime2`) | Stores Administrator, RoadInspector, and Viewer user accounts (extends `IdentityUser`). | `4` / `4` |
| 2 | `Roads` | `Id` (`int`, identity) | `CreatedByUserId` → `ApplicationUsers(Id)` | `RoadCode` (`nvarchar(30)`, unique), `Name` (`nvarchar(150)`), `Location` (`nvarchar(200)`), `City` (`nvarchar(100)`), `State` (`nvarchar(100)`), `RoadType` (`int` enum), `LengthKm` (`decimal(10,2)`), `SurfaceMaterial` (`nvarchar(80)`), `IsApproved` (`bit`), `IsDeleted` (`bit`), `DeletedAt` (`datetime2`) | Monitored road inventory & corridor metadata with soft-delete support. | `9` / `8` |
| 3 | `Inspections` | `Id` (`int`, identity) | `RoadId` → `Roads(Id)`<br>`InspectorId` → `ApplicationUsers(Id)` | `InspectionCode` (`nvarchar(40)`, unique), `InspectionDate` (`datetime2`), `InspectionLocation` (`nvarchar(250)`), `WeatherCondition` (`nvarchar(60)`), `Notes` (`nvarchar(2000)`), `Status` (`int` enum), `IsDeleted` (`bit`) | Field inspection survey sessions associated with a road and inspector. | `7` / `6` |
| 4 | `RoadImages` | `Id` (`int`, identity) | `RoadId` → `Roads(Id)`<br>`InspectionId` → `Inspections(Id)`<br>`UploadedByUserId` → `ApplicationUsers(Id)` | `OriginalFileName` (`nvarchar(260)`), `StoredFileName` (`nvarchar(260)`), `RelativeFilePath` (`nvarchar(500)`), `AnnotatedFilePath` (`nvarchar(500)`), `ContentType` (`nvarchar(60)`), `FileSizeBytes` (`bigint`), `WidthPx` (`int`), `HeightPx` (`int`), `ProcessingStatus` (`int` enum), `UploadedAt` (`datetime2`), `IsDeleted` (`bit`) | Metadata & disk paths for original and AI-annotated road photos (files stored on disk under `wwwroot/uploads/`). | `7` / `6` |
| 5 | `PavementAssessments` | `Id` (`int`, identity) | `RoadId` → `Roads(Id)`<br>`InspectionId` → `Inspections(Id)`<br>`RoadImageId` → `RoadImages(Id)`<br>`InspectorId` → `ApplicationUsers(Id)`<br>`ReviewedByUserId` → `ApplicationUsers(Id)` | `ConditionScore` (`decimal(5,2)`), `ConditionCategory` (`int` enum), `OverallSeverity` (`int` enum), `TotalDamageCount` (`int`), `PotholeCount` (`int`), `CrackCount` (`int`), `OtherDefectCount` (`int`), `AffectedAreaPercentage` (`decimal(5,2)`), `AverageConfidence` (`decimal(5,4)`), `AnalysisMode` (`int` enum), `IsVerifiedAI` (`bit`), `ModelName` (`nvarchar(120)`), `ProcessingTimeMs` (`float`), `IsManuallyReviewed` (`bit`), `OriginalConditionScore` (`decimal(5,2)`), `AssessedAt` (`datetime2`), `IsDeleted` (`bit`) | Automated condition scores, mode labels (`YoloModel`/`OpenCvExperimental`/`DemoFallback`), recommendations, and manual engineer overrides. | `8` / `7` |
| 6 | `DamageDetections` | `Id` (`int`, identity) | `PavementAssessmentId` → `PavementAssessments(Id)` (`CASCADE`) | `Category` (`int` enum), `Confidence` (`decimal(5,4)`), `Severity` (`int` enum), `BBoxX` (`int`), `BBoxY` (`int`), `BBoxWidth` (`int`), `BBoxHeight` (`int`), `AffectedAreaPercentage` (`decimal(5,2)`), `Description` (`nvarchar(500)`) | Individual detected defects (potholes, cracks, surface deterioration, patches) and bounding boxes per assessment. | `26` / `26` |
| 7 | `AssessmentReports` | `Id` (`int`, identity) | `InspectionId` → `Inspections(Id)`<br>`PavementAssessmentId` → `PavementAssessments(Id)`<br>`GeneratedByUserId` → `ApplicationUsers(Id)` | `ReportCode` (`nvarchar(40)`, unique), `Title` (`nvarchar(200)`), `FileName` (`nvarchar(260)`), `FilePath` (`nvarchar(500)`), `FileSizeBytes` (`bigint`), `GeneratedAt` (`datetime2`), `IsDeleted` (`bit`) | Metadata for generated QuestPDF inspection reports stored in `App_Data/Reports/`. | `2` / `1` |
| 8 | `Notifications` | `Id` (`int`, identity) | `UserId` → `ApplicationUsers(Id)` | `TargetRole` (`nvarchar(50)`), `Type` (`int` enum), `Severity` (`int` enum), `Title` (`nvarchar(160)`), `Message` (`nvarchar(1000)`), `RelatedEntityType` (`nvarchar(60)`), `RelatedEntityId` (`int`), `ActionUrl` (`nvarchar(300)`), `IsRead` (`bit`), `ReadAt` (`datetime2`), `CreatedAt` (`datetime2`) | Role/user alerts for critical roads, high-severity damage, potholes, failed processing, and pending reviews. | `8` / `8` |
| 9 | `AuditLogs` | `Id` (`int`, identity) | `UserId` → `ApplicationUsers(Id)` | `UserEmail` (`nvarchar(150)`), `Action` (`nvarchar(100)`), `EntityName` (`nvarchar(100)`), `EntityId` (`nvarchar(60)`), `Details` (`nvarchar(2000)`), `OldValuesJson` (`nvarchar(max)`), `NewValuesJson` (`nvarchar(max)`), `IpAddress` (`nvarchar(64)`), `CreatedAt` (`datetime2`) | Audit trail of logins, road edits/deletions, AI runs, manual score overrides, settings changes, and user management actions. | `85` / `85` |
| 10 | `AssessmentSettings` | `Id` (`int`, identity) | *(None — standalone config)* | `ProfileName` (`nvarchar(80)`), `GoodMinScore` (`int`), `ModerateMinScore` (`int`), `PoorMinScore` (`int`), `PotholePenaltyWeight` (`decimal(6,2)`), `AlligatorCrackPenaltyWeight` (`decimal(6,2)`), `LongitudinalCrackPenaltyWeight` (`decimal(6,2)`), `TransverseCrackPenaltyWeight` (`decimal(6,2)`), `SurfaceDeteriorationPenaltyWeight` (`decimal(6,2)`), `RoadPatchPenaltyWeight` (`decimal(6,2)`), `AffectedAreaMultiplier` (`decimal(6,2)`), `EnableDemoFallbackWhenMlOffline` (`bit`), `IsActive` (`bit`) | Configurable penalty weights, condition score thresholds, and ML offline fallback flag. | `1` / `1` |

### B. ASP.NET Core Identity & EF Core System Tables

| # | Table Name | Primary Key | Foreign Keys | Purpose | Records |
| :--- | :--- | :--- | :--- | :--- | :--- |
| 11 | `AspNetRoles` | `Id` (`nvarchar(450)`) | — | Stores application roles (`Administrator`, `RoadInspector`, `Viewer`). | `3` |
| 12 | `AspNetUserRoles` | `(UserId, RoleId)` | `UserId` → `ApplicationUsers(Id)` (`CASCADE`)<br>`RoleId` → `AspNetRoles(Id)` (`CASCADE`) | Maps users to their assigned roles (many-to-many). | `4` |
| 13 | `AspNetRoleClaims` | `Id` (`int`) | `RoleId` → `AspNetRoles(Id)` (`CASCADE`) | Stores optional role-level claims. | `0` |
| 14 | `AspNetUserClaims` | `Id` (`int`) | `UserId` → `ApplicationUsers(Id)` (`CASCADE`) | Stores optional user-level claims. | `0` |
| 15 | `AspNetUserLogins` | `(LoginProvider, ProviderKey)` | `UserId` → `ApplicationUsers(Id)` (`CASCADE`) | Stores external login providers (unused locally). | `0` |
| 16 | `AspNetUserTokens` | `(UserId, LoginProvider, Name)` | `UserId` → `ApplicationUsers(Id)` (`CASCADE`) | Stores user authentication tokens. | `0` |
| 17 | `__EFMigrationsHistory` | `MigrationId` (`nvarchar(150)`) | — | Tracks which EF Core migrations have been applied (`20261125093531_InitialCreate`). | `1` |

*(Note: 10 domain tables + 6 ASP.NET Identity support tables + 1 `__EFMigrationsHistory` = **17 total SQL Server tables**.)*

---

## 3. Entity Relationship Diagram (ERD)

The diagram below reflects the **exact 23 foreign key constraints** defined in `ApplicationDbContext` and verified in SQL Server (`sys.foreign_keys`):

```mermaid
erDiagram
    ApplicationUsers ||--o{ Roads : "creates (CreatedByUserId)"
    ApplicationUsers ||--o{ Inspections : "conducts (InspectorId)"
    ApplicationUsers ||--o{ RoadImages : "uploads (UploadedByUserId)"
    ApplicationUsers ||--o{ PavementAssessments : "assesses (InspectorId)"
    ApplicationUsers ||--o{ PavementAssessments : "reviews (ReviewedByUserId)"
    ApplicationUsers ||--o{ AssessmentReports : "generates (GeneratedByUserId)"
    ApplicationUsers ||--o{ Notifications : "receives (UserId)"
    ApplicationUsers ||--o{ AuditLogs : "triggers (UserId)"

    AspNetRoles ||--o{ AspNetUserRoles : "assigned via"
    ApplicationUsers ||--o{ AspNetUserRoles : "has role"

    Roads ||--o{ Inspections : "has surveys (RoadId)"
    Roads ||--o{ RoadImages : "has photos (RoadId)"
    Roads ||--o{ PavementAssessments : "has assessments (RoadId)"

    Inspections ||--o{ RoadImages : "contains (InspectionId)"
    Inspections ||--o{ PavementAssessments : "evaluates (InspectionId)"
    Inspections ||--o{ AssessmentReports : "documented by (InspectionId)"

    RoadImages ||--o{ PavementAssessments : "analyzed in (RoadImageId)"

    PavementAssessments ||--o{ DamageDetections : "detects (PavementAssessmentId, CASCADE)"
    PavementAssessments ||--o{ AssessmentReports : "exported to (PavementAssessmentId)"
```

### Delete & Integrity Behavior
- **Soft Delete (`IsDeleted`)**: `Roads`, `Inspections`, `RoadImages`, `PavementAssessments`, and `AssessmentReports` implement EF Core global query filters (`HasQueryFilter(e => !e.IsDeleted)`). Most foreign keys use `DeleteBehavior.Restrict` (`NO_ACTION` in SQL Server) to prevent accidental cascading loss of historical inspection records.
- **Cascade Delete**: `DamageDetections` → `PavementAssessments` uses `DeleteBehavior.Cascade` (`CASCADE`), and ASP.NET Identity child tables (`AspNetUserRoles`, `AspNetUserClaims`, `AspNetUserLogins`, `AspNetUserTokens`, `AspNetRoleClaims`) use `CASCADE`.
- **Unique Indexes**: `Roads.RoadCode`, `Inspections.InspectionCode`, and `AssessmentReports.ReportCode` have unique constraints in SQL Server.

---

## 4. Entity Framework Core, Migrations & C#–SQL Communication

### How `ApplicationDbContext` Works
`PavementVisionAI/Data/ApplicationDbContext.cs` inherits from `IdentityDbContext<ApplicationUser>` and exposes `DbSet<T>` properties (`Roads`, `Inspections`, `RoadImages`, `PavementAssessments`, `DamageDetections`, `AssessmentReports`, `Notifications`, `AuditLogs`, `AssessmentSettings`).
- **`OnModelCreating`**: Configures table names, unique indexes (`RoadCode`, `InspectionCode`, `ReportCode`), foreign keys (`DeleteBehavior.Restrict` / `Cascade`), and global query filters (`!IsDeleted`).
- **`SaveChangesAsync` Override**: Automatically sets `CreatedAt` and `UpdatedAt` in UTC for every entity inheriting from `BaseEntity` and `ApplicationUser`.

### How Migrations Work
- In EF Core Code-First, C# model classes in `Models/` are translated into migration files inside `PavementVisionAI/Migrations/` (`20261125093531_InitialCreate.cs`).
- On application startup, `Program.cs` calls `DbInitializer.SeedAsync(app.Services)` (unless invoked by EF design-time tools). Inside `DbInitializer`, `await db.Database.MigrateAsync();` checks `__EFMigrationsHistory` and applies any pending migrations automatically, then seeds the 3 roles, 3 demo accounts, default `AssessmentSetting` profile, and 5 baseline road inspections.

### How C# Communicates with SQL Server
1. `PavementVisionAI/appsettings.json` defines `ConnectionStrings:DefaultConnection` pointing to `Server=(localdb)\MSSQLLocalDB;Database=PavementVisionAIDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True`.
2. `Program.cs` registers `ApplicationDbContext` via `builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString))`.
3. Services (`RoadService`, `PavementAssessmentService`, `DashboardService`, `NotificationService`, `ReportService`, `AuditService`) receive `ApplicationDbContext` through ASP.NET Core Dependency Injection.
4. LINQ queries on `_db.Roads`, `_db.PavementAssessments`, etc. are compiled by EF Core into parameterized T-SQL statements (`SqlCommand` via `Microsoft.Data.SqlClient`), preventing SQL injection and returning strongly typed C# objects/ViewModels to MVC controllers and Razor views.
