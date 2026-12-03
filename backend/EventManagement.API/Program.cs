using System.Data.Common;
using System.Text;
using EventManagement.API.BackgroundServices;
using EventManagement.API.Middleware;
using EventManagement.API.Security;
using EventManagement.Application.Interfaces;
using EventManagement.Application.Services;
using EventManagement.Domain.Entities;
using EventManagement.Infrastructure.Data;
using EventManagement.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
var isDevelopment = builder.Environment.IsDevelopment();

// ==========================================
// 1. Database Configuration (EF Core 10)
// ==========================================
var dbProvider = builder.Configuration["DatabaseProvider"];
if (string.IsNullOrWhiteSpace(dbProvider))
{
    if (!isDevelopment)
    {
        throw new InvalidOperationException("DatabaseProvider must be configured outside Development.");
    }

    dbProvider = "Sqlite";
}

var connectionString = dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase)
    ? builder.Configuration.GetConnectionString("SqlServerConnection")
    : dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase)
        ? builder.Configuration.GetConnectionString("DefaultConnection")
            ?? (isDevelopment ? "Data Source=eventmanagement.db" : null)
        : null;

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        $"A connection string must be configured for database provider '{dbProvider}'.");
}

if (!isDevelopment && dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
{
    var sqlConnectionOptions = new DbConnectionStringBuilder { ConnectionString = connectionString };
    var encryptionEnabled = sqlConnectionOptions.TryGetValue("Encrypt", out var encryptValue)
        && bool.TryParse(encryptValue.ToString(), out var encrypt)
        && encrypt;
    var certificateValidationEnabled = sqlConnectionOptions.TryGetValue(
            "TrustServerCertificate", out var trustServerCertificateValue)
        && bool.TryParse(trustServerCertificateValue.ToString(), out var trustServerCertificate)
        && !trustServerCertificate;

    if (!encryptionEnabled || !certificateValidationEnabled)
    {
        throw new InvalidOperationException(
            "Production SQL Server connections must set Encrypt=True and TrustServerCertificate=False.");
    }
}

if (!isDevelopment)
{
    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts)
        || allowedHosts.Split(';', StringSplitOptions.TrimEntries).Contains("*", StringComparer.Ordinal))
    {
        throw new InvalidOperationException("AllowedHosts must contain explicit production host names.");
    }
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    if (dbProvider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(
            connectionString,
            b => b.MigrationsAssembly("EventManagement.Infrastructure.SqlServerMigrations"));
    }
    else if (dbProvider.Equals("Sqlite", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlite(connectionString, b => b.MigrationsAssembly("EventManagement.Infrastructure"));
    }
    else
    {
        throw new InvalidOperationException($"Unsupported database provider '{dbProvider}'.");
    }
});

// ==========================================
// 2. ASP.NET Core Identity Setup
// ==========================================
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = true;
    options.Password.RequireLowercase = true;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// ==========================================
// 3. JWT Authentication Setup
// ==========================================
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
{
    throw new InvalidOperationException("Jwt:Key must be configured with at least 32 UTF-8 bytes.");
}

var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "EventManagementAPI";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "EventManagementClient";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = !isDevelopment;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var userManager = context.HttpContext.RequestServices
                .GetRequiredService<UserManager<ApplicationUser>>();
            if (!await JwtSecurityStampValidator.IsValidAsync(context.Principal, userManager))
            {
                context.Fail("The authentication token is no longer valid.");
            }
        }
    };
});

// ==========================================
// 4. Application Services & Dependency Injection
// ==========================================
builder.Services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
builder.Services.AddScoped<IEmailSender, SmtpEmailSender>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IAttendanceService, AttendanceService>();
builder.Services.AddScoped<IUserAdministrationService, UserAdministrationService>();
builder.Services.AddScoped<IReportingService, ReportingService>();
builder.Services.AddHostedService<EventReminderBackgroundService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

// ==========================================
// 5. CORS Configuration
// ==========================================
builder.Services.AddCors(options =>
{
    var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
    if (allowedOrigins.Length == 0 && isDevelopment)
    {
        allowedOrigins =
        [
            "http://localhost:5173",
            "http://127.0.0.1:5173",
            "http://localhost:3000"
        ];
    }

    if (allowedOrigins.Length == 0)
    {
        throw new InvalidOperationException("Cors:AllowedOrigins must be configured outside Development.");
    }

    foreach (var origin in allowedOrigins)
    {
        var isValidOrigin = Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && uri.AbsolutePath == "/"
            && string.IsNullOrEmpty(uri.Query)
            && string.IsNullOrEmpty(uri.Fragment)
            && (uri.Scheme == Uri.UriSchemeHttps
                || (isDevelopment && uri.IsLoopback && uri.Scheme == Uri.UriSchemeHttp));
        if (!isValidOrigin)
        {
            throw new InvalidOperationException("Cors:AllowedOrigins must contain valid HTTPS origins.");
        }
    }

    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

var app = builder.Build();

// ==========================================
// 6. Automatic Database Seeding on Startup
// ==========================================
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    var context = services.GetRequiredService<ApplicationDbContext>();
    var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

    logger.LogInformation("Initializing and seeding database...");
    await DbInitializer.SeedAsync(
        context,
        userManager,
        roleManager,
        logger,
        builder.Configuration["BootstrapAdmin:Email"],
        builder.Configuration["BootstrapAdmin:Password"],
        requireActiveSuperAdmin: !isDevelopment,
        applyMigrations: isDevelopment || builder.Configuration.GetValue<bool>("Database:ApplyMigrationsOnStartup"));
    logger.LogInformation("Database seeding completed successfully.");
}

// ==========================================
// 7. HTTP Request Middleware Pipeline
// ==========================================
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseCors("AllowFrontend");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
