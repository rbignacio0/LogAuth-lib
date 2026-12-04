using System.ComponentModel.DataAnnotations;
using LogAuth.Client.Data;
using Xunit;

namespace LogAuth.Client.Tests;

public class AuthDatabaseLoggingOptionsTests
{
    [Fact]
    public void RetentionDays_RejectsValuesBelowThirtyDays()
    {
        var options = new AuthDatabaseLoggingOptions { RetentionDays = 29 };
        var validationResults = new List<ValidationResult>();

        var isValid = Validator.TryValidateObject(
            options,
            new ValidationContext(options),
            validationResults,
            validateAllProperties: true);

        Assert.False(isValid);
        Assert.Contains(validationResults, result => result.MemberNames.Contains(nameof(options.RetentionDays)));
    }

    [Fact]
    public void RetentionDays_AcceptsThirtyDays()
    {
        var options = new AuthDatabaseLoggingOptions { RetentionDays = 30 };

        var isValid = Validator.TryValidateObject(
            options,
            new ValidationContext(options),
            new List<ValidationResult>(),
            validateAllProperties: true);

        Assert.True(isValid);
    }
}
