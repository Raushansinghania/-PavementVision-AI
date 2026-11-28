/*
================================================================================
  PavementVision AI — College Faculty Demonstration SQL Queries (Read-Only)
  Database : PavementVisionAIDb
  Server   : (localdb)\MSSQLLocalDB (SQL Server LocalDB)
  Auth     : Windows Authentication (Trusted_Connection=True)
  Note     : All queries below are strictly READ-ONLY (SELECT only).
             No passwords, password hashes, security stamps, or secrets are exposed.
================================================================================
*/

USE PavementVisionAIDb;
GO

--------------------------------------------------------------------------------
-- 1. DISPLAY ALL ROADS (Active & Archived Summary)
--------------------------------------------------------------------------------
SELECT
    Id,
    RoadCode,
    Name AS RoadName,
    Location,
    City,
    State,
    CASE RoadType
        WHEN 1 THEN 'Highway'
        WHEN 2 THEN 'Expressway'
        WHEN 3 THEN 'Arterial'
        WHEN 4 THEN 'Collector'
        WHEN 5 THEN 'LocalStreet'
        WHEN 6 THEN 'RuralRoad'
        WHEN 7 THEN 'IndustrialRoad'
        ELSE 'Other'
    END AS RoadTypeName,
    LengthKm,
    SurfaceMaterial,
    IsApproved,
    IsDeleted,
    DateAdded
FROM Roads
ORDER BY IsDeleted ASC, Id ASC;
GO

--------------------------------------------------------------------------------
-- 2. DISPLAY APPLICATION USERS SAFELY (NO PASSWORD HASHES OR TOKENS)
--------------------------------------------------------------------------------
SELECT
    u.Id AS UserId,
    u.FullName,
    u.Email,
    u.Department,
    u.JobTitle,
    r.Name AS AssignedRole,
    u.IsActive,
    u.EmailConfirmed,
    u.CreatedAt
FROM ApplicationUsers u
LEFT JOIN AspNetUserRoles ur ON u.Id = ur.UserId
LEFT JOIN AspNetRoles r ON ur.RoleId = r.Id
ORDER BY r.Name, u.FullName;
GO

--------------------------------------------------------------------------------
-- 3. DISPLAY ALL INSPECTIONS (WITH ROAD & INSPECTOR DETAILS)
--------------------------------------------------------------------------------
SELECT
    i.Id AS InspectionId,
    i.InspectionCode,
    r.RoadCode,
    r.Name AS RoadName,
    u.FullName AS InspectorName,
    i.InspectionDate,
    i.InspectionLocation,
    i.WeatherCondition,
    CASE i.Status
        WHEN 1 THEN 'Pending'
        WHEN 2 THEN 'Processing'
        WHEN 3 THEN 'Completed'
        WHEN 4 THEN 'RequiresReview'
        WHEN 5 THEN 'Reviewed'
        WHEN 6 THEN 'Failed'
        ELSE 'Unknown'
    END AS InspectionStatus,
    i.IsDeleted
FROM Inspections i
INNER JOIN Roads r ON i.RoadId = r.Id
INNER JOIN ApplicationUsers u ON i.InspectorId = u.Id
ORDER BY i.InspectionDate DESC;
GO

--------------------------------------------------------------------------------
-- 4. DISPLAY PAVEMENT ASSESSMENT RESULTS
--------------------------------------------------------------------------------
SELECT
    a.Id AS AssessmentId,
    r.RoadCode,
    r.Name AS RoadName,
    i.InspectionCode,
    a.ConditionScore,
    CASE a.ConditionCategory
        WHEN 1 THEN 'Good'
        WHEN 2 THEN 'Moderate'
        WHEN 3 THEN 'Poor'
        WHEN 4 THEN 'Critical'
        ELSE 'Unknown'
    END AS ConditionCategory,
    CASE a.OverallSeverity
        WHEN 1 THEN 'Low'
        WHEN 2 THEN 'Medium'
        WHEN 3 THEN 'High'
        WHEN 4 THEN 'Critical'
        ELSE 'Unknown'
    END AS OverallSeverity,
    a.TotalDamageCount,
    a.PotholeCount,
    a.CrackCount,
    a.OtherDefectCount,
    a.AffectedAreaPercentage,
    a.AverageConfidence,
    CASE a.AnalysisMode
        WHEN 1 THEN 'YoloModel'
        WHEN 2 THEN 'OpenCvExperimental'
        WHEN 3 THEN 'DemoFallback'
        ELSE 'Unknown'
    END AS AnalysisMode,
    a.IsVerifiedAI,
    a.ModelName,
    a.IsManuallyReviewed,
    a.AssessedAt,
    a.IsDeleted
FROM PavementAssessments a
INNER JOIN Roads r ON a.RoadId = r.Id
INNER JOIN Inspections i ON a.InspectionId = i.Id
ORDER BY a.AssessedAt DESC;
GO

--------------------------------------------------------------------------------
-- 5. DISPLAY DETECTED DAMAGE (BOUNDING BOXES, SEVERITY & CONFIDENCE)
--------------------------------------------------------------------------------
SELECT
    d.Id AS DetectionId,
    d.PavementAssessmentId AS AssessmentId,
    r.RoadCode,
    CASE d.Category
        WHEN 1 THEN 'Pothole'
        WHEN 2 THEN 'LongitudinalCrack'
        WHEN 3 THEN 'TransverseCrack'
        WHEN 4 THEN 'AlligatorCrack'
        WHEN 5 THEN 'SurfaceDeterioration'
        WHEN 6 THEN 'RoadPatch'
        ELSE 'Other'
    END AS DefectCategory,
    d.Confidence,
    CASE d.Severity
        WHEN 1 THEN 'Low'
        WHEN 2 THEN 'Medium'
        WHEN 3 THEN 'High'
        WHEN 4 THEN 'Critical'
        ELSE 'Unknown'
    END AS Severity,
    d.BBoxX,
    d.BBoxY,
    d.BBoxWidth,
    d.BBoxHeight,
    d.AffectedAreaPercentage,
    d.Description
FROM DamageDetections d
INNER JOIN PavementAssessments a ON d.PavementAssessmentId = a.Id
INNER JOIN Roads r ON a.RoadId = r.Id
WHERE a.IsDeleted = 0
ORDER BY d.PavementAssessmentId DESC, d.Id ASC;
GO

--------------------------------------------------------------------------------
-- 6. DISPLAY NOTIFICATIONS & INFRASTRUCTURE ALERTS
--------------------------------------------------------------------------------
SELECT
    n.Id AS NotificationId,
    CASE n.Type
        WHEN 1 THEN 'CriticalRoad'
        WHEN 2 THEN 'HighSeverityDamage'
        WHEN 3 THEN 'NewlyDetectedPotholes'
        WHEN 4 THEN 'ProcessingFailed'
        WHEN 5 THEN 'PendingReview'
        WHEN 6 THEN 'SystemInfo'
        ELSE 'Other'
    END AS NotificationType,
    CASE n.Severity
        WHEN 1 THEN 'Info'
        WHEN 2 THEN 'Warning'
        WHEN 3 THEN 'Critical'
        ELSE 'Other'
    END AS AlertSeverity,
    n.Title,
    n.Message,
    n.RelatedEntityType,
    n.RelatedEntityId,
    n.ActionUrl,
    n.TargetRole,
    n.IsRead,
    n.CreatedAt
FROM Notifications n
ORDER BY n.CreatedAt DESC;
GO

--------------------------------------------------------------------------------
-- 7. COUNT TOTAL ROADS (TOTAL VS ACTIVE NON-DELETED)
--------------------------------------------------------------------------------
SELECT
    COUNT(*) AS TotalRoadRecords,
    SUM(CASE WHEN IsDeleted = 0 THEN 1 ELSE 0 END) AS ActiveRoads,
    SUM(CASE WHEN IsDeleted = 0 AND IsApproved = 1 THEN 1 ELSE 0 END) AS ApprovedActiveRoads,
    SUM(CASE WHEN IsDeleted = 1 THEN 1 ELSE 0 END) AS ArchivedSoftDeletedRoads
FROM Roads;
GO

--------------------------------------------------------------------------------
-- 8. COUNT TOTAL INSPECTIONS (TOTAL VS ACTIVE NON-DELETED)
--------------------------------------------------------------------------------
SELECT
    COUNT(*) AS TotalInspectionRecords,
    SUM(CASE WHEN IsDeleted = 0 THEN 1 ELSE 0 END) AS ActiveInspections,
    SUM(CASE WHEN IsDeleted = 1 THEN 1 ELSE 0 END) AS ArchivedInspections
FROM Inspections;
GO

--------------------------------------------------------------------------------
-- 9. COUNT TOTAL POTHOLES AND CRACKS (FROM ACTIVE ASSESSMENTS & DETECTIONS)
--------------------------------------------------------------------------------
-- Method A: From PavementAssessments summary counts (active records)
SELECT
    COUNT(*) AS ActiveAssessments,
    ISNULL(SUM(PotholeCount), 0) AS TotalPotholes_AssessmentSummary,
    ISNULL(SUM(CrackCount), 0) AS TotalCracks_AssessmentSummary,
    ISNULL(SUM(TotalDamageCount), 0) AS TotalDefects_AssessmentSummary
FROM PavementAssessments
WHERE IsDeleted = 0;

-- Method B: Directly from DamageDetections rows (active assessments)
SELECT
    SUM(CASE WHEN d.Category = 1 THEN 1 ELSE 0 END) AS Potholes_DetectedRows,
    SUM(CASE WHEN d.Category IN (2, 3, 4) THEN 1 ELSE 0 END) AS Cracks_DetectedRows,
    SUM(CASE WHEN d.Category IN (5, 6) THEN 1 ELSE 0 END) AS SurfaceAndPatch_DetectedRows,
    COUNT(*) AS TotalDetectionRows
FROM DamageDetections d
INNER JOIN PavementAssessments a ON d.PavementAssessmentId = a.Id
WHERE a.IsDeleted = 0;
GO

--------------------------------------------------------------------------------
-- 10. ROAD-WISE INSPECTION & CONDITION HISTORY
--------------------------------------------------------------------------------
SELECT
    r.RoadCode,
    r.Name AS RoadName,
    r.City,
    r.State,
    i.InspectionCode,
    i.InspectionDate,
    a.Id AS AssessmentId,
    a.ConditionScore,
    CASE a.ConditionCategory
        WHEN 1 THEN 'Good'
        WHEN 2 THEN 'Moderate'
        WHEN 3 THEN 'Poor'
        WHEN 4 THEN 'Critical'
        ELSE 'Unknown'
    END AS ConditionCategory,
    a.PotholeCount,
    a.CrackCount,
    a.AssessedAt
FROM Roads r
INNER JOIN Inspections i ON r.Id = i.RoadId AND i.IsDeleted = 0
INNER JOIN PavementAssessments a ON i.Id = a.InspectionId AND a.IsDeleted = 0
WHERE r.IsDeleted = 0
ORDER BY r.RoadCode ASC, a.AssessedAt DESC;
GO

--------------------------------------------------------------------------------
-- 11. FULL JOIN: ROADS + INSPECTIONS + ROAD IMAGES + ASSESSMENTS + INSPECTOR
--------------------------------------------------------------------------------
SELECT
    r.RoadCode,
    r.Name AS RoadName,
    i.InspectionCode,
    i.InspectionLocation,
    img.OriginalFileName,
    img.RelativeFilePath,
    img.AnnotatedFilePath,
    a.Id AS AssessmentId,
    a.ConditionScore,
    a.TotalDamageCount,
    u.FullName AS ConductedBy,
    a.AssessedAt
FROM PavementAssessments a
INNER JOIN Roads r ON a.RoadId = r.Id
INNER JOIN Inspections i ON a.InspectionId = i.Id
INNER JOIN RoadImages img ON a.RoadImageId = img.Id
INNER JOIN ApplicationUsers u ON a.InspectorId = u.Id
WHERE a.IsDeleted = 0
ORDER BY a.AssessedAt DESC;
GO

--------------------------------------------------------------------------------
-- 12. CHECK FOREIGN KEY RELATIONSHIPS IN SQL SERVER METADATA
--------------------------------------------------------------------------------
SELECT
    fk.name AS ForeignKeyName,
    tp.name AS ChildTable,
    cp.name AS ChildColumn,
    tr.name AS ParentTable,
    cr.name AS ParentColumn,
    fk.delete_referential_action_desc AS OnDeleteBehavior
FROM sys.foreign_keys fk
INNER JOIN sys.foreign_key_columns fkc ON fk.object_id = fkc.constraint_object_id
INNER JOIN sys.tables tp ON fkc.parent_object_id = tp.object_id
INNER JOIN sys.columns cp ON fkc.parent_object_id = cp.object_id AND fkc.parent_column_id = cp.column_id
INNER JOIN sys.tables tr ON fkc.referenced_object_id = tr.object_id
INNER JOIN sys.columns cr ON fkc.referenced_object_id = cr.object_id AND fkc.referenced_column_id = cr.column_id
ORDER BY tp.name, fk.name;
GO

--------------------------------------------------------------------------------
-- BONUS: UPLOADED ROAD IMAGES, GENERATED PDF REPORTS & SYSTEM SETTINGS
--------------------------------------------------------------------------------
SELECT
    Id, RoadId, InspectionId, OriginalFileName, RelativeFilePath, AnnotatedFilePath,
    WidthPx, HeightPx, FileSizeBytes, ProcessingStatus, UploadedAt
FROM RoadImages
WHERE IsDeleted = 0
ORDER BY UploadedAt DESC;

SELECT
    Id, ReportCode, InspectionId, PavementAssessmentId, Title, FileName, FileSizeBytes, GeneratedAt
FROM AssessmentReports
WHERE IsDeleted = 0
ORDER BY GeneratedAt DESC;

SELECT
    Id, ProfileName, GoodMinScore, ModerateMinScore, PoorMinScore,
    PotholePenaltyWeight, AlligatorCrackPenaltyWeight,
    LongitudinalCrackPenaltyWeight, TransverseCrackPenaltyWeight,
    EnableDemoFallbackWhenMlOffline, IsActive
FROM AssessmentSettings;
GO
