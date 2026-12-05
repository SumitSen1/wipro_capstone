using System.Data.Common;
using EventManagement.API.Identity;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Data;
using EventManagement.SuperAdminPasswordRotationTool;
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
    Console.Write("Email address of the existing SuperAdmin: ");
    var email = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(email))
    {
        throw new InvalidOperationException("An email address is required.");
    }

    var result = await SuperAdminPasswordRotator.RotateAsync(userManager, email);

    Console.WriteLine(
        $"Password rotation succeeded for {result.Email}.\nNew password (shown once): {result.Password}");
}
catch (InvalidOperationException exception)
{
    Console.Error.WriteLine($"Password rotation failed: {exception.Message}");
    Environment.ExitCode = 1;
}
catch (DbException)
{
    Console.Error.WriteLine("Database access failed. No password was displayed.");
    Environment.ExitCode = 1;
}
