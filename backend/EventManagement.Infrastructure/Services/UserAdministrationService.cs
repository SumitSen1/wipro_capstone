using System.Data;
using EventManagement.Application.DTOs.Administration;
using EventManagement.Application.DTOs.Common;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventManagement.Infrastructure.Services;

public class UserAdministrationService : IUserAdministrationService
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public UserAdministrationService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<PagedResultDto<AdminUserDto>> GetUsersAsync(UserQueryParameters parameters)
    {
        var pageNumber = Math.Max(1, parameters.PageNumber);
        var pageSize = Math.Clamp(parameters.PageSize, 1, 100);
        var query = _userManager.Users.AsNoTracking();

        if (parameters.IsActive.HasValue)
        {
            query = query.Where(user => user.IsActive == parameters.IsActive.Value);
        }

        if (!string.IsNullOrWhiteSpace(parameters.Search))
        {
            var search = parameters.Search.Trim();
            query = query.Where(user =>
                user.FullName.Contains(search)
                || (user.Email != null && user.Email.Contains(search)));
        }

        var totalCount = await query.CountAsync();
        var users = await query
            .OrderBy(user => user.FullName)
            .ThenBy(user => user.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var userIds = users.Select(user => user.Id).ToArray();
        var roleAssignments = await (
            from userRole in _context.UserRoles.AsNoTracking()
            join role in _context.Roles.AsNoTracking() on userRole.RoleId equals role.Id
            where userIds.Contains(userRole.UserId)
            select new { userRole.UserId, RoleName = role.Name! })
            .ToListAsync();
        var rolesByUser = roleAssignments
            .GroupBy(assignment => assignment.UserId)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<string>)group.Select(assignment => assignment.RoleName).Order().ToArray());

        return new PagedResultDto<AdminUserDto>
        {
            Items = users.Select(user => ToDto(
                user,
                rolesByUser.GetValueOrDefault(user.Id) ?? Array.Empty<string>())),
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
    }

    public async Task<IReadOnlyList<RoleSummaryDto>> GetRolesAsync()
    {
        var roles = await _roleManager.Roles
            .AsNoTracking()
            .OrderBy(role => role.Name)
            .ToListAsync();
        var userCounts = await _context.UserRoles
            .AsNoTracking()
            .GroupBy(userRole => userRole.RoleId)
            .Select(group => new { RoleId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.RoleId, group => group.Count);

        return roles.Select(role => new RoleSummaryDto
        {
            Name = role.Name ?? string.Empty,
            UserCount = userCounts.GetValueOrDefault(role.Id)
        }).ToArray();
    }

    public async Task<AdminUserDto> UpdateUserStatusAsync(
        string userId,
        string currentAdminId,
        bool isActive)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            await EnsureActiveSuperAdminAsync(currentAdminId);
            var user = await FindUserAsync(userId);
            EnsureNotSelf(userId, currentAdminId);

            if (user.IsActive == isActive)
            {
                await transaction.CommitAsync();
                return await GetUserDtoAsync(user);
            }

            if (!isActive)
            {
                await EnsureNotLastActiveSuperAdminAsync(user);
            }

            user.IsActive = isActive;
            EnsureSucceeded(await _userManager.UpdateAsync(user));
            EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
            await transaction.CommitAsync();
            return await GetUserDtoAsync(user);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<AdminUserDto> UpdateUserRolesAsync(
        string userId,
        string currentAdminId,
        IReadOnlyCollection<string> roles)
    {
        var requestedRoles = NormalizeRoles(roles);
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            await EnsureActiveSuperAdminAsync(currentAdminId);
            var user = await FindUserAsync(userId);
            EnsureNotSelf(userId, currentAdminId);

            var currentRoles = await _userManager.GetRolesAsync(user);
            if (user.IsActive
                && currentRoles.Contains(UserRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase)
                && !requestedRoles.Contains(UserRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
            {
                await EnsureNotLastActiveSuperAdminAsync(user);
            }

            var rolesToRemove = currentRoles
                .Where(role => !requestedRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
                .ToArray();
            var rolesToAdd = requestedRoles
                .Where(role => !currentRoles.Contains(role, StringComparer.OrdinalIgnoreCase))
                .ToArray();

            if (rolesToRemove.Length > 0)
            {
                EnsureSucceeded(await _userManager.RemoveFromRolesAsync(user, rolesToRemove));
            }

            if (rolesToAdd.Length > 0)
            {
                EnsureSucceeded(await _userManager.AddToRolesAsync(user, rolesToAdd));
            }

            if (rolesToRemove.Length > 0 || rolesToAdd.Length > 0)
            {
                EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
            }

            await transaction.CommitAsync();
            return await GetUserDtoAsync(user);
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    private async Task<ApplicationUser> FindUserAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        return user ?? throw new KeyNotFoundException("User not found.");
    }

    private async Task EnsureActiveSuperAdminAsync(string userId)
    {
        var administrator = await FindUserAsync(userId);
        if (!administrator.IsActive
            || !await _userManager.IsInRoleAsync(administrator, UserRoles.SuperAdmin))
        {
            throw new UnauthorizedAccessException("Only an active Super Admin can manage user accounts.");
        }
    }

    private async Task<AdminUserDto> GetUserDtoAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        return ToDto(user, roles.ToArray());
    }

    private async Task EnsureNotLastActiveSuperAdminAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        if (!user.IsActive || !roles.Contains(UserRoles.SuperAdmin, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var activeSuperAdmins = await (
            from userRole in _context.UserRoles
            join role in _context.Roles on userRole.RoleId equals role.Id
            join candidate in _context.Users on userRole.UserId equals candidate.Id
            where role.Name == UserRoles.SuperAdmin && candidate.IsActive
            select candidate.Id)
            .Distinct()
            .CountAsync();

        if (activeSuperAdmins <= 1)
        {
            throw new InvalidOperationException("The last active Super Admin cannot be deactivated or demoted.");
        }
    }

    private static IReadOnlyList<string> NormalizeRoles(IReadOnlyCollection<string> roles)
    {
        if (roles.Count == 0)
        {
            throw new ArgumentException("At least one role must remain assigned to the user.");
        }

        var roleNames = UserRoles.All.ToDictionary(role => role, StringComparer.OrdinalIgnoreCase);
        var normalized = new List<string>(roles.Count);
        foreach (var role in roles)
        {
            if (string.IsNullOrWhiteSpace(role) || !roleNames.TryGetValue(role.Trim(), out var canonicalRole))
            {
                throw new ArgumentException($"'{role}' is not a supported role.");
            }

            if (normalized.Contains(canonicalRole, StringComparer.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Role '{canonicalRole}' was specified more than once.");
            }

            normalized.Add(canonicalRole);
        }

        return normalized;
    }

    private static void EnsureNotSelf(string userId, string currentAdminId)
    {
        if (string.Equals(userId, currentAdminId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("You cannot change your own account status or roles.");
        }
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }

    private static AdminUserDto ToDto(ApplicationUser user, IReadOnlyList<string> roles) =>
        new()
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt,
            Roles = roles
        };
}
