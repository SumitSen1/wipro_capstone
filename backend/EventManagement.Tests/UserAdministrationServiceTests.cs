using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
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
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace EventManagement.Tests;

public class UserAdministrationServiceTests
{
    [Fact]
    public async Task RegisterAsync_IgnoresClientSuppliedRolesAndAssignsParticipant()
    {
        await using var database = await UserAdministrationTestDatabase.CreateAsync();
        var dto = JsonSerializer.Deserialize<RegisterDto>(
            """{"fullName":"Public User","email":"public@example.test","password":"PasswordA1!","confirmPassword":"PasswordA1!","role":"SuperAdmin","roles":["SuperAdmin","EventOrganiser"]}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var response = await database.CreateAuthService(new RecordingEmailSender()).RegisterAsync(dto);
        var user = await database.UserManager.FindByEmailAsync(dto.Email);

        Assert.Equal([UserRoles.Participant], response.Roles);
        Assert.Equal([UserRoles.Participant], await database.UserManager.GetRolesAsync(user!));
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

        Assert.IsType<OkObjectResult>(result);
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

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.Service.UpdateUserStatusAsync(admin.Id, participant.Id, isActive: false));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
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
        await Assert.ThrowsAsync<ArgumentException>(() =>
            database.Service.UpdateUserRolesAsync(participant.Id, admin.Id, [UserRoles.SuperAdmin]));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            database.Service.UpdateUserRolesAsync(admin.Id, admin.Id, [UserRoles.Participant]));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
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
            services.AddIdentityCore<ApplicationUser>()
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>()
                .AddDefaultTokenProviders();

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
