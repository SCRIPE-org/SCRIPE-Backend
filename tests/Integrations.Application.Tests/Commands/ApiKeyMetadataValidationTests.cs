using Integrations.Application.Commands;

namespace Integrations.Application.Tests.Commands;

public sealed class ApiKeyMetadataValidationTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData(1, true)]
    [InlineData(30, true)]
    [InlineData(90, true)]
    [InlineData(365, true)]
    [InlineData(366, true)]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(int.MinValue, false)]
    [InlineData(int.MaxValue, false)]
    public void CreationExpiryAllowsOnlyOmissionOrFutureDates(int? days, bool valid)
    {
        var command = new CreateApiKeyCommand(Guid.NewGuid(), "Test", "apikeys.view", days);

        var result = new CreateApiKeyCommandValidator().Validate(command);

        result.IsValid.Should().Be(valid);
        if (!valid)
            result.Errors.Single().PropertyName.Should().Be(nameof(CreateApiKeyCommand.ExpiryDays));
    }

    [Theory]
    [InlineData(100, 500, null)]
    [InlineData(101, 500, nameof(CreateApiKeyCommand.Name))]
    [InlineData(100, 501, nameof(CreateApiKeyCommand.Description))]
    [InlineData(100, null, null)]
    public void CreateRespectsStoredMetadataLengths(
        int nameLength,
        int? descriptionLength,
        string? invalidField
    )
    {
        var command = new CreateApiKeyCommand(
            TenantId: Guid.NewGuid(),
            Name: new string('n', nameLength),
            Scopes: "apikeys.view",
            ExpiryDays: null,
            Description: descriptionLength is int size ? new string('d', size) : null
        );

        var result = new CreateApiKeyCommandValidator().Validate(command);

        if (invalidField is null)
            result.Errors.Should().BeEmpty();
        else
        {
            result.Errors.Should().ContainSingle();
            result.Errors.Single().PropertyName.Should().Be(invalidField);
        }
    }

    [Theory]
    [InlineData(100, 500, null)]
    [InlineData(101, null, nameof(UpdateApiKeyCommand.Name))]
    [InlineData(null, 501, nameof(UpdateApiKeyCommand.Description))]
    [InlineData(null, null, null)]
    public void UpdateRespectsStoredMetadataLengthsAndOmittedFields(
        int? nameLength,
        int? descriptionLength,
        string? invalidField
    )
    {
        var command = new UpdateApiKeyCommand(
            KeyId: "encoded-id",
            TenantId: Guid.NewGuid(),
            Name: nameLength is int length ? new string('n', length) : null,
            Description: descriptionLength is int size ? new string('d', size) : null,
            Scopes: null,
            RateLimitPerMinute: null,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: null,
            ChangedByUserId: "operator-id",
            ChangedByUserName: "Operator"
        );

        var result = new UpdateApiKeyCommandValidator().Validate(command);

        if (invalidField is null)
            result.Errors.Should().BeEmpty();
        else
        {
            result.Errors.Should().ContainSingle();
            result.Errors.Single().PropertyName.Should().Be(invalidField);
        }
    }
}
