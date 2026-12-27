using System;
using System.Linq.Expressions;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Email.Commands;
using Core.Application.Features.Email.Queries;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;
using TestCommon.Authorization;

namespace Communication.Application.Tests;

/// <summary>
/// Verifies daily quota enforcement, <c>CommunicationDbContext</c> persistence via
/// <see cref="ISentEmailLogRepository.SaveChangesAsync"/>, and encrypted ID return on
/// <see cref="SendManualEmailCommandHandler"/>.
/// </summary>
public sealed class SendManualEmailQuotaTests
{
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ITemplateRenderer _templateRenderer = Substitute.For<ITemplateRenderer>();
    private readonly ISentEmailLogRepository _logRepo = Substitute.For<ISentEmailLogRepository>();
    private readonly IMessageTemplateRepository _templateRepo =
        Substitute.For<IMessageTemplateRepository>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly ILocalizer _localizer = Substitute.For<ILocalizer>();
    private readonly ILogger<SendManualEmailCommandHandler> _logger = Substitute.For<
        ILogger<SendManualEmailCommandHandler>
    >();
    private readonly IFeatureChecker _featureChecker = Substitute.For<IFeatureChecker>();

    public SendManualEmailQuotaTests()
    {
        _currentUser.IsAuthenticated.Returns(true);
        _currentUser.Id.Returns(Guid.NewGuid());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-manual-email-id");
    }

    private SendManualEmailCommandHandler CreateHandler() =>
        new(
            _idEncryption,
            _templateRenderer,
            _logRepo,
            _templateRepo,
            _currentUser,
            _localizer,
            _logger,
            Options.Create(new ManualEmailSettings()),
            _featureChecker
        );

    private static SendManualEmailCommand Command() =>
        new(
            RecipientType: "Custom",
            RecipientId: null,
            RecipientEmail: "someone@example.com",
            TemplateKey: null,
            Subject: "Hello",
            Body: "Body",
            TemplatePlaceholders: null
        );

    [Theory]
    [InlineData("User", 0)]
    [InlineData("CustomerAccount", 1)]
    [InlineData("Custom", 2)]
    public async Task RecipientType_RoundTripsNamedCommandAndStoredNumber(string name, int number)
    {
        var tenant = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenant);
        _featureChecker
            .GetLimitAsync(tenant, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        var command = Command() with { RecipientType = name };
        var json = JsonSerializer.SerializeToElement(command, JsonSerializerOptions.Web);
        json.GetProperty("recipientType").GetString().Should().Be(name);
        var input = json.Deserialize<SendManualEmailCommand>(JsonSerializerOptions.Web)!;
        var validator = new SendManualEmailCommandValidator();
        validator.Validate(input).IsValid.Should().BeTrue();
        var lowerCase = input with { RecipientType = name.ToLowerInvariant() };
        validator.Validate(lowerCase).IsValid.Should().BeTrue();

        var result = await CreateHandler().Handle(lowerCase, CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        await _logRepo
            .Received(1)
            .AddAsync(
                Arg.Is<SentEmailLog>(row =>
                    (int)row.RecipientType == number && row.TenantId == tenant
                ),
                Arg.Any<CancellationToken>()
            );
        var existing = new SentEmailLog
        {
            Id = Guid.NewGuid(),
            RecipientType = (RecipientType)number,
        };
        _idEncryption.TryDecrypt(result.Value).Returns(existing.Id);
        _logRepo.GetByIdAsync(existing.Id, Arg.Any<CancellationToken>()).Returns(existing);
        var log = await new GetSentEmailByIdQueryHandler(_logRepo, _idEncryption).Handle(
            new GetSentEmailByIdQuery(result.Value),
            CancellationToken.None
        );
        log.IsSuccess.Should().BeTrue();
        var response = JsonSerializer.SerializeToElement(log.Value, JsonSerializerOptions.Web);
        response.GetProperty("recipientType").GetString().Should().Be(name);
    }

    [Theory]
    [InlineData(RetiredIdentityContract.SubjectType)]
    [InlineData(RetiredIdentityContract.MixedCaseSubjectType)]
    [InlineData("1")]
    [InlineData("99")]
    [InlineData("User, Custom")]
    public async Task RecipientType_InvalidNamesFailValidationAndNeverQueue(string value)
    {
        var tenant = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenant);
        _featureChecker
            .GetLimitAsync(tenant, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(-1);
        _localizer["email.invalidRecipientType"].Returns("Invalid recipient type");
        var command = Command() with { RecipientType = value };
        var validation = new SendManualEmailCommandValidator().Validate(command);
        var result = await CreateHandler().Handle(command, CancellationToken.None);

        validation.Errors.Should().Contain(e => e.PropertyName == nameof(command.RecipientType));
        result.IsFailure.Should().BeTrue();
        result.Error.Message.Should().Be("Invalid recipient type");
        await _logRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
        await _logRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FailsWithQuotaExceeded_WhenDailyLimitReached()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Communication.ManualEmails.MaxPerDay",
                Arg.Any<CancellationToken>()
            )
            .Returns(5);
        _logRepo
            .CountAsync(
                Arg.Any<Expression<Func<SentEmailLog, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(5);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Message.Should().Contain("Maximum manual emails limit reached for today (5)");
        await _logRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
        await _logRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Succeeds_WhenUnderDailyLimit_FlushesLogRepoAndReturnsEncryptedId()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Communication.ManualEmails.MaxPerDay",
                Arg.Any<CancellationToken>()
            )
            .Returns(5);
        _logRepo
            .CountAsync(
                Arg.Any<Expression<Func<SentEmailLog, bool>>>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(4);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-manual-email-id");
        await _logRepo.Received(1).AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
        await _logRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_Succeeds_WhenQuotaUnlimited()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Communication.ManualEmails.MaxPerDay",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-manual-email-id");
        await _logRepo.DidNotReceiveWithAnyArgs().CountAsync(default!, default);
        await _logRepo.Received(1).AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
        await _logRepo.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ScopesQuotaQuery_ToCurrentTenantOnly()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Communication.ManualEmails.MaxPerDay",
                Arg.Any<CancellationToken>()
            )
            .Returns(10);

        await CreateHandler().Handle(Command(), CancellationToken.None);

        await _logRepo
            .Received(1)
            .CountAsync(
                Arg.Is<Expression<Func<SentEmailLog, bool>>>(expr =>
                    MatchesOwnTenantOnly(expr, tenantId)
                ),
                Arg.Any<CancellationToken>()
            );
    }

    private static bool MatchesOwnTenantOnly(
        Expression<Func<SentEmailLog, bool>> predicate,
        Guid ownTenantId
    )
    {
        var compiled = predicate.Compile();
        var ownRow = new SentEmailLog
        {
            TenantId = ownTenantId,
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false,
        };
        var otherTenantRow = new SentEmailLog
        {
            TenantId = Guid.NewGuid(),
            CreatedAt = DateTime.UtcNow,
            IsDeleted = false,
        };
        return compiled(ownRow) && !compiled(otherTenantRow);
    }

    [Fact]
    public async Task Handle_RejectsCleanly_WhenNoTenantContext_BeforeCheckingQuotaOrPersisting()
    {
        _currentUser.TenantId.Returns((Guid?)null);

        var result = await CreateHandler().Handle(Command(), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.NotAuthenticated);
        await _featureChecker.DidNotReceiveWithAnyArgs().GetLimitAsync(default, default!, default);
        await _logRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
        await _logRepo.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RejectsInvalidOrRawRecipientId_WithoutCoercingToNull()
    {
        var tenantId = Guid.NewGuid();
        _currentUser.TenantId.Returns(tenantId);
        _featureChecker
            .GetLimitAsync(
                tenantId,
                "Communication.ManualEmails.MaxPerDay",
                Arg.Any<CancellationToken>()
            )
            .Returns(-1);
        _idEncryption.TryDecrypt("not-an-encrypted-token").Returns((Guid?)null);

        var result = await CreateHandler()
            .Handle(
                Command() with
                {
                    RecipientId = "not-an-encrypted-token",
                },
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be(ErrorCodes.InvalidId);
        await _logRepo
            .DidNotReceive()
            .AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
    }
}
