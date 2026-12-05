using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.Interfaces;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;

namespace EventManagement.Application.Services;

public class AuthService : IAuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;

    public AuthService(
        UserManager<ApplicationUser> userManager,
        IJwtTokenGenerator jwtTokenGenerator,
        IEmailSender emailSender,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _jwtTokenGenerator = jwtTokenGenerator;
        _emailSender = emailSender;
        _configuration = configuration;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto dto)
    {
        var email = dto.Email.Trim();
        var userName = string.IsNullOrWhiteSpace(dto.UserName) ? email : dto.UserName.Trim();
        var existingUser = await _userManager.FindByEmailAsync(email);
        if (existingUser != null)
        {
            throw new InvalidOperationException("An account with this email address already exists.");
        }

        if (await _userManager.FindByNameAsync(userName) != null)
        {
            throw new InvalidOperationException("An account with this username already exists.");
        }

        var user = new ApplicationUser
        {
            UserName = userName,
            Email = email,
            FullName = dto.FullName.Trim(),
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code == "DuplicateEmail"))
            {
                throw new InvalidOperationException("An account with this email address already exists.");
            }

            if (result.Errors.Any(error => error.Code == "DuplicateUserName"))
            {
                throw new InvalidOperationException("An account with this username already exists.");
            }

            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new ArgumentException($"Registration failed: {errors}");
        }

        IdentityResult roleResult;
        try
        {
            roleResult = await _userManager.AddToRoleAsync(user, UserRoles.Participant);
        }
        catch (InvalidOperationException exception)
        {
            await DeleteIncompleteRegistrationAsync(user, exception.Message);
            throw new InvalidOperationException(
                $"Could not assign the Participant role: {exception.Message}",
                exception);
        }

        if (!roleResult.Succeeded)
        {
            var roleErrors = string.Join("; ", roleResult.Errors.Select(error => error.Description));
            await DeleteIncompleteRegistrationAsync(user, roleErrors);
            throw new InvalidOperationException($"Could not assign the Participant role: {roleErrors}");
        }

        var roles = await _userManager.GetRolesAsync(user);

        var (token, expiresAt) = _jwtTokenGenerator.GenerateToken(user, roles);

        return new AuthResponseDto
        {
            Token = token,
            UserId = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            Roles = roles,
            ExpiresAt = expiresAt
        };
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null)
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        if (!user.IsActive)
        {
            throw new UnauthorizedAccessException("Your account has been deactivated. Please contact an administrator.");
        }

        var isPasswordValid = await _userManager.CheckPasswordAsync(user, dto.Password);
        if (!isPasswordValid)
        {
            throw new UnauthorizedAccessException("Invalid email or password.");
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expiresAt) = _jwtTokenGenerator.GenerateToken(user, roles);

        return new AuthResponseDto
        {
            Token = token,
            UserId = user.Id,
            UserName = user.UserName ?? string.Empty,
            Email = user.Email ?? string.Empty,
            FullName = user.FullName,
            Roles = roles,
            ExpiresAt = expiresAt
        };
    }

    public async Task<UserProfileDto> GetUserProfileAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new KeyNotFoundException("User not found.");
        }

        var roles = await _userManager.GetRolesAsync(user);

        return new UserProfileDto
        {
            Id = user.Id,
            UserName = user.UserName ?? string.Empty,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Roles = roles,
            IsActive = user.IsActive,
            CreatedAt = user.CreatedAt
        };
    }

    public async Task<UserProfileDto> UpdateUserProfileAsync(string userId, UpdateUserProfileDto dto)
    {
        var fullName = dto.FullName?.Trim();
        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length < 2 || fullName.Length > 100)
        {
            throw new ArgumentException("Full name must be between 2 and 100 characters.");
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new KeyNotFoundException("User not found.");
        }

        user.FullName = fullName;
        var result = await _userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new ArgumentException($"Profile update failed: {errors}");
        }

        return await GetUserProfileAsync(user.Id);
    }

    public async Task<bool> ForgotPasswordAsync(ForgotPasswordDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null || !user.IsActive)
        {
            return true;
        }

        var token = await _userManager.GeneratePasswordResetTokenAsync(user);
        if (string.IsNullOrWhiteSpace(user.Email))
        {
            throw new InvalidOperationException("The account has no email address for password recovery.");
        }

        var resetUrl = BuildPasswordResetUrl(user.Email, token);
        var message = $"""
            To reset your XYZ Events password, open this link:

            {resetUrl}

            If you did not request a password reset, you can ignore this email.
            """;

        await _emailSender.SendEmailAsync(
            user.Email,
            "Reset your XYZ Events password",
            message);
        return true;
    }

    public async Task<bool> ResetPasswordAsync(ResetPasswordDto dto)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user == null)
        {
            throw new InvalidOperationException("Invalid request.");
        }

        var result = await _userManager.ResetPasswordAsync(user, dto.Token, dto.NewPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new ArgumentException($"Failed to reset password: {errors}");
        }

        EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
        return true;
    }

    public async Task<bool> ChangePasswordAsync(string userId, ChangePasswordDto dto)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            throw new KeyNotFoundException("User not found.");
        }

        var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(e => e.Description));
            throw new ArgumentException($"Failed to change password: {errors}");
        }

        EnsureSucceeded(await _userManager.UpdateSecurityStampAsync(user));
        return true;
    }

    private static void EnsureSucceeded(IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }

    private async Task DeleteIncompleteRegistrationAsync(ApplicationUser user, string failureReason)
    {
        var result = await _userManager.DeleteAsync(user);
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException(
                $"Could not assign the Participant role ({failureReason}); incomplete account cleanup failed ({errors}).");
        }
    }

    private string BuildPasswordResetUrl(string email, string token)
    {
        var frontendBaseUrl = _configuration["FRONTEND_BASE_URL"];
        if (!Uri.TryCreate(frontendBaseUrl, UriKind.Absolute, out var frontendUri)
            || frontendUri.UserInfo.Length > 0
            || frontendUri.Query.Length > 0
            || frontendUri.Fragment.Length > 0
            || (frontendUri.Scheme != Uri.UriSchemeHttps
                && !(frontendUri.Scheme == Uri.UriSchemeHttp && frontendUri.IsLoopback)))
        {
            throw new InvalidOperationException(
                "FRONTEND_BASE_URL must be an HTTPS URL (or a loopback HTTP URL in development).");
        }

        return $"{frontendBaseUrl.TrimEnd('/')}/reset-password"
            + $"#email={Uri.EscapeDataString(email)}&token={Uri.EscapeDataString(token)}";
    }
}
