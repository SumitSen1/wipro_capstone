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
        ILogger logger)
    {
        try
        {
            // Ensure database is created and up to date
            if (context.Database.IsSqlite() || context.Database.IsSqlServer())
            {
                await context.Database.MigrateAsync();
            }

            // 1. Seed Roles
            foreach (var role in UserRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                    logger.LogInformation("Seeded role: {Role}", role);
                }
            }

            // 2. Seed Default Super Admin
            const string adminEmail = "admin@xyzevents.com";
            var existingAdmin = await userManager.FindByEmailAsync(adminEmail);
            if (existingAdmin == null)
            {
                var adminUser = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "System Super Admin",
                    EmailConfirmed = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                var result = await userManager.CreateAsync(adminUser, "Admin@123456");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, UserRoles.SuperAdmin);
                    logger.LogInformation("Seeded default Super Admin: {Email}", adminEmail);
                }
                else
                {
                    logger.LogError("Failed to seed Super Admin: {Errors}", string.Join(", ", result.Errors.Select(e => e.Description)));
                }
            }

            // 3. Seed Default Event Organiser
            const string organiserEmail = "organiser@xyzevents.com";
            var existingOrganiser = await userManager.FindByEmailAsync(organiserEmail);
            if (existingOrganiser == null)
            {
                var organiserUser = new ApplicationUser
                {
                    UserName = organiserEmail,
                    Email = organiserEmail,
                    FullName = "Sarah Jenkins (Event Lead)",
                    EmailConfirmed = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                var result = await userManager.CreateAsync(organiserUser, "Organiser@123456");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(organiserUser, UserRoles.EventOrganiser);
                    logger.LogInformation("Seeded default Event Organiser: {Email}", organiserEmail);
                }
            }

            // 4. Seed Default Participant
            const string participantEmail = "participant@xyzevents.com";
            var existingParticipant = await userManager.FindByEmailAsync(participantEmail);
            if (existingParticipant == null)
            {
                var participantUser = new ApplicationUser
                {
                    UserName = participantEmail,
                    Email = participantEmail,
                    FullName = "Alex Mercer",
                    EmailConfirmed = true,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                var result = await userManager.CreateAsync(participantUser, "User@123456");
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(participantUser, UserRoles.Participant);
                    logger.LogInformation("Seeded default Participant: {Email}", participantEmail);
                }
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
