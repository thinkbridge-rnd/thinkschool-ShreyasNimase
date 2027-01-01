using QuotesApi.Extensions;

namespace Quotes.Tests.Unit.Extensions;

public class ResilienceOptionsValidatorTests
{
    private readonly ResilienceOptionsValidator _validator = new();

    public static TheoryData<ResilienceOptions, string> InvalidCases => new()
    {
        { new ResilienceOptions { MaxConcurrentRequests = 0 }, "MaxConcurrentRequests" },
        { new ResilienceOptions { QueueLimit = -1 }, "QueueLimit" },
        { new ResilienceOptions { MaxRetryAttempts = 0 }, "MaxRetryAttempts" },
        { new ResilienceOptions { RetryBaseDelay = TimeSpan.Zero }, "RetryBaseDelay" },
        { new ResilienceOptions { FailureRatio = 0 }, "FailureRatio" },
        { new ResilienceOptions { FailureRatio = 1.5 }, "FailureRatio" },
        { new ResilienceOptions { SamplingDuration = TimeSpan.Zero }, "SamplingDuration" },
        { new ResilienceOptions { MinimumThroughput = 1 }, "MinimumThroughput" },
        { new ResilienceOptions { BreakDuration = TimeSpan.Zero }, "BreakDuration" },
        { new ResilienceOptions { AttemptTimeout = TimeSpan.Zero }, "AttemptTimeout must be positive" },
        { new ResilienceOptions { AttemptTimeout = TimeSpan.FromSeconds(10) }, "less than TotalTimeout" },
    };

    [Fact]
    public void Validate_Defaults_Succeeds()
    {
        // Arrange
        var options = new ResilienceOptions();

        // Act
        var result = _validator.Validate(null, options);

        // Assert
        result.Succeeded.Should().BeTrue();
    }

    [Theory]
    [MemberData(nameof(InvalidCases))]
    public void Validate_InvalidSetting_FailsNamingThatSetting(ResilienceOptions options, string expectedFragment)
    {
        // Act
        var result = _validator.Validate(null, options);

        // Assert
        result.Failed.Should().BeTrue();
        result.Failures.Should().ContainSingle().Which.Should().Contain(expectedFragment);
    }

    [Fact]
    public void Validate_SeveralInvalidSettings_ReportsEveryFailure()
    {
        // Arrange
        var options = new ResilienceOptions { MaxRetryAttempts = 0, MinimumThroughput = 0 };

        // Act
        var result = _validator.Validate(null, options);

        // Assert
        result.Failures.Should().HaveCount(2);
    }
}
