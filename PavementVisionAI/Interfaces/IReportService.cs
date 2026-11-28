using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Interfaces;

public interface IReportService
{
    Task<AssessmentReport> GeneratePdfReportAsync(int assessmentId, string userId, string? ipAddress);
    Task<ReportListViewModel> GetReportsAsync(string? search, bool approvedRoadsOnly = false, int page = 1, int pageSize = PaginationViewModel.DefaultPageSize);
    Task<AssessmentReport?> GetReportByIdAsync(int reportId);
    string ResolveReportPhysicalPath(string relativePath);
}
