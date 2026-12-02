using System.Security.Claims;
using EventManagement.Application.Services;
using EventManagement.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace EventManagement.API.Security;

public static class JwtSecurityStampValidator
{
    public static async Task<bool> IsValidAsync(
        ClaimsPrincipal? principal,
        UserManager<ApplicationUser> userManager)
    {
        var userId = principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var tokenSecurityStamp = principal?.FindFirstValue(JwtTokenGenerator.SecurityStampClaimType);
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(tokenSecurityStamp))
        {
            return false;
        }

        var user = await userManager.FindByIdAsync(userId);
        return user is { IsActive: true }
            && string.Equals(user.SecurityStamp, tokenSecurityStamp, StringComparison.Ordinal);
    }
}
