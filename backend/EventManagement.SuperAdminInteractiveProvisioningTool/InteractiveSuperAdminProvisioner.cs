using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace EventManagement.SuperAdminInteractiveProvisioningTool;

public sealed class ProvisioningFailureException : InvalidOperationException
{
    public ProvisioningFailureException(string message)
        : base(message)
    {
    }
}

public static class InteractiveSuperAdminProvisioner
{
    public static async Task<bool> CanProvisionAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        string userName,
        string email,
        string fullName)
    {
        ValidateDetails(userName, email, fullName);
        userName = userName.Trim();
        email = email.Trim();
        fullName = fullName.Trim();
        if (await userManager.FindByEmailAsync(email) != null
            || await userManager.FindByNameAsync(userName) != null)
        {
            return false;
        }

        if (!await roleManager.RoleExistsAsync(UserRoles.SuperAdmin))
        {
            throw new ProvisioningFailureException(
                "The existing SuperAdmin role is missing; no account was created.");
        }

        return true;
    }

    public static async Task<bool> CreateAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        string userName,
        string email,
        string fullName,
        string password)
    {
        ValidateDetails(userName, email, fullName);
        userName = userName.Trim();
        email = email.Trim();
        fullName = fullName.Trim();
        if (!await CanProvisionAsync(userManager, roleManager, userName, email, fullName))
        {
            return false;
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            FullName = fullName,
            IsActive = true,
            EmailConfirmed = true,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var validator in userManager.PasswordValidators)
        {
            IdentityResult validationResult;
            try
            {
                validationResult = await validator.ValidateAsync(userManager, user, password);
            }
            catch
            {
                throw new ProvisioningFailureException(
                    "Password validation failed; no account was created.");
            }

            if (!validationResult.Succeeded)
            {
                throw new ProvisioningFailureException(
                    "The entered password does not meet the configured Identity password requirements.");
            }
        }

        IdentityResult createResult;
        try
        {
            createResult = await userManager.CreateAsync(user, password);
        }
        catch
        {
            throw new ProvisioningFailureException(
                "Identity could not create the account; no password was displayed.");
        }

        if (!createResult.Succeeded)
        {
            throw new ProvisioningFailureException(
                "Identity rejected account creation; no password was displayed.");
        }

        IdentityResult roleResult;
        try
        {
            roleResult = await userManager.AddToRoleAsync(user, UserRoles.SuperAdmin);
        }
        catch
        {
            throw await CleanupAfterFailureAsync(
                userManager, user, userName, email, "Role assignment failed.");
        }

        if (!roleResult.Succeeded)
        {
            throw await CleanupAfterFailureAsync(
                userManager, user, userName, email, "Role assignment failed.");
        }

        try
        {
            var createdUser = await userManager.FindByIdAsync(user.Id);
            if (createdUser == null
                || createdUser.Id != user.Id
                || createdUser.UserName != userName
                || createdUser.Email != email
                || createdUser.FullName != fullName
                || !createdUser.IsActive
                || !createdUser.EmailConfirmed
                || !await userManager.IsInRoleAsync(createdUser, UserRoles.SuperAdmin)
                || !await userManager.CheckPasswordAsync(createdUser, password))
            {
                throw new ProvisioningFailureException("Account verification failed.");
            }
        }
        catch
        {
            throw await CleanupAfterFailureAsync(
                userManager, user, userName, email, "Account verification failed.");
        }

        return true;
    }

    private static async Task<ProvisioningFailureException> CleanupAfterFailureAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser newlyCreatedUser,
        string userName,
        string email,
        string operationFailure)
    {
        try
        {
            var persistedUser = await userManager.FindByIdAsync(newlyCreatedUser.Id);
            if (persistedUser == null)
            {
                return new ProvisioningFailureException(
                    $"{operationFailure} The new account is already absent; cleanup is complete.");
            }

            if (persistedUser.UserName != userName || persistedUser.Email != email)
            {
                return new ProvisioningFailureException(
                    $"{operationFailure} Cleanup was refused because the account identity did not match.");
            }

            var deleteResult = await userManager.DeleteAsync(persistedUser);
            if (!deleteResult.Succeeded)
            {
                return new ProvisioningFailureException(
                    $"{operationFailure} Cleanup failed; the newly created account may remain.");
            }

            return new ProvisioningFailureException(
                $"{operationFailure} The newly created account was removed.");
        }
        catch
        {
            return new ProvisioningFailureException(
                $"{operationFailure} Cleanup failed; the newly created account may remain.");
        }
    }

    private static void ValidateDetails(string userName, string email, string fullName)
    {
        if (string.IsNullOrWhiteSpace(userName)
            || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(fullName))
        {
            throw new ProvisioningFailureException(
                "Username, email, and full name are required; no account was created.");
        }
    }
}
