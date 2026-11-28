using PavementVisionAI.Models;
using PavementVisionAI.ViewModels;

namespace PavementVisionAI.Interfaces;

public interface IRoadService
{
    Task<RoadListViewModel> GetRoadsAsync(string? search, string? location, RoadType? roadType, bool approvedOnly = false, int page = 1, int pageSize = PaginationViewModel.DefaultPageSize);
    Task<RoadDetailsViewModel?> GetRoadDetailsAsync(int id, bool approvedOnly = false);
    Task<Road?> GetByIdAsync(int id);
    Task<Road> CreateRoadAsync(RoadFormViewModel model, string userId, string? ipAddress);
    Task<bool> UpdateRoadAsync(int id, RoadFormViewModel model, string userId, string? ipAddress);
    Task<bool> SoftDeleteRoadAsync(int id, string userId, string? ipAddress);
    Task<List<RoadSelectOption>> GetRoadSelectOptionsAsync();
}
