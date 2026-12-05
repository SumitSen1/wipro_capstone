using EventManagement.Domain.Entities;
using EventManagement.API.Identity;
using EventManagement.Infrastructure.Data;
using EventManagement.PasswordResetTool;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;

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
var email = builder.Configuration["BootstrapAdmin:Email"];
var configuredPassword = builder.Configuration["BootstrapAdmin:Password"];

if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(configuredPassword))
{
    throw new InvalidOperationException(
        "BootstrapAdmin__Email and BootstrapAdmin__Password must be set in the process environment.");
}

var configuredPasswordMatches = await BootstrapAdminPasswordReset.VerifyConfiguredPasswordAsync(
    userManager,
    email,
    configuredPassword);
if (configuredPasswordMatches)
{
    Console.WriteLine(
        "The configured bootstrap password already matches the active SuperAdmin account. No changes were made.");
    return;
}

Console.WriteLine("The configured bootstrap password does not match the stored password.");
Console.Write("Type the exact account email to confirm the one-time reset: ");
if (!string.Equals(Console.ReadLine()?.Trim(), email, StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("Email confirmation did not match; no password was changed.");
}

await BootstrapAdminPasswordReset.ResetAsync(userManager, email, configuredPassword);
Console.WriteLine("Password reset succeeded. The account is active, remains SuperAdmin, and the new password was verified.");
