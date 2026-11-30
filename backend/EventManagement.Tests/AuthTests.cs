using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using EventManagement.Application.DTOs.Auth;
using EventManagement.Application.Services;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace EventManagement.Tests;

public class AuthTests
{
    [Fact]
    public void UserRoles_ContainsRequiredRoles()
    {
        // Assert
        Assert.Contains(UserRoles.SuperAdmin, UserRoles.All);
        Assert.Contains(UserRoles.EventOrganiser, UserRoles.All);
        Assert.Contains(UserRoles.Participant, UserRoles.All);
        Assert.Equal(3, UserRoles.All.Count);
    }

    [Fact]
    public void JwtTokenGenerator_GeneratesValidToken_WithExpectedClaims()
    {
        // Arrange
        var inMemorySettings = new Dictionary<string, string?>
        {
            {"Jwt:Key", "Unit_Test_Secret_Key_At_Least_32_Characters_Long_For_Sha256!"},
            {"Jwt:Issuer", "TestIssuer"},
            {"Jwt:Audience", "TestAudience"},
            {"Jwt:DurationInMinutes", "60"}
        };

        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(inMemorySettings)
            .Build();

        var generator = new JwtTokenGenerator(configuration);

        var testUser = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            Email = "tester@xyzevents.com",
            FullName = "Unit Tester"
        };
        var testRoles = new List<string> { UserRoles.Participant };

        // Act
        var (token, expiresAt) = generator.GenerateToken(testUser, testRoles);

        // Assert
        Assert.NotNull(token);
        Assert.NotEmpty(token);
        Assert.True(expiresAt > DateTime.UtcNow);

        // Read and validate decoded token claims
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        Assert.Equal("TestIssuer", jwtToken.Issuer);
        Assert.Contains("TestAudience", jwtToken.Audiences);

        var emailClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == "email" || c.Type == ClaimTypes.Email);
        Assert.NotNull(emailClaim);
        Assert.Equal(testUser.Email, emailClaim.Value);

        var roleClaim = jwtToken.Claims.FirstOrDefault(c => c.Type == "role" || c.Type == ClaimTypes.Role);
        Assert.NotNull(roleClaim);
        Assert.Equal(UserRoles.Participant, roleClaim.Value);
    }

    [Fact]
    public void RegisterDto_ValidationFails_WhenPasswordsDoNotMatch()
    {
        // Arrange
        var dto = new RegisterDto
        {
            FullName = "Alice Johnson",
            Email = "alice@example.com",
            Password = "Password@123",
            ConfirmPassword = "DifferentPassword@123"
        };

        var context = new ValidationContext(dto);
        var results = new List<ValidationResult>();

        // Act
        var isValid = Validator.TryValidateObject(dto, context, results, true);

        // Assert
        Assert.False(isValid);
        Assert.Contains(results, r => r.ErrorMessage != null && r.ErrorMessage.Contains("do not match"));
    }

    [Fact]
    public void RegisterDto_ValidationFails_WhenEmailIsInvalid()
    {
        // Arrange
        var dto = new RegisterDto
        {
            FullName = "Bob Smith",
            Email = "not-an-email",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var context = new ValidationContext(dto);
        var results = new List<ValidationResult>();

        // Act
        var isValid = Validator.TryValidateObject(dto, context, results, true);

        // Assert
        Assert.False(isValid);
        Assert.Contains(results, r => r.ErrorMessage != null && r.ErrorMessage.Contains("email"));
    }

    [Fact]
    public void RegisterDto_ValidationPasses_WithValidData()
    {
        // Arrange
        var dto = new RegisterDto
        {
            FullName = "Charlie Brown",
            Email = "charlie@example.com",
            Password = "Password@123",
            ConfirmPassword = "Password@123"
        };

        var context = new ValidationContext(dto);
        var results = new List<ValidationResult>();

        // Act
        var isValid = Validator.TryValidateObject(dto, context, results, true);

        // Assert
        Assert.True(isValid);
        Assert.Empty(results);
    }
}
