using EventManagement.Application.DTOs.Administration;
using EventManagement.Application.DTOs.Common;

namespace EventManagement.Application.Interfaces;

public interface IUserAdministrationService
{
    Task<PagedResultDto<AdminUserDto>> GetUsersAsync(UserQueryParameters parameters);
    Task<IReadOnlyList<RoleSummaryDto>> GetRolesAsync();
    Task<AdminUserDto> UpdateUserStatusAsync(string userId, string currentAdminId, bool isActive);
    Task<AdminUserDto> UpdateUserRolesAsync(
        string userId,
        string currentAdminId,
        IReadOnlyCollection<string> roles);
}
