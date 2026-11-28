using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Interfaces;

public interface IPavementAssessmentService
{
    Task<PavementAssessment> RunAssessmentForImageAsync(int roadImageId, string userId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<List<PavementAssessment>> RunAssessmentForInspectionAsync(int inspectionId, string userId, string? ipAddress, CancellationToken cancellationToken = default);
    Task<AssessmentResultViewModel?> GetAssessmentDetailsAsync(int assessmentId);
    Task<AssessmentListViewModel> GetAssessmentsAsync(ConditionCategory? condition, DamageSeverity? severity, string? search, bool approvedRoadsOnly = false, int page = 1, int pageSize = PaginationViewModel.DefaultPageSize);
    Task<bool> ApplyManualReviewAsync(ManualReviewViewModel model, string reviewerUserId, string? ipAddress);
    Task<AssessmentSetting> GetActiveSettingsAsync();
    Task UpdateSettingsAsync(AssessmentSettingViewModel model, string userId, string? ipAddress);
    Task<HistoryComparisonViewModel> GetHistoryComparisonAsync(int? roadId, DateTime? fromDate, DateTime? toDate, string? location, ConditionCategory? condition, int? compareFromId, int? compareToId, bool approvedRoadsOnly = false, int page = 1, int pageSize = PaginationViewModel.DefaultPageSize);
}
