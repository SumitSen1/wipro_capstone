using System.Security.Cryptography;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace EventManagement.SuperAdminProvisioningTool;

public sealed class ProvisionedSuperAdmin
{
    public ProvisionedSuperAdmin(string email, string password)
    {
        Email = email;
        Password = password;
    }

    public string Email { get; }
    public string Password { get; }

    public override string ToString() =>
        $"ProvisionedSuperAdmin {{ Email = {Email}, Password = [REDACTED] }}";
}

public static class SuperAdminProvisioner
{
    public static async Task<ProvisionedSuperAdmin?> CreateAsync(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        string userName,
        string email,
        string fullName)
    {
        if (string.IsNullOrWhiteSpace(userName)
            || string.IsNullOrWhiteSpace(email)
            || string.IsNullOrWhiteSpace(fullName))
        {
            throw new ArgumentException("Username, email, and full name are required.");
        }

        userName = userName.Trim();
        email = email.Trim();
        fullName = fullName.Trim();

        if (await userManager.FindByEmailAsync(email) != null
            || await userManager.FindByNameAsync(userName) != null)
        {
            return null;
        }

        if (!await roleManager.RoleExistsAsync(UserRoles.SuperAdmin))
        {
            throw new InvalidOperationException(
                $"The existing {UserRoles.SuperAdmin} role is missing; no user was created.");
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
        var password = GeneratePassword(userManager.Options.Password);

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Identity could not create the account: {DescribeErrors(createResult)}");
        }

        IdentityResult roleResult;
        try
        {
            roleResult = await userManager.AddToRoleAsync(user, UserRoles.SuperAdmin);
        }
        catch (Exception roleException)
        {
            throw await CleanupAfterFailureAsync(
                userManager,
                user,
                new InvalidOperationException("Identity role assignment threw an exception.", roleException));
        }

        if (!roleResult.Succeeded)
        {
            throw await CleanupAfterFailureAsync(
                userManager,
                user,
                new InvalidOperationException(
                    $"Identity could not assign {UserRoles.SuperAdmin}: {DescribeErrors(roleResult)}"));
        }

        try
        {
            var createdUser = await userManager.FindByIdAsync(user.Id);
            if (createdUser == null
                || createdUser.Email != email
                || createdUser.UserName != userName
                || createdUser.FullName != fullName
                || !createdUser.IsActive
                || !createdUser.EmailConfirmed
                || !await userManager.IsInRoleAsync(createdUser, UserRoles.SuperAdmin)
                || !await userManager.CheckPasswordAsync(createdUser, password))
            {
                throw new InvalidOperationException("Post-creation account verification failed.");
            }
        }
        catch (Exception verificationException)
        {
            throw await CleanupAfterFailureAsync(
                userManager,
                user,
                new InvalidOperationException(
                    "Post-creation verification failed.",
                    verificationException));
        }

        return new ProvisionedSuperAdmin(email, password);
    }

    private static string GeneratePassword(PasswordOptions options)
    {
        const string lowercase = "abcdefghijklmnopqrstuvwxyz";
        const string uppercase = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        const string digits = "0123456789";
        const string symbols = "!@#$%^&*()-_=+[]{}?";
        var requiredSets = new List<string>();

        if (options.RequireLowercase)
        {
            requiredSets.Add(lowercase);
        }

        if (options.RequireUppercase)
        {
            requiredSets.Add(uppercase);
        }

        if (options.RequireDigit)
        {
            requiredSets.Add(digits);
        }

        if (options.RequireNonAlphanumeric)
        {
            requiredSets.Add(symbols);
        }

        var alphabet = lowercase + uppercase + digits + symbols;
        if (options.RequiredUniqueChars > alphabet.Distinct().Count())
        {
            throw new InvalidOperationException(
                "The configured Identity password policy cannot be met by the password generator.");
        }

        var length = Math.Max(Math.Max(32, options.RequiredLength), requiredSets.Count);
        var characters = new List<char>(length);

        foreach (var characterSet in requiredSets)
        {
            characters.Add(PickRandomCharacter(characterSet));
        }

        while (characters.Distinct().Count() < options.RequiredUniqueChars)
        {
            var candidate = PickRandomCharacter(alphabet);
            if (!characters.Contains(candidate))
            {
                characters.Add(candidate);
            }
        }

        while (characters.Count < length)
        {
            characters.Add(PickRandomCharacter(alphabet));
        }

        for (var index = characters.Count - 1; index > 0; index--)
        {
            var otherIndex = RandomNumberGenerator.GetInt32(index + 1);
            (characters[index], characters[otherIndex]) = (characters[otherIndex], characters[index]);
        }

        return new string(characters.ToArray());
    }

    private static char PickRandomCharacter(string characters) =>
        characters[RandomNumberGenerator.GetInt32(characters.Length)];

    private static string DescribeErrors(IdentityResult result) =>
        string.Join("; ", result.Errors.Select(error => error.Description));

    private static async Task<Exception> CleanupAfterFailureAsync(
        UserManager<ApplicationUser> userManager,
        ApplicationUser user,
        Exception operationFailure)
    {
        IdentityResult? deleteResult = null;
        Exception? cleanupException = null;
        try
        {
            deleteResult = await userManager.DeleteAsync(user);
        }
        catch (Exception exception)
        {
            cleanupException = exception;
        }

        if (cleanupException != null)
        {
            return new InvalidOperationException(
                "Provisioning failed and cleanup threw an exception; see inner exceptions for both failures.",
                new AggregateException(operationFailure, cleanupException));
        }

        if (deleteResult == null)
        {
            var missingResultFailure = new InvalidOperationException(
                "Cleanup returned no Identity result.");
            return new InvalidOperationException(
                "Provisioning failed and cleanup returned no result; see inner exceptions for both failures.",
                new AggregateException(operationFailure, missingResultFailure));
        }

        if (!deleteResult.Succeeded)
        {
            var deleteFailure = new InvalidOperationException(
                $"Identity cleanup failed: {DescribeErrors(deleteResult)}");
            return new InvalidOperationException(
                "Provisioning failed and cleanup also failed; see inner exceptions for both failures.",
                new AggregateException(operationFailure, deleteFailure));
        }

        return operationFailure;
    }
}
