namespace PavementVisionAI.Data;

public static class AppRoles
{
    public const string Administrator = "Administrator";
    public const string RoadInspector = "RoadInspector";
    public const string Viewer = "Viewer";

    public static readonly string[] All = { Administrator, RoadInspector, Viewer };
}
