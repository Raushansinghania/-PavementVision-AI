namespace PavementVisionAI.Models;

public enum RoadType
{
    Highway = 1,
    Expressway = 2,
    Arterial = 3,
    Collector = 4,
    LocalStreet = 5,
    RuralRoad = 6,
    IndustrialRoad = 7
}

public enum InspectionStatus
{
    Pending = 1,
    Processing = 2,
    Completed = 3,
    RequiresReview = 4,
    Reviewed = 5,
    Failed = 6
}

public enum ImageProcessingStatus
{
    Pending = 1,
    Processing = 2,
    Completed = 3,
    Failed = 4
}

public enum DefectCategory
{
    Pothole = 1,
    LongitudinalCrack = 2,
    TransverseCrack = 3,
    AlligatorCrack = 4,
    SurfaceDeterioration = 5,
    RoadPatch = 6
}

public enum DamageSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum ConditionCategory
{
    Good = 1,
    Moderate = 2,
    Poor = 3,
    Critical = 4
}

public enum AnalysisMode
{
    YoloModel = 1,
    OpenCvExperimental = 2,
    DemoFallback = 3
}

public enum NotificationType
{
    CriticalRoad = 1,
    HighSeverityDamage = 2,
    NewlyDetectedPotholes = 3,
    ProcessingFailed = 4,
    PendingReview = 5,
    SystemInfo = 6
}

public enum AlertSeverity
{
    Info = 1,
    Warning = 2,
    Critical = 3
}
