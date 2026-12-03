using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(
        ApplicationDbContext context, 
        UserManager<ApplicationUser> userManager, 
        RoleManager<IdentityRole> roleManager,
        ILogger logger,
        string? bootstrapAdminEmail,
        string? bootstrapAdminPassword,
        bool requireActiveSuperAdmin,
        bool applyMigrations = true)
    {
        try
        {
            if (applyMigrations && (context.Database.IsSqlite() || context.Database.IsSqlServer()))
            {
                await context.Database.MigrateAsync();
            }
            else if (!applyMigrations)
            {
                logger.LogInformation("Skipping EF Core migrations at startup.");
            }

            // 1. Seed Roles
            foreach (var role in UserRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    var createResult = await roleManager.CreateAsync(new IdentityRole(role));
                    if (!createResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            string.Join("; ", createResult.Errors.Select(error => error.Description)));
                    }

                    logger.LogInformation("Seeded role: {Role}", role);
                }
            }

            var hasBootstrapEmail = !string.IsNullOrWhiteSpace(bootstrapAdminEmail);
            var hasBootstrapPassword = !string.IsNullOrWhiteSpace(bootstrapAdminPassword);
            if (hasBootstrapEmail != hasBootstrapPassword)
            {
                throw new InvalidOperationException(
                    "BootstrapAdmin:Email and BootstrapAdmin:Password must be configured together.");
            }

            if (hasBootstrapEmail)
            {
                var bootstrapAdmin = await userManager.FindByEmailAsync(bootstrapAdminEmail!);
                if (bootstrapAdmin == null)
                {
                    bootstrapAdmin = new ApplicationUser
                    {
                        UserName = bootstrapAdminEmail,
                        Email = bootstrapAdminEmail,
                        FullName = "System Super Admin",
                        EmailConfirmed = true,
                        IsActive = true,
                        CreatedAt = DateTime.UtcNow
                    };

                    var createResult = await userManager.CreateAsync(bootstrapAdmin, bootstrapAdminPassword!);
                    if (!createResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            string.Join("; ", createResult.Errors.Select(error => error.Description)));
                    }

                    var roleResult = await userManager.AddToRoleAsync(bootstrapAdmin, UserRoles.SuperAdmin);
                    if (!roleResult.Succeeded)
                    {
                        throw new InvalidOperationException(
                            string.Join("; ", roleResult.Errors.Select(error => error.Description)));
                    }

                    logger.LogInformation("Created bootstrap Super Admin account.");
                }
            }

            var activeSuperAdmins = await userManager.GetUsersInRoleAsync(UserRoles.SuperAdmin);
            if (requireActiveSuperAdmin && !activeSuperAdmins.Any(user => user.IsActive))
            {
                throw new InvalidOperationException(
                    "No active Super Admin exists; configure bootstrap credentials or provision one before startup.");
            }

            // 5. Seed Event Categories
            if (!await context.Categories.AnyAsync())
            {
                var categories = new List<Category>
                {
                    new() { Name = "Technical Conferences", Description = "Major developer summits, cloud architecture conferences, and annual tech gatherings." },
                    new() { Name = "Workshops", Description = "Hands-on coding, architecture deep dives, and expert-led technical masterclasses." },
                    new() { Name = "Webinars", Description = "Online interactive sessions, panel discussions, and global virtual summits." },
                    new() { Name = "Hackathons", Description = "24-48 hour coding challenges, hackathons, and generative AI prototype competitions." },
                    new() { Name = "Internal Training", Description = "Corporate professional upskilling, certifications, and onboarding modules." },
                    new() { Name = "Cultural Events", Description = "Company celebrations, employee recognition events, and festive gatherings." }
                };

                await context.Categories.AddRangeAsync(categories);
                await context.SaveChangesAsync();
                logger.LogInformation("Seeded default event categories.");
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An error occurred while seeding the database.");
            throw;
        }
    }
}
