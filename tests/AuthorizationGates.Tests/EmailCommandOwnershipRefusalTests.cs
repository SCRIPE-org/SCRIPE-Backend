using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Features.Email.Commands;
using Core.Domain.Abstractions;
using Core.Domain.Entities;
using Core.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TestCommon.Authorization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Refusal coverage for <see cref="CancelEmailCommandHandler"/> and
/// <see cref="ResendEmailCommandHandler"/> when a caller is unauthenticated (Forbidden)
/// or lacks tenant/platform ownership (NotFound).
/// </summary>
public sealed class EmailCommandOwnershipRefusalTests
{
    [Fact]
    [AuthorizationRefusal(
        typeof(CancelEmailCommandHandler),
        "Refuses unauthenticated callers with Forbidden and tenant-less non-SuperUser callers with NotFound."
    )]
    public async Task CancelEmail_RefusesUnauthenticatedWithForbidden_AndNullTenantNonSuperUserWithNotFound()
    {
        var emailId = Guid.NewGuid();
        var logRepo = Substitute.For<ISentEmailLogRepository>();
        logRepo
            .GetByIdAsync(emailId, Arg.Any<CancellationToken>())
            .Returns(
                new SentEmailLog
                {
                    Id = emailId,
                    TenantId = null,
                    To = "user@ahly.com",
                    Subject = "Test",
                    Body = "<p>Test</p>",
                    Status = EmailDeliveryStatus.Pending,
                }
            );
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-email-id").Returns(emailId);

        var unauthUser = Substitute.For<ICurrentUser>();
        unauthUser.IsAuthenticated.Returns(false);
        var unauthHandler = new CancelEmailCommandHandler(
            logRepo,
            unauthUser,
            idEnc,
            NullLogger<CancelEmailCommandHandler>.Instance
        );
        var unauthResult = await unauthHandler.Handle(
            new CancelEmailCommand("enc-email-id"),
            CancellationToken.None
        );
        unauthResult.IsSuccess.Should().BeFalse();
        unauthResult.Error.Type.Should().Be(ErrorType.Forbidden);

        var nonOperationalUser = Substitute.For<ICurrentUser>();
        nonOperationalUser.IsAuthenticated.Returns(true);
        nonOperationalUser.Id.Returns(Guid.NewGuid());
        nonOperationalUser.TenantId.Returns((Guid?)null);
        nonOperationalUser.IsSuperUser.Returns(false);
        var nonUserHandler = new CancelEmailCommandHandler(
            logRepo,
            nonOperationalUser,
            idEnc,
            NullLogger<CancelEmailCommandHandler>.Instance
        );
        var nonUserResult = await nonUserHandler.Handle(
            new CancelEmailCommand("enc-email-id"),
            CancellationToken.None
        );
        nonUserResult.IsSuccess.Should().BeFalse();
        nonUserResult.Error.Type.Should().Be(ErrorType.NotFound);
    }

    [Fact]
    [AuthorizationRefusal(
        typeof(ResendEmailCommandHandler),
        "Refuses unauthenticated callers with Forbidden and tenant-less non-SuperUser callers with NotFound."
    )]
    public async Task ResendEmail_RefusesUnauthenticatedWithForbidden_AndNullTenantNonSuperUserWithNotFound()
    {
        var emailId = Guid.NewGuid();
        var logRepo = Substitute.For<ISentEmailLogRepository>();
        logRepo
            .GetByIdAsync(emailId, Arg.Any<CancellationToken>())
            .Returns(
                new SentEmailLog
                {
                    Id = emailId,
                    TenantId = null,
                    To = "user@ahly.com",
                    Subject = "Test",
                    Body = "<p>Test</p>",
                    Status = EmailDeliveryStatus.Failed,
                    SenderRole = EmailSenderRole.Support,
                }
            );
        var idEnc = Substitute.For<IIdEncryptionService>();
        idEnc.TryDecrypt("enc-email-id").Returns(emailId);
        var featureChecker = Substitute.For<IFeatureChecker>();

        var unauthUser = Substitute.For<ICurrentUser>();
        unauthUser.IsAuthenticated.Returns(false);
        var unauthHandler = new ResendEmailCommandHandler(
            logRepo,
            unauthUser,
            idEnc,
            featureChecker,
            NullLogger<ResendEmailCommandHandler>.Instance
        );
        var unauthResult = await unauthHandler.Handle(
            new ResendEmailCommand("enc-email-id"),
            CancellationToken.None
        );
        unauthResult.IsSuccess.Should().BeFalse();
        unauthResult.Error.Type.Should().Be(ErrorType.Forbidden);

        var nonOperationalUser = Substitute.For<ICurrentUser>();
        nonOperationalUser.IsAuthenticated.Returns(true);
        nonOperationalUser.Id.Returns(Guid.NewGuid());
        nonOperationalUser.TenantId.Returns((Guid?)null);
        nonOperationalUser.IsSuperUser.Returns(false);
        var nonUserHandler = new ResendEmailCommandHandler(
            logRepo,
            nonOperationalUser,
            idEnc,
            featureChecker,
            NullLogger<ResendEmailCommandHandler>.Instance
        );
        var nonUserResult = await nonUserHandler.Handle(
            new ResendEmailCommand("enc-email-id"),
            CancellationToken.None
        );
        nonUserResult.IsSuccess.Should().BeFalse();
        nonUserResult.Error.Type.Should().Be(ErrorType.NotFound);
    }
}
