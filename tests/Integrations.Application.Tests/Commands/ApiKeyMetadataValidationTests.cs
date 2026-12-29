using Integrations.Application.Commands;

namespace Integrations.Application.Tests.Commands;

public sealed class ApiKeyMetadataValidationTests
{
    [Theory]
    [InlineData(null, null, null)]
    [InlineData(0, 0, null)]
    [InlineData(int.MaxValue, int.MaxValue, null)]
    [InlineData(-1, null, nameof(CreateApiKeyCommand.RateLimitPerMinute))]
    [InlineData(null, -1, nameof(CreateApiKeyCommand.MonthlyQuota))]
    public void CreateAndEditRespectTheSameUsageLimits(int? rate, int? quota, string? invalidField)
    {
        var create = new CreateApiKeyCommand(
            Guid.NewGuid(),
            "Test",
            "apikeys.view",
            ExpiryDays: null,
            RateLimitPerMinute: rate,
            MonthlyQuota: quota
        );
        var update = EditLimits() with { RateLimitPerMinute = rate, MonthlyQuota = quota };

        var creation = new CreateApiKeyCommandValidator().Validate(create);
        var edit = new UpdateApiKeyCommandValidator().Validate(update);

        foreach (var result in new[] { creation, edit })
        {
            if (invalidField is not null)
                result.Errors.Single().PropertyName.Should().Be(invalidField);
            result.IsValid.Should().Be(invalidField is null);
        }
    }

    [Theory]
    [InlineData(1, 0, 0, null)]
    [InlineData(28, 100, 150, null)]
    [InlineData(0, null, null, nameof(UpdateApiKeyCommand.QuotaResetDay))]
    [InlineData(29, null, null, nameof(UpdateApiKeyCommand.QuotaResetDay))]
    [InlineData(null, -1, null, nameof(UpdateApiKeyCommand.AlertThresholdPercent))]
    [InlineData(null, 101, null, nameof(UpdateApiKeyCommand.AlertThresholdPercent))]
    [InlineData(null, null, -1, nameof(UpdateApiKeyCommand.BurstAllowancePercent))]
    public void InvalidSettingsAreRejectedInsteadOfSilentlyAdjusted(
        int? resetDay,
        int? alert,
        int? burst,
        string? invalidField
    )
    {
        var command = EditLimits() with
        {
            QuotaResetDay = resetDay,
            AlertThresholdPercent = alert,
            BurstAllowancePercent = burst,
        };

        var result = new UpdateApiKeyCommandValidator().Validate(command);

        result.IsValid.Should().Be(invalidField is null);
        if (invalidField is not null)
            result.Errors.Single().PropertyName.Should().Be(invalidField);
    }

    private static UpdateApiKeyCommand EditLimits() =>
        new(
            KeyId: "encoded-id",
            TenantId: Guid.NewGuid(),
            Name: null,
            Description: null,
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

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("192.0.2.1, 2001:DB8::1, 192.0.2.0/24", true)]
    [InlineData("0.0.0.0/0,192.0.2.1/32,::/0,::1/128", true)]
    [InlineData("::ffff:192.0.2.1,2001:db8::1/48", true)]
    [InlineData("192.0.2.1, 192.0.2.1", false)]
    [InlineData("192.0.2.1,,::1", false)]
    [InlineData(",::1", false)]
    [InlineData("192.0.2.1,", false)]
    [InlineData("192.0.2.1,invalid", false)]
    [InlineData("127.1", false)]
    [InlineData("2130706433", false)]
    [InlineData("010.0.0.1", false)]
    [InlineData("192.0.2.256", false)]
    [InlineData("192.0.2.1:443", false)]
    [InlineData("2001:::1", false)]
    [InlineData("fe80::1%4", false)]
    [InlineData("[::1]", false)]
    [InlineData("192.0.2.0/33", false)]
    [InlineData("192.0.2.0/-1", false)]
    [InlineData("192.0.2.0/+1", false)]
    [InlineData("192.0.2.0/01", false)]
    [InlineData("192.0.2.1/24/8", false)]
    [InlineData("::1/", false)]
    [InlineData("::/129", false)]
    [InlineData("::/NaN", false)]
    [InlineData("2001:db8::/64.5", false)]
    [InlineData("2001:db8::/2147483648", false)]
    public void CreationAndUpdateValidateAllSubmittedAddresses(string? value, bool valid)
    {
        CheckAddressList(value, valid);
    }

    [Fact]
    public void BothWritesCountSeparatorsInTheAddressLimit()
    {
        var exact = string.Join(",", Enumerable.Range(1, 20).Select(i => $"10.0.0.{i + 80}"));
        exact.Length.Should().Be(200);
        CheckAddressList(exact, true);
        CheckAddressList(exact + " ", false);
    }

    private static void CheckAddressList(string? value, bool valid)
    {
        var tenant = Guid.NewGuid();
        var create = new CreateApiKeyCommand(
            tenant,
            "Test",
            "apikeys.view",
            ExpiryDays: null,
            IpWhitelist: value
        );
        var update = new UpdateApiKeyCommand(
            KeyId: "encoded-id",
            TenantId: tenant,
            Name: null,
            Description: null,
            Scopes: null,
            RateLimitPerMinute: null,
            BurstAllowancePercent: null,
            MonthlyQuota: null,
            QuotaResetDay: null,
            AlertThresholdPercent: null,
            IpWhitelist: value,
            ChangedByUserId: "operator-id",
            ChangedByUserName: "Operator"
        );

        var creation = new CreateApiKeyCommandValidator().Validate(create);
        var edit = new UpdateApiKeyCommandValidator().Validate(update);
        foreach (var result in new[] { creation, edit })
        {
            result.IsValid.Should().Be(valid);
            if (valid)
                continue;

            var failure = result.Errors.Single();
            failure.PropertyName.Should().Be(nameof(CreateApiKeyCommand.IpWhitelist));
            failure.ErrorMessage.Contains(value!, StringComparison.Ordinal).Should().BeFalse();
        }
    }
}
