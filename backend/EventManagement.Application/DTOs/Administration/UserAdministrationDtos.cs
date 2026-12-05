using System.ComponentModel.DataAnnotations;

namespace EventManagement.Application.DTOs.Administration;

public class UserQueryParameters
{
    public string? Search { get; set; }
    public bool? IsActive { get; set; }

    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

public class AdminUserDto
{
    public string Id { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public IReadOnlyList<string> Roles { get; set; } = [];
}

public class UpdateUserStatusDto
{
    [Required]
    public bool? IsActive { get; set; }
}

public class UpdateUserRolesDto
{
    [Required]
    public List<string> Roles { get; set; } = [];
}

public class RoleSummaryDto
{
    public string Name { get; set; } = string.Empty;
    public int UserCount { get; set; }
}
