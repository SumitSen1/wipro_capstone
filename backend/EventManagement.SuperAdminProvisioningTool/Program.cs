using System.Data.Common;
using EventManagement.API.Identity;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Data;
using EventManagement.SuperAdminProvisioningTool;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

try
{
    var builder = Host.CreateApplicationBuilder(args);
    builder.Configuration.Sources.Clear();
    builder.Configuration.AddEnvironmentVariables();

    if (!string.Equals(
            builder.Configuration["DatabaseProvider"],
            "Sqlite",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException("This utility only supports the configured SQLite database.");
    }

    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "ConnectionStrings__DefaultConnection must be set in the process environment.");
    }

    builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(connectionString));
    builder.Services.AddEventManagementIdentity();

    using var host = builder.Build();
    using var scope = host.Services.CreateScope();
    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    var email = ReadRequiredInput("Email address: ");
    var userName = ReadRequiredInput("Username: ");
    var fullName = ReadRequiredInput("Full name: ");
    var result = await SuperAdminProvisioner.CreateAsync(userManager, roleManager, userName, email, fullName);

    if (result == null)
    {
        Console.WriteLine("An account with the requested email or username already exists. No changes were made.");
        return;
    }

    Console.WriteLine(
        $"Created and verified an active SuperAdmin account for {result.Email}.\nGenerated password (shown once): {result.Password}");
}
catch (InvalidOperationException exception)
{
    Console.Error.WriteLine($"Provisioning failed: {exception.Message}");
    Environment.ExitCode = 1;
}
catch (DbException)
{
    Console.Error.WriteLine("Database access failed. No generated password was displayed.");
    Environment.ExitCode = 1;
}

static string ReadRequiredInput(string prompt)
{
    Console.Write(prompt);
    var value = Console.ReadLine();
    return string.IsNullOrWhiteSpace(value)
        ? throw new InvalidOperationException("All account details are required.")
        : value.Trim();
}
