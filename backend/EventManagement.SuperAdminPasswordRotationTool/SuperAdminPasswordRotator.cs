using System.Security.Cryptography;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;

namespace EventManagement.SuperAdminPasswordRotationTool;

public sealed class RotatedSuperAdminPassword
{
    public RotatedSuperAdminPassword(string email, string password)
    {
        Email = email;
        Password = password;
    }

    public string Email { get; }
    public string Password { get; }

    public override string ToString() =>
        $"RotatedSuperAdminPassword {{ Email = {Email}, Password = [REDACTED] }}";
}

public static class SuperAdminPasswordRotator
{
    public static async Task<RotatedSuperAdminPassword> RotateAsync(
        UserManager<ApplicationUser> userManager,
        string email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("An email address is required.", nameof(email));
        }

        email = email.Trim();
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            throw new InvalidOperationException("The requested account does not exist.");
        }

        if (!user.IsActive)
        {
            throw new InvalidOperationException("The requested account is inactive; no password was changed.");
        }

        if (!await userManager.IsInRoleAsync(user, UserRoles.SuperAdmin))
        {
            throw new InvalidOperationException(
                "The requested account is not assigned the SuperAdmin role; no password was changed.");
        }

        var password = GeneratePassword(userManager.Options.Password);
        string token;
        try
        {
            token = await userManager.GeneratePasswordResetTokenAsync(user);
        }
        catch
        {
            throw new InvalidOperationException("Identity could not generate a password-reset token.");
        }

        IdentityResult resetResult;
        try
        {
            resetResult = await userManager.ResetPasswordAsync(user, token, password);
        }
        catch
        {
            throw new InvalidOperationException("Identity could not reset the account password.");
        }

        if (!resetResult.Succeeded)
        {
            throw new InvalidOperationException("Identity rejected the password reset.");
        }

        try
        {
            var updatedUser = await userManager.FindByIdAsync(user.Id);
            if (updatedUser == null
                || updatedUser.Id != user.Id
                || updatedUser.Email != email
                || !updatedUser.IsActive
                || !await userManager.IsInRoleAsync(updatedUser, UserRoles.SuperAdmin)
                || !await userManager.CheckPasswordAsync(updatedUser, password))
            {
                throw new InvalidOperationException("The password reset could not be verified.");
            }
        }
        catch
        {
            throw new InvalidOperationException("Post-reset account verification failed.");
        }

        return new RotatedSuperAdminPassword(email, password);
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
}
