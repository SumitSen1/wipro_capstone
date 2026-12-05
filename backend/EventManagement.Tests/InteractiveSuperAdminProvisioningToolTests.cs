using System.Security.Cryptography;
using EventManagement.API.Identity;
using EventManagement.SuperAdminInteractiveProvisioningTool;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EventManagement.Tests;

public class InteractiveSuperAdminProvisioningToolTests
{
    private const string UserName = "new-admin";
    private const string Email = "new-admin@example.test";
    private const string FullName = "New Admin";

    [Fact]
    public async Task CreateAsync_StopsWhenEmailAlreadyExistsWithoutModifyingAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var existingUser = await database.CreateUserAsync(
            "existing@example.test",
            Email,
            "Existing User",
            UserRoles.Participant);
        var originalHash = existingUser.PasswordHash;

        var created = await InteractiveSuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            UserName,
            Email,
            FullName,
            string.Empty);

        Assert.False(created);
        var unchangedUser = await database.UserManager.FindByEmailAsync(Email);
        Assert.NotNull(unchangedUser);
        Assert.Equal(existingUser.Id, unchangedUser.Id);
        Assert.Equal(originalHash, unchangedUser.PasswordHash);
        Assert.Equal("Existing User", unchangedUser.FullName);
        Assert.True(await database.UserManager.IsInRoleAsync(unchangedUser, UserRoles.Participant));
        Assert.False(await database.UserManager.IsInRoleAsync(unchangedUser, UserRoles.SuperAdmin));
    }

    [Fact]
    public async Task CreateAsync_StopsWhenUsernameAlreadyExistsWithoutModifyingAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var existingUser = await database.CreateUserAsync(
            UserName,
            "existing@example.test",
            "Existing User",
            UserRoles.Participant);
        var originalHash = existingUser.PasswordHash;

        var created = await InteractiveSuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            UserName,
            Email,
            FullName,
            string.Empty);

        Assert.False(created);
        var unchangedUser = await database.UserManager.FindByIdAsync(existingUser.Id);
        Assert.NotNull(unchangedUser);
        Assert.Equal(originalHash, unchangedUser.PasswordHash);
        Assert.Equal("existing@example.test", unchangedUser.Email);
        Assert.True(await database.UserManager.IsInRoleAsync(unchangedUser, UserRoles.Participant));
        Assert.Null(await database.UserManager.FindByEmailAsync(Email));
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidPasswordWithoutCreatingAccount()
    {
        await using var database = await TestDatabase.CreateAsync();
        var exception = await Assert.ThrowsAsync<ProvisioningFailureException>(() =>
            InteractiveSuperAdminProvisioner.CreateAsync(
                database.UserManager,
                database.RoleManager,
                UserName,
                Email,
                FullName,
                string.Empty));

        Assert.Contains("does not meet", exception.Message, StringComparison.Ordinal);
        Assert.Null(await database.UserManager.FindByEmailAsync(Email));
        Assert.Null(await database.UserManager.FindByNameAsync(UserName));
    }

    [Fact]
    public async Task CreateAsync_CreatesRequestedAccountWithConfiguredIdentityPasswordPolicyAndSuperAdminRole()
    {
        await using var database = await TestDatabase.CreateAsync();
        var password = CreateTestPassword(database.UserManager.Options.Password);

        var created = await InteractiveSuperAdminProvisioner.CreateAsync(
            database.UserManager,
            database.RoleManager,
            UserName,
            Email,
            FullName,
            password);

        Assert.True(created);
        var user = await database.UserManager.FindByEmailAsync(Email);
        Assert.NotNull(user);
        Assert.Equal(UserName, user.UserName);
        Assert.Equal(Email, user.Email);
        Assert.Equal(FullName, user.FullName);
        Assert.True(user.IsActive);
        Assert.True(user.EmailConfirmed);
        Assert.True(await database.UserManager.IsInRoleAsync(user, UserRoles.SuperAdmin));
        Assert.True(await database.UserManager.CheckPasswordAsync(user, password));
    }

    [Fact]
    public async Task CreateAsync_CleansUpNewAccountWhenRoleAssignmentFails()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = new FaultInjectingUserManager(
            database.ServiceProvider,
            failRoleAssignment: true);

        var exception = await Assert.ThrowsAsync<ProvisioningFailureException>(() =>
            InteractiveSuperAdminProvisioner.CreateAsync(
                userManager,
                database.RoleManager,
                UserName,
                Email,
                FullName,
                CreateTestPassword(database.UserManager.Options.Password)));

        Assert.Contains("Role assignment failed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("account was removed", exception.Message, StringComparison.Ordinal);
        Assert.Null(await database.UserManager.FindByEmailAsync(Email));
    }

    [Fact]
    public async Task CreateAsync_ReportsRoleAndCleanupFailuresWithoutLeakingPassword()
    {
        await using var database = await TestDatabase.CreateAsync();
        var password = CreateTestPassword(database.UserManager.Options.Password);
        var userManager = new FaultInjectingUserManager(
            database.ServiceProvider,
            failRoleAssignment: true,
            failDelete: true);

        var exception = await Assert.ThrowsAsync<ProvisioningFailureException>(() =>
            InteractiveSuperAdminProvisioner.CreateAsync(
                userManager,
                database.RoleManager,
                UserName,
                Email,
                FullName,
                password));

        Assert.Contains("Role assignment failed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Cleanup failed", exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(password, exception.ToString(), StringComparison.Ordinal);
        Assert.NotNull(await database.UserManager.FindByEmailAsync(Email));
    }

    [Fact]
    public async Task CreateAsync_CleansUpNewAccountWhenVerificationFails()
    {
        await using var database = await TestDatabase.CreateAsync();
        var userManager = new FaultInjectingUserManager(
            database.ServiceProvider,
            failRoleVerification: true);

        var exception = await Assert.ThrowsAsync<ProvisioningFailureException>(() =>
            InteractiveSuperAdminProvisioner.CreateAsync(
                userManager,
                database.RoleManager,
                UserName,
                Email,
                FullName,
                CreateTestPassword(database.UserManager.Options.Password)));

        Assert.Contains("Account verification failed", exception.Message, StringComparison.Ordinal);
        Assert.Contains("account was removed", exception.Message, StringComparison.Ordinal);
        Assert.Null(await database.UserManager.FindByEmailAsync(Email));
    }

    private static string CreateTestPassword(PasswordOptions options)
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
        var characters = requiredSets
            .Select(set => set[RandomNumberGenerator.GetInt32(set.Length)])
            .ToList();
        while (characters.Distinct().Count() < options.RequiredUniqueChars)
        {
            var candidate = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
            if (!characters.Contains(candidate))
            {
                characters.Add(candidate);
            }
        }

        while (characters.Count < Math.Max(options.RequiredLength, requiredSets.Count))
        {
            characters.Add(alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)]);
        }

        for (var index = characters.Count - 1; index > 0; index--)
        {
            var otherIndex = RandomNumberGenerator.GetInt32(index + 1);
            (characters[index], characters[otherIndex]) = (characters[otherIndex], characters[index]);
        }

        return new string(characters.ToArray());
    }

    private sealed class FaultInjectingUserManager : UserManager<ApplicationUser>
    {
        private readonly bool _failRoleAssignment;
        private readonly bool _failDelete;
        private readonly bool _failRoleVerification;

        public FaultInjectingUserManager(
            IServiceProvider services,
            bool failRoleAssignment = false,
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
            _failDelete = failDelete;
            _failRoleVerification = failRoleVerification;
        }

        public override Task<IdentityResult> AddToRoleAsync(ApplicationUser user, string role)
        {
            return _failRoleAssignment
                ? Task.FromResult(IdentityResult.Failed(new IdentityError()))
                : base.AddToRoleAsync(user, role);
        }

        public override Task<IdentityResult> DeleteAsync(ApplicationUser user)
        {
            return _failDelete
                ? Task.FromResult(IdentityResult.Failed(new IdentityError()))
                : base.DeleteAsync(user);
        }

        public override Task<bool> IsInRoleAsync(ApplicationUser user, string role)
        {
            return _failRoleVerification
                ? Task.FromResult(false)
                : base.IsInRoleAsync(user, role);
        }
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly ServiceProvider _serviceProvider;
        private readonly IServiceScope _scope;

        private TestDatabase(
            SqliteConnection connection,
            ServiceProvider serviceProvider,
            IServiceScope scope)
        {
            _connection = connection;
            _serviceProvider = serviceProvider;
            _scope = scope;
        }

        public IServiceProvider ServiceProvider => _scope.ServiceProvider;

        public UserManager<ApplicationUser> UserManager =>
            ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        public RoleManager<IdentityRole> RoleManager =>
            ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        public static async Task<TestDatabase> CreateAsync()
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            await connection.OpenAsync();
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDataProtection();
            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connection));
            services.AddEventManagementIdentity();

            var provider = services.BuildServiceProvider();
            var scope = provider.CreateScope();
            var database = new TestDatabase(connection, provider, scope);
            await scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>()
                .Database.MigrateAsync();

            foreach (var roleName in UserRoles.All)
            {
                var result = await database.RoleManager.CreateAsync(new IdentityRole(roleName));
                Assert.True(result.Succeeded);
            }

            return database;
        }

        public async Task<ApplicationUser> CreateUserAsync(
            string userName,
            string email,
            string fullName,
            string role)
        {
            var user = new ApplicationUser
            {
                UserName = userName,
                Email = email,
                FullName = fullName,
                IsActive = true,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };
            var createResult = await UserManager.CreateAsync(
                user,
                CreateTestPassword(UserManager.Options.Password));
            Assert.True(createResult.Succeeded);
            var roleResult = await UserManager.AddToRoleAsync(user, role);
            Assert.True(roleResult.Succeeded);
            return user;
        }

        public async ValueTask DisposeAsync()
        {
            _scope.Dispose();
            await _serviceProvider.DisposeAsync();
            await _connection.DisposeAsync();
        }
    }
}
