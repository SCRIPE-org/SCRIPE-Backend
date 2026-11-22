using System;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Features.Email.Commands;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests;

/// <summary>
/// The Communication.ManualEmails.MaxPerDay quota used to be enforced only by the dead
/// Communication.Application.Commands.Send.SendEmailCommandHandler vertical (never invoked
/// by any live controller) — the live SendManualEmailCommandHandler send path had no quota
/// check at all, so a tenant could send unlimited manual emails regardless of their
/// edition's configured cap. These tests cover the quota check added directly to the live
/// handler.
/// </summary>
public sealed class SendManualEmailQuotaTests
{
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly ITemplateRenderer _templateRenderer = Substitute.For<ITemplateRenderer>();
    private readonly ISentEmailLogRepository _logRepo = Substitute.For<ISentEmailLogRepository>();
    private readonly IMessageTemplateRepository _templateRepo =
        Substitute.For<IMessageTemplateRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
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
    }

    private SendManualEmailCommandHandler CreateHandler() =>
        new(
            _idEncryption,
            _templateRenderer,
            _logRepo,
            _templateRepo,
            _unitOfWork,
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
    }

    [Fact]
    public async Task Handle_Succeeds_WhenUnderDailyLimit()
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
        await _logRepo.Received(1).AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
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
        await _logRepo.DidNotReceiveWithAnyArgs().CountAsync(default!, default);
        await _logRepo.Received(1).AddAsync(Arg.Any<SentEmailLog>(), Arg.Any<CancellationToken>());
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

    /// <summary>
    /// A no-tenant caller (e.g. an unimpersonated platform Super Admin) used to coalesce to
    /// Guid.Empty for the quota check, which -- against the default MaxPerDay limit of 0 --
    /// always rejected with a misleading "quota exceeded" message instead of signaling that a
    /// tenant context is actually required. It must now be rejected cleanly and immediately,
    /// before the quota is even checked and before any SentEmailLog is persisted.
    /// </summary>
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
    }
}
