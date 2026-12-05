using System.Text;
using System.Data.Common;
using EventManagement.API.Identity;
using EventManagement.SuperAdminInteractiveProvisioningTool;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Data;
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
        throw new ProvisioningFailureException(
            "This utility only supports the configured SQLite database.");
    }

    var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new ProvisioningFailureException(
            "ConnectionStrings__DefaultConnection is required in the process environment.");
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
    if (!await InteractiveSuperAdminProvisioner.CanProvisionAsync(
            userManager, roleManager, userName, email, fullName))
    {
        Console.WriteLine("The requested username or email already exists. No changes were made.");
        return;
    }

    var password = ReadPassword("Enter the account password (input is hidden): ");
    var confirmation = ReadPassword("Confirm the password (input is hidden): ");
    if (!string.Equals(password, confirmation, StringComparison.Ordinal))
    {
        throw new ProvisioningFailureException("The password entries did not match; no account was created.");
    }

    if (!await InteractiveSuperAdminProvisioner.CreateAsync(
            userManager, roleManager, userName, email, fullName, password))
    {
        Console.WriteLine("The requested username or email already exists. No changes were made.");
        return;
    }

    Console.WriteLine("The active, email-confirmed SuperAdmin account was created and verified.");
}
catch (ProvisioningFailureException exception)
{
    Console.Error.WriteLine(exception.Message);
    Environment.ExitCode = 1;
}
catch (InvalidOperationException exception)
{
    Console.Error.WriteLine($"Provisioning failed: {exception.Message}");
    Environment.ExitCode = 1;
}
catch (DbException)
{
    Console.Error.WriteLine("Database access failed. No password or secret was displayed.");
    Environment.ExitCode = 1;
}

static string ReadPassword(string prompt)
{
    Console.Write(prompt);
    var password = new StringBuilder();
    while (true)
    {
        var key = Console.ReadKey(intercept: true);
        if (key.Key == ConsoleKey.Enter)
        {
            Console.WriteLine();
            return password.ToString();
        }

        if (key.Key == ConsoleKey.Backspace)
        {
            if (password.Length > 0)
            {
                password.Length--;
            }

            continue;
        }

        if (!char.IsControl(key.KeyChar))
        {
            password.Append(key.KeyChar);
        }
    }
}

static string ReadRequiredInput(string prompt)
{
    Console.Write(prompt);
    var value = Console.ReadLine();
    return string.IsNullOrWhiteSpace(value)
        ? throw new ProvisioningFailureException("All account details are required.")
        : value.Trim();
}
