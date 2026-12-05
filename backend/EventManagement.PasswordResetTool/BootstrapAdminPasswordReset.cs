using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace EventManagement.PasswordResetTool;

public static class BootstrapAdminPasswordReset
{
    public static async Task<bool> VerifyConfiguredPasswordAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string configuredPassword)
    {
        var user = await FindActiveSuperAdminAsync(userManager, email);
        return await userManager.CheckPasswordAsync(user, configuredPassword);
    }

    public static async Task ResetAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string newPassword)
    {
        var user = await FindActiveSuperAdminAsync(userManager, email);

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var resetResult = await userManager.ResetPasswordAsync(user, token, newPassword);
        if (!resetResult.Succeeded)
        {
            var errors = string.Join("; ", resetResult.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Identity rejected the password reset: {errors}");
        }

        var updatedUser = await userManager.FindByIdAsync(user.Id);
        if (updatedUser == null
            || updatedUser.Id != user.Id
            || !updatedUser.IsActive
            || !await userManager.IsInRoleAsync(updatedUser, UserRoles.SuperAdmin)
            || !await userManager.CheckPasswordAsync(updatedUser, newPassword))
        {
            throw new InvalidOperationException(
                "The reset operation returned success, but the account verification failed.");
        }
    }

    private static async Task<ApplicationUser> FindActiveSuperAdminAsync(
        UserManager<ApplicationUser> userManager,
        string email)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            throw new InvalidOperationException("No account exists for the supplied email address.");
        }

        if (!user.IsActive)
        {
            throw new InvalidOperationException("The account is inactive; no password was changed.");
        }

        if (!await userManager.IsInRoleAsync(user, UserRoles.SuperAdmin))
        {
            throw new InvalidOperationException("The account is not assigned the SuperAdmin role.");
        }

        return user;
    }
}
