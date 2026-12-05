using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using EventManagement.API.Identity;
using EventManagement.API.Controllers;
using EventManagement.API.Security;
using EventManagement.Application.DTOs.Administration;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.Interfaces;
using EventManagement.Application.Services;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using EventManagement.PasswordResetTool;
using EventManagement.SuperAdminPasswordRotationTool;
using EventManagement.SuperAdminProvisioningTool;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EventManagement.Tests;

public class UserAdministrationServiceTests
{
    private const string ProvisioningUserName = "provisioned-admin";
    private const string ProvisioningEmail = "provisioned-admin@example.test";
    private const string ProvisioningFullName = "Provisioned Admin";

    [Fact]
    public async Task RegisterAsync_IgnoresClientSuppliedRolesAndAssignsParticipant()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var dto = JsonSerializer.Deserialize<RegisterDto>(
            """{"fullName":"  Public User  ","userName":"publicuser","email":" public@example.test ","password":"PasswordA1!","confirmPassword":"PasswordA1!","role":"SuperAdmin","roles":["SuperAdmin","EventOrganiser"]}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var response = await database.CreateAuthService(new RecordingEmailSender()).RegisterAsync(dto);
        var user = await database.UserManager.FindByEmailAsync(dto.Email.Trim());

        Assert.Equal([UserRoles.Participant], response.Roles);
        Assert.Equal([UserRoles.Participant], await database.UserManager.GetRolesAsync(user!));
        Assert.Equal("publicuser", response.UserName);
        Assert.Equal("publicuser", user!.UserName);
        Assert.Equal("public@example.test", user.Email);
        Assert.Equal("Public User", user.FullName);
        Assert.True(user.IsActive);
        Assert.False(user.EmailConfirmed);
        Assert.NotEqual("PasswordA1!", user.PasswordHash);
        Assert.True(await database.UserManager.CheckPasswordAsync(user, "PasswordA1!"));
        Assert.NotEqual(default, user.CreatedAt);
    }

    [Fact]
    public async Task RegisterAsync_UsesEmailAsUsernameForLegacyClients()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var dto = new RegisterDto
        {
            FullName = "Legacy User",
            Email = "legacy@example.test",
            Password = "PasswordA1!",
            ConfirmPassword = "PasswordA1!"
        };

        var response = await database.CreateAuthService(new RecordingEmailSender()).RegisterAsync(dto);

        Assert.Equal(dto.Email, response.UserName);
        Assert.NotNull(await database.UserManager.FindByNameAsync(dto.Email));
    }

    [Fact]
    public async Task RegisterAsync_RejectsDuplicateEmailAndUsername()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var existingByEmail = await database.CreateUserAsync(
            "duplicate-email@example.test", "Existing User", UserRoles.Participant);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.CreateAuthService(new RecordingEmailSender()).RegisterAsync(new RegisterDto
            {
                FullName = "Another User",
                Email = existingByEmail.Email!,
                UserName = "another-user",
                Password = "PasswordA1!",
                ConfirmPassword = "PasswordA1!"
            }));

        existingByEmail.UserName = "duplicate-user";
        Assert.True((await database.UserManager.UpdateAsync(existingByEmail)).Succeeded);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.CreateAuthService(new RecordingEmailSender()).RegisterAsync(new RegisterDto
            {
                FullName = "Another User",
                Email = "different-email@example.test",
                UserName = existingByEmail.UserName,
                Password = "PasswordA1!",
                ConfirmPassword = "PasswordA1!"
            }));
    }

    [Fact]
    public async Task LoginAsync_RejectsInactiveAccounts()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var user = await database.CreateUserAsync(
            "inactive-user@example.test", "Inactive User", UserRoles.Participant);
        user.IsActive = false;
        Assert.True((await database.UserManager.UpdateAsync(user)).Succeeded);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            database.CreateAuthService(new RecordingEmailSender()).LoginAsync(new LoginDto
            {
                Email = user.Email!,
                Password = "PasswordA1!"
            }));
    }

    [Fact]
    public async Task RegisterAsync_RemovesAccountWhenParticipantRoleAssignmentFails()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var participantRole = await database.RoleManager.FindByNameAsync(UserRoles.Participant);
        Assert.NotNull(participantRole);
        Assert.True((await database.RoleManager.DeleteAsync(participantRole)).Succeeded);

        var authService = database.CreateAuthService(new RecordingEmailSender());
        var dto = new RegisterDto
        {
            FullName = "Public User",
            Email = "public@example.test",
            Password = "PasswordA1!",
            ConfirmPassword = "PasswordA1!"
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() => authService.RegisterAsync(dto));
        Assert.Null(await database.UserManager.FindByEmailAsync(dto.Email));
    }

    [Fact]
    public async Task DbInitializer_CreatesBootstrapSuperAdmin()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        const string email = "bootstrap-admin@example.test";

        foreach (var roleName in UserRoles.All)
        {
            var role = await database.RoleManager.FindByNameAsync(roleName);
            Assert.NotNull(role);
            Assert.True((await database.RoleManager.DeleteAsync(role)).Succeeded);
        }

        await DbInitializer.SeedAsync(
            database.Context,
            database.UserManager,
            database.RoleManager,
            NullLogger.Instance,
            email,
            "BootstrapPassA1!",
            requireActiveSuperAdmin: true);

        var admin = await database.UserManager.FindByEmailAsync(email);
        Assert.NotNull(admin);
        foreach (var roleName in UserRoles.All)
        {
            Assert.True(await database.RoleManager.RoleExistsAsync(roleName));
        }
        Assert.True(await database.UserManager.IsInRoleAsync(admin, UserRoles.SuperAdmin));
        Assert.True(await database.UserManager.CheckPasswordAsync(admin, "BootstrapPassA1!"));
    }

    [Fact]
    public async Task DbInitializer_DoesNotChangePasswordForExistingBootstrapSuperAdmin()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        const string email = "bootstrap-admin@example.test";
        var existingAdmin = await database.CreateUserAsync(email, "Existing Admin", UserRoles.SuperAdmin);
        var existingId = existingAdmin.Id;

        await DbInitializer.SeedAsync(
            database.Context,
            database.UserManager,
            database.RoleManager,
            NullLogger.Instance,
            email,
            "BootstrapPassB2!",
            requireActiveSuperAdmin: true,
            applyMigrations: false);

        var admin = await database.UserManager.FindByEmailAsync(email);
        Assert.NotNull(admin);
        Assert.Equal(existingId, admin.Id);
        Assert.True(await database.UserManager.IsInRoleAsync(admin, UserRoles.SuperAdmin));
        Assert.True(await database.UserManager.CheckPasswordAsync(admin, "PasswordA1!"));
        Assert.False(await database.UserManager.CheckPasswordAsync(admin, "BootstrapPassB2!"));
    }

    [Fact]
    public async Task BootstrapAdminPasswordReset_UpdatesExistingAdminWithoutChangingIdentityOrRole()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        const string email = "bootstrap-admin@example.test";
        var existingAdmin = await database.CreateUserAsync(email, "Existing Admin", UserRoles.SuperAdmin);
        var existingId = existingAdmin.Id;

        Assert.False(await BootstrapAdminPasswordReset.VerifyConfiguredPasswordAsync(
            database.UserManager,
            email,
            "ResetPassB2!"));

        await BootstrapAdminPasswordReset.ResetAsync(
            database.UserManager,
            email,
            "ResetPassB2!");

        var updatedAdmin = await database.UserManager.FindByEmailAsync(email);
        Assert.NotNull(updatedAdmin);
        Assert.Equal(existingId, updatedAdmin.Id);
        Assert.True(updatedAdmin.IsActive);
        Assert.True(await database.UserManager.IsInRoleAsync(updatedAdmin, UserRoles.SuperAdmin));
        Assert.False(await database.UserManager.CheckPasswordAsync(updatedAdmin, "PasswordA1!"));
        Assert.True(await database.UserManager.CheckPasswordAsync(updatedAdmin, "ResetPassB2!"));
    }

    [Fact]
    public async Task BootstrapAdminPasswordReset_VerifiesMatchingPasswordWithoutChangingAccount()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        const string email = "bootstrap-admin@example.test";
        var existingAdmin = await database.CreateUserAsync(email, "Existing Admin", UserRoles.SuperAdmin);
        var existingId = existingAdmin.Id;

        Assert.True(await BootstrapAdminPasswordReset.VerifyConfiguredPasswordAsync(
            database.UserManager,
            email,
            "PasswordA1!"));

        var unchangedAdmin = await database.UserManager.FindByEmailAsync(email);
        Assert.NotNull(unchangedAdmin);
        Assert.Equal(existingId, unchangedAdmin.Id);
        Assert.True(await database.UserManager.CheckPasswordAsync(unchangedAdmin, "PasswordA1!"));
    }

    [Fact]
    public async Task BootstrapAdminPasswordReset_RejectsAccountWithoutSuperAdminRole()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        const string email = "participant@example.test";
        var participant = await database.CreateUserAsync(email, "Test Participant", UserRoles.Participant);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BootstrapAdminPasswordReset.ResetAsync(database.UserManager, email, "ResetPassB2!"));

        var unchangedUser = await database.UserManager.FindByIdAsync(participant.Id);
        Assert.NotNull(unchangedUser);
        Assert.True(await database.UserManager.CheckPasswordAsync(unchangedUser, "PasswordA1!"));
        Assert.False(await database.UserManager.CheckPasswordAsync(unchangedUser, "ResetPassB2!"));
    }

    [Fact]
    public async Task SuperAdminProvisioner_DuplicateEmailLeavesExistingAccountUnchanged()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var existingUser = await database.CreateUserAsync(
            ProvisioningEmail, "Existing User", UserRoles.Participant);
        var existingId = existingUser.Id;
        var existingHash = existingUser.PasswordHash;

        var result = await SuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            ProvisioningUserName,
            ProvisioningEmail,
            ProvisioningFullName);

        Assert.Null(result);
        var unchangedUser = await database.UserManager.FindByEmailAsync(ProvisioningEmail);
        Assert.NotNull(unchangedUser);
        Assert.Equal(existingId, unchangedUser.Id);
        Assert.Equal(existingHash, unchangedUser.PasswordHash);
        Assert.Equal("Existing User", unchangedUser.FullName);
        Assert.True(await database.UserManager.IsInRoleAsync(unchangedUser, UserRoles.Participant));
        Assert.False(await database.UserManager.IsInRoleAsync(unchangedUser, UserRoles.SuperAdmin));
    }

    [Fact]
    public async Task SuperAdminProvisioner_DuplicateUsernameLeavesExistingAccountUnchanged()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var existingUser = await database.CreateUserAsync(
            "other-user@example.test", "Existing User", UserRoles.Participant);
        existingUser.UserName = ProvisioningUserName;
        Assert.True((await database.UserManager.UpdateAsync(existingUser)).Succeeded);
        var existingHash = existingUser.PasswordHash;

        var result = await SuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            ProvisioningUserName,
            ProvisioningEmail,
            ProvisioningFullName);

        Assert.Null(result);
        var unchangedUser = await database.UserManager.FindByIdAsync(existingUser.Id);
        Assert.NotNull(unchangedUser);
        Assert.Equal(existingHash, unchangedUser.PasswordHash);
        Assert.Equal("other-user@example.test", unchangedUser.Email);
        Assert.True(await database.UserManager.IsInRoleAsync(unchangedUser, UserRoles.Participant));
        Assert.Null(await database.UserManager.FindByEmailAsync(ProvisioningEmail));
    }

    [Fact]
    public async Task SuperAdminProvisioner_CreatesRequestedActiveEmailConfirmedAccount()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();

        var result = await SuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            ProvisioningUserName,
            ProvisioningEmail,
            ProvisioningFullName);

        Assert.NotNull(result);
        var user = await database.UserManager.FindByEmailAsync(ProvisioningEmail);
        Assert.NotNull(user);
        Assert.Equal(ProvisioningEmail, user.Email);
        Assert.Equal(ProvisioningUserName, user.UserName);
        Assert.Equal(ProvisioningFullName, user.FullName);
        Assert.True(user.IsActive);
        Assert.True(user.EmailConfirmed);
        Assert.True(await database.UserManager.CheckPasswordAsync(user, result.Password));
        Assert.DoesNotContain(result.Password, result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuperAdminProvisioner_GeneratesPasswordAcceptedByIdentityValidators()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        database.UserManager.Options.Password.RequiredUniqueChars = 4;

        var result = await SuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            ProvisioningUserName,
            ProvisioningEmail,
            ProvisioningFullName);

        Assert.NotNull(result);
        var user = await database.UserManager.FindByEmailAsync(ProvisioningEmail);
        Assert.NotNull(user);
        foreach (var validator in database.UserManager.PasswordValidators)
        {
            var validationResult = await validator.ValidateAsync(
                database.UserManager,
                user,
                result.Password);
            Assert.True(
                validationResult.Succeeded,
                string.Join("; ", validationResult.Errors.Select(error => error.Description)));
        }
    }

    [Fact]
    public async Task SuperAdminProvisioner_AssignsExistingSuperAdminRole()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        Assert.True(await database.RoleManager.RoleExistsAsync(UserRoles.SuperAdmin));

        await SuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            ProvisioningUserName,
            ProvisioningEmail,
            ProvisioningFullName);

        var user = await database.UserManager.FindByEmailAsync(ProvisioningEmail);
        Assert.NotNull(user);
        Assert.True(await database.UserManager.IsInRoleAsync(user, UserRoles.SuperAdmin));
    }

    [Fact]
    public async Task SuperAdminProvisioner_DoesNotCreateMissingRoleOrUser()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var role = await database.RoleManager.FindByNameAsync(UserRoles.SuperAdmin);
        Assert.NotNull(role);
        Assert.True((await database.RoleManager.DeleteAsync(role)).Succeeded);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SuperAdminProvisioner.CreateAsync(
                database.UserManager,
                database.RoleManager,
                ProvisioningUserName,
                ProvisioningEmail,
                ProvisioningFullName));

        Assert.Null(await database.UserManager.FindByEmailAsync(ProvisioningEmail));
        Assert.False(await database.RoleManager.RoleExistsAsync(UserRoles.SuperAdmin));
    }

    [Fact]
    public async Task SuperAdminProvisioner_ReportsRoleAssignmentAndThrownCleanupFailures()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var userManager = new FaultInjectingUserManager(
            database.ServiceProvider,
            failRoleAssignment: true,
            throwOnDelete: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SuperAdminProvisioner.CreateAsync(
                userManager,
                database.RoleManager,
                ProvisioningUserName,
                ProvisioningEmail,
                ProvisioningFullName));

        Assert.Contains("cleanup threw an exception", exception.Message, StringComparison.Ordinal);
        var failures = Assert.IsType<AggregateException>(exception.InnerException).InnerExceptions;
        Assert.Contains(failures, failure =>
            failure.Message.Contains("role assignment failure", StringComparison.Ordinal));
        Assert.Contains(failures, failure =>
            failure.Message.Contains("cleanup failure", StringComparison.Ordinal));
        Assert.NotNull(await database.UserManager.FindByEmailAsync(ProvisioningEmail));
    }

    [Fact]
    public async Task SuperAdminProvisioner_ReportsVerificationAndIdentityCleanupFailures()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var userManager = new FaultInjectingUserManager(
            database.ServiceProvider,
            failRoleVerification: true,
            failDelete: true);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SuperAdminProvisioner.CreateAsync(
                userManager,
                database.RoleManager,
                ProvisioningUserName,
                ProvisioningEmail,
                ProvisioningFullName));

        Assert.Contains("cleanup also failed", exception.Message, StringComparison.Ordinal);
        var failures = Assert.IsType<AggregateException>(exception.InnerException).InnerExceptions;
        Assert.Contains(failures, failure =>
            failure.Message.Contains("Post-creation verification failed", StringComparison.Ordinal));
        Assert.Contains(failures, failure =>
            failure.Message.Contains("cleanup failure", StringComparison.Ordinal));
        var createdUser = await database.UserManager.FindByEmailAsync(ProvisioningEmail);
        Assert.NotNull(createdUser);
        Assert.True(await database.UserManager.IsInRoleAsync(createdUser, UserRoles.SuperAdmin));
    }

    [Fact]
    public async Task SuperAdminPasswordRotator_ChangesOnlyExistingActiveSuperAdminPassword()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var existingAdmin = await database.CreateUserAsync(
            "existing-admin@example.test", "Existing Admin", UserRoles.SuperAdmin);
        var existingId = existingAdmin.Id;
        const string oldPassword = "PasswordA1!";

        var result = await SuperAdminPasswordRotator.RotateAsync(database.UserManager, "existing-admin@example.test");

        var updatedAdmin = await database.UserManager.FindByEmailAsync("existing-admin@example.test");
        Assert.NotNull(result);
        Assert.NotNull(updatedAdmin);
        Assert.Equal(existingId, updatedAdmin.Id);
        Assert.True(updatedAdmin.IsActive);
        Assert.True(await database.UserManager.IsInRoleAsync(updatedAdmin, UserRoles.SuperAdmin));
        Assert.False(await database.UserManager.CheckPasswordAsync(updatedAdmin, oldPassword));
        Assert.True(await database.UserManager.CheckPasswordAsync(updatedAdmin, result.Password));
        Assert.DoesNotContain(result.Password, result.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuperAdminPasswordRotator_GeneratesPasswordAcceptedByApiIdentityPolicy()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        await database.CreateUserAsync("existing-admin@example.test", "Existing Admin", UserRoles.SuperAdmin);

        var result = await SuperAdminPasswordRotator.RotateAsync(database.UserManager, "existing-admin@example.test");
        var user = await database.UserManager.FindByEmailAsync("existing-admin@example.test");
        Assert.NotNull(user);

        foreach (var validator in database.UserManager.PasswordValidators)
        {
            var validationResult = await validator.ValidateAsync(
                database.UserManager,
                user,
                result.Password);
            Assert.True(
                validationResult.Succeeded,
                string.Join("; ", validationResult.Errors.Select(error => error.Description)));
        }
    }

    [Fact]
    public async Task SuperAdminPasswordRotator_RejectsInactiveOrNonAdminAccountWithoutChangingPassword()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var participant = await database.CreateUserAsync(
            "existing-user@example.test", "Existing User", UserRoles.Participant);
        const string oldPassword = "PasswordA1!";

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SuperAdminPasswordRotator.RotateAsync(database.UserManager, "existing-user@example.test"));
        Assert.True(await database.UserManager.CheckPasswordAsync(participant, oldPassword));

        var roleResult = await database.UserManager.AddToRoleAsync(participant, UserRoles.SuperAdmin);
        Assert.True(roleResult.Succeeded);
        participant.IsActive = false;
        Assert.True((await database.UserManager.UpdateAsync(participant)).Succeeded);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            SuperAdminPasswordRotator.RotateAsync(database.UserManager, "existing-user@example.test"));
        var unchangedUser = await database.UserManager.FindByIdAsync(participant.Id);
        Assert.NotNull(unchangedUser);
        Assert.True(await database.UserManager.CheckPasswordAsync(unchangedUser, oldPassword));
    }

    [Fact]
    public async Task ForgotPasswordAsync_SendsUsableResetLinkAndDoesNotSendForUnknownAccounts()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        const string email = "participant@example.test";
        await database.CreateUserAsync(email, "Test Participant", UserRoles.Participant);
        var emailSender = new RecordingEmailSender();
        var authService = database.CreateAuthService(emailSender);

        var forgotResult = await new AuthController(authService)
            .ForgotPassword(new ForgotPasswordDto { Email = email });
        var responseBody = JsonSerializer.Serialize(Assert.IsType<OkObjectResult>(forgotResult).Value);
        var sentEmail = Assert.Single(emailSender.Messages);
        Assert.Equal(email, sentEmail.Recipient);

        var resetUrl = sentEmail.TextBody
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Single(line => line.StartsWith("https://events.example.test/reset-password#", StringComparison.Ordinal));
        var resetParameters = new Uri(resetUrl).Fragment[1..]
            .Split('&')
            .Select(parameter => parameter.Split('=', 2))
            .ToDictionary(parts => parts[0], parts => Uri.UnescapeDataString(parts[1]));
        Assert.Equal(email, resetParameters["email"]);
        Assert.DoesNotContain(resetParameters["token"], responseBody, StringComparison.Ordinal);
        Assert.True(await authService.ResetPasswordAsync(new ResetPasswordDto
        {
            Email = email,
            Token = resetParameters["token"],
            NewPassword = "ResetPassB2!",
            ConfirmNewPassword = "ResetPassB2!"
        }));

        Assert.True(await authService.ForgotPasswordAsync(new ForgotPasswordDto
        {
            Email = "missing@example.test"
        }));
        Assert.Single(emailSender.Messages);
    }

    [Fact]
    public async Task ChangePasswordAsync_InvalidatesPreviouslyIssuedJwt()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);
        var oldPrincipal = await database.IssuePrincipalAsync(participant);
        var authService = database.CreateAuthService(new RecordingEmailSender());

        await authService.ChangePasswordAsync(participant.Id, new ChangePasswordDto
        {
            CurrentPassword = "PasswordA1!",
            NewPassword = "ChangedPassB2!",
            ConfirmNewPassword = "ChangedPassB2!"
        });

        Assert.False(await JwtSecurityStampValidator.IsValidAsync(oldPrincipal, database.UserManager));
        var updatedUser = await database.UserManager.FindByIdAsync(participant.Id);
        var newPrincipal = await database.IssuePrincipalAsync(updatedUser!);
        Assert.True(await JwtSecurityStampValidator.IsValidAsync(newPrincipal, database.UserManager));
    }

    [Fact]
    public async Task ResetPasswordAsync_InvalidatesPreviouslyIssuedJwt()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);
        var oldPrincipal = await database.IssuePrincipalAsync(participant);
        var authService = database.CreateAuthService(new RecordingEmailSender());
        var token = await database.UserManager.GeneratePasswordResetTokenAsync(participant);

        await authService.ResetPasswordAsync(new ResetPasswordDto
        {
            Email = participant.Email!,
            Token = token,
            NewPassword = "ResetPassB2!",
            ConfirmNewPassword = "ResetPassB2!"
        });

        Assert.False(await JwtSecurityStampValidator.IsValidAsync(oldPrincipal, database.UserManager));
        var updatedUser = await database.UserManager.FindByIdAsync(participant.Id);
        var newPrincipal = await database.IssuePrincipalAsync(updatedUser!);
        Assert.True(await JwtSecurityStampValidator.IsValidAsync(newPrincipal, database.UserManager));
    }

    [Fact]
    public async Task GetUsersAsync_FiltersPagesAndIncludesRoles()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync("admin@example.test", "Test Admin", UserRoles.SuperAdmin);
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Taylor Participant", UserRoles.Participant);

        var result = await database.Service.GetUsersAsync(new UserQueryParameters
        {
            Search = "Taylor",
            PageNumber = 1,
            PageSize = 1
        });
        var roles = await database.Service.GetRolesAsync();

        var user = Assert.Single(result.Items);
        Assert.Equal(participant.Id, user.Id);
        Assert.Equal("participant@example.test", user.UserName);
        Assert.Equal([UserRoles.Participant], user.Roles);
        Assert.Equal(1, result.TotalCount);
        Assert.Contains(roles, role => role.Name == UserRoles.SuperAdmin && role.UserCount == 1);
        Assert.NotEqual(admin.Id, user.Id);
    }

    [Fact]
    public async Task UpdateCurrentUser_UsesAuthenticatedIdentityAndChangesOnlyFullName()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);
        var controller = new AuthController(database.CreateAuthService(new RecordingEmailSender()))
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, participant.Id)],
                        "Bearer"))
                }
            }
        };
        var dto = JsonSerializer.Deserialize<UpdateUserProfileDto>(
            """{"fullName":"  Updated Participant  ","isActive":false,"roles":["SuperAdmin"]}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var result = await controller.UpdateCurrentUser(dto);

        var response = Assert.IsType<OkObjectResult>(result);
        var profile = Assert.IsType<UserProfileDto>(response.Value);
        Assert.Equal("participant@example.test", profile.UserName);
        var savedUser = await database.UserManager.FindByIdAsync(participant.Id);
        Assert.NotNull(savedUser);
        Assert.Equal("Updated Participant", savedUser.FullName);
        Assert.Equal("participant@example.test", savedUser.Email);
        Assert.True(savedUser.IsActive);
        Assert.Equal([UserRoles.Participant], await database.UserManager.GetRolesAsync(savedUser));
    }

    [Fact]
    public async Task UpdateCurrentUser_RejectsMissingAuthenticatedIdentity()
    {
        var controller = new AuthController(null!)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };

        var result = await controller.UpdateCurrentUser(new UpdateUserProfileDto { FullName = "Valid Name" });

        Assert.IsType<UnauthorizedObjectResult>(result);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("A")]
    public async Task UpdateUserProfileAsync_RejectsInvalidFullName(string fullName)
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            database.CreateAuthService(new RecordingEmailSender()).UpdateUserProfileAsync(
                participant.Id,
                new UpdateUserProfileDto { FullName = fullName }));
    }

    [Fact]
    public async Task UpdateUserStatusAsync_ChangesOtherUsersAndProtectsLastActiveAdmin()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync("admin@example.test", "Test Admin", UserRoles.SuperAdmin);
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            database.Service.UpdateUserStatusAsync(admin.Id, participant.Id, isActive: false));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            database.Service.UpdateUserStatusAsync(participant.Id, participant.Id, isActive: false));

        var oldPrincipal = await database.IssuePrincipalAsync(participant);
        var deactivated = await database.Service.UpdateUserStatusAsync(
            participant.Id, admin.Id, isActive: false);
        Assert.False(await JwtSecurityStampValidator.IsValidAsync(oldPrincipal, database.UserManager));

        var reactivated = await database.Service.UpdateUserStatusAsync(
            participant.Id, admin.Id, isActive: true);

        Assert.False(deactivated.IsActive);
        Assert.True(reactivated.IsActive);
    }

    [Fact]
    public async Task UpdateUserRolesAsync_AssignsOnlySupportedRolesAndProtectsAdminAccess()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync("admin@example.test", "Test Admin", UserRoles.SuperAdmin);
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);

        var updated = await database.Service.UpdateUserRolesAsync(
            participant.Id, admin.Id, [UserRoles.EventOrganiser]);

        Assert.Equal([UserRoles.EventOrganiser], updated.Roles);
        var reassigned = await database.Service.UpdateUserRolesAsync(
            participant.Id, admin.Id, [UserRoles.Participant]);
        Assert.Equal([UserRoles.Participant], reassigned.Roles);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            database.Service.UpdateUserRolesAsync(participant.Id, admin.Id, ["UnknownRole"]));
        var promoted = await database.Service.UpdateUserRolesAsync(
            participant.Id, admin.Id, [UserRoles.SuperAdmin]);
        Assert.Equal([UserRoles.SuperAdmin], promoted.Roles);
        Assert.True(await database.UserManager.IsInRoleAsync(participant, UserRoles.SuperAdmin));
        Assert.Equal([UserRoles.Participant], (await database.Service.UpdateUserRolesAsync(
            participant.Id, admin.Id, [UserRoles.Participant])).Roles);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.Service.UpdateUserRolesAsync(admin.Id, admin.Id, [UserRoles.SuperAdmin]));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            database.Service.UpdateUserRolesAsync(admin.Id, participant.Id, [UserRoles.Participant]));
    }

    [Fact]
    public async Task UpdateUserRolesAsync_InvalidatesOldTokenAndRequiresUpdatedRoleClaims()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var admin = await database.CreateUserAsync("admin@example.test", "Test Admin", UserRoles.SuperAdmin);
        var participant = await database.CreateUserAsync(
            "participant@example.test", "Test Participant", UserRoles.Participant);
        var oldPrincipal = await database.IssuePrincipalAsync(participant);

        Assert.True(await JwtSecurityStampValidator.IsValidAsync(oldPrincipal, database.UserManager));

        await database.Service.UpdateUserRolesAsync(
            participant.Id, admin.Id, [UserRoles.EventOrganiser]);

        Assert.False(await JwtSecurityStampValidator.IsValidAsync(oldPrincipal, database.UserManager));

        var updatedUser = await database.UserManager.FindByIdAsync(participant.Id);
        var updatedPrincipal = await database.IssuePrincipalAsync(updatedUser!);
        var login = await database.CreateAuthService(new RecordingEmailSender()).LoginAsync(new LoginDto
        {
            Email = participant.Email!,
            Password = "PasswordA1!"
        });

        Assert.True(await JwtSecurityStampValidator.IsValidAsync(updatedPrincipal, database.UserManager));
        Assert.Contains(updatedPrincipal.FindAll(ClaimTypes.Role), claim => claim.Value == UserRoles.EventOrganiser);
        Assert.DoesNotContain(updatedPrincipal.FindAll(ClaimTypes.Role), claim => claim.Value == UserRoles.Participant);
        Assert.Equal([UserRoles.EventOrganiser], login.Roles);
    }

    private sealed class RecordingEmailSender : IEmailSender
    {
        public List<SentEmail> Messages { get; } = [];

        public Task SendEmailAsync(
            string recipient,
            string subject,
            string textBody,
            CancellationToken cancellationToken = default)
        {
            Messages.Add(new SentEmail(recipient, subject, textBody));
            return Task.CompletedTask;
        }
    }

    private sealed record SentEmail(string Recipient, string Subject, string TextBody);

    private sealed class FaultInjectingUserManager : UserManager<ApplicationUser>
    {
        private readonly bool _failRoleAssignment;
        private readonly bool _throwOnDelete;
        private readonly bool _failDelete;
        private readonly bool _failRoleVerification;

        public FaultInjectingUserManager(
            IServiceProvider services,
            bool failRoleAssignment = false,
            bool throwOnDelete = false,
            bool failDelete = false,
            bool failRoleVerification = false)
            : base(
                services.GetRequiredService<IUserStore<ApplicationUser>>(),
                services.GetRequiredService<IOptions<IdentityOptions>>(),
                services.GetRequiredService<IPasswordHasher<ApplicationUser>>(),
                services.GetRequiredService<IEnumerable<IUserValidator<ApplicationUser>>>(),
                services.GetRequiredService<IEnumerable<IPasswordValidator<ApplicationUser>>>(),
                services.GetRequiredService<ILookupNormalizer>(),
                services.GetRequiredService<IdentityErrorDescriber>(),
                services,
                services.GetRequiredService<ILogger<UserManager<ApplicationUser>>>())
        {
            _failRoleAssignment = failRoleAssignment;
            _throwOnDelete = throwOnDelete;
            _failDelete = failDelete;
            _failRoleVerification = failRoleVerification;
        }

        public override Task<IdentityResult> AddToRoleAsync(ApplicationUser user, string role)
        {
            return _failRoleAssignment
                ? Task.FromResult(IdentityResult.Failed(new IdentityError
                {
                    Code = "SimulatedRoleFailure",
                    Description = "simulated role assignment failure"
                }))
                : base.AddToRoleAsync(user, role);
        }

        public override Task<IdentityResult> DeleteAsync(ApplicationUser user)
        {
            if (_throwOnDelete)
            {
                throw new InvalidOperationException("simulated cleanup failure");
            }

            return _failDelete
                ? Task.FromResult(IdentityResult.Failed(new IdentityError
                {
                    Code = "SimulatedCleanupFailure",
                    Description = "simulated cleanup failure"
                }))
                : base.DeleteAsync(user);
        }

        public override Task<bool> IsInRoleAsync(ApplicationUser user, string role)
        {
            return _failRoleVerification
                ? Task.FromResult(false)
                : base.IsInRoleAsync(user, role);
        }
    }

    private sealed class UserAdministrationTestDatabase : IAsyncDisposable
    {
        private readonly string _databasePath;
        private readonly ServiceProvider _provider;
        private readonly IServiceScope _scope;

        private UserAdministrationTestDatabase(string databasePath, ServiceProvider provider, IServiceScope scope)
        {
            _databasePath = databasePath;
            _provider = provider;
            _scope = scope;
        }

        public IUserAdministrationService Service =>
            new UserAdministrationService(
                _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
                UserManager,
                _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>());

        public UserManager<ApplicationUser> UserManager =>
            _scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        public IServiceProvider ServiceProvider => _scope.ServiceProvider;

        public RoleManager<IdentityRole> RoleManager =>
            _scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        public ApplicationDbContext Context =>
            _scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        public AuthService CreateAuthService(IEmailSender emailSender)
        {
            var configuration = CreateConfiguration();
            return new AuthService(
                UserManager,
                new JwtTokenGenerator(configuration),
                emailSender,
                configuration);
        }

        public static async Task<UserAdministrationTestDatabase> CreateAsync()
        {
            var databasePath = Path.Combine(Path.GetTempPath(), $"user-admin-tests-{Guid.NewGuid():N}.db");
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite($"Data Source={databasePath};Default Timeout=30"));
            services.AddEventManagementIdentity();

            var provider = services.BuildServiceProvider();
            var scope = provider.CreateScope();
            var database = new UserAdministrationTestDatabase(databasePath, provider, scope);
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Database.MigrateAsync();

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            foreach (var role in UserRoles.All)
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                Assert.True(result.Succeeded);
            }

            return database;
        }

        public async Task<ApplicationUser> CreateUserAsync(string email, string fullName, string role)
        {
            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = fullName,
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            var createResult = await UserManager.CreateAsync(user, "PasswordA1!");
            Assert.True(createResult.Succeeded);
            var roleResult = await UserManager.AddToRoleAsync(user, role);
            Assert.True(roleResult.Succeeded);
            return user;
        }

        public async Task<ClaimsPrincipal> IssuePrincipalAsync(ApplicationUser user)
        {
            var roles = await UserManager.GetRolesAsync(user);
            var (token, _) = new JwtTokenGenerator(CreateConfiguration()).GenerateToken(user, roles);
            var claims = new JwtSecurityTokenHandler()
                .ReadJwtToken(token)
                .Claims
                .Select(claim => claim.Type switch
                {
                    "nameid" => new Claim(ClaimTypes.NameIdentifier, claim.Value),
                    "role" => new Claim(ClaimTypes.Role, claim.Value),
                    _ => claim
                });
            return new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"));
        }

        private static IConfiguration CreateConfiguration() =>
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Jwt:Key"] = "Unit_Test_Secret_Key_At_Least_32_Characters_Long_For_Sha256!",
                    ["Jwt:Issuer"] = "TestIssuer",
                    ["Jwt:Audience"] = "TestAudience",
                    ["FRONTEND_BASE_URL"] = "https://events.example.test"
                })
                .Build();

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await _provider.DisposeAsync();
            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }
        }

    }
}
