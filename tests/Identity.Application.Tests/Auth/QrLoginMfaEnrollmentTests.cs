using AstraFlow.Assertions;
using AstraFlow.Mapper;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.Commands.QrLogin;
using Identity.Application.DTOs.Auth;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Identity.Application.Tests.Auth;

/// <summary>
/// Regression tests verifying <see cref="CheckQrSessionStatusCommandHandler"/> propagates
/// <see cref="TokenResponse.RequireMfaEnrollment"/> into <see cref="QrSessionStatusResponse"/> (<c>FE-MED-01</c>).
/// </summary>
public sealed class QrLoginMfaEnrollmentTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CheckQrSessionStatus_ShouldPropagateRequireMfaEnrollmentFlag(
        bool requireEnrollment
    )
    {
        var sessionId = Guid.NewGuid();
        var adminId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var session = new QrLoginSession
        {
            Id = sessionId,
            SessionToken = "qr-token-mfa",
            Status = QrSessionStatus.Approved,
            ApprovedByAdminId = adminId,
            TenantId = tenantId,
            InitiatorIp = "127.0.0.1",
            InitiatorUserAgent = "Mozilla/5.0",
            ExpiresAt = DateTime.UtcNow.AddMinutes(3),
        };
        var admin = new global::Identity.Domain.Entities.User
        {
            Id = adminId,
            Username = "qr.mfa",
            FirstName = "Qr",
            LastName = "Approver",
            TenantId = tenantId,
            IsActive = true,
            IsAccountActivated = true,
        };

        var sessionRepo = Substitute.For<IQrLoginSessionRepository>();
        sessionRepo
            .GetByIdWithStatusAsync(sessionId, Arg.Any<CancellationToken>())
            .Returns(session);
        sessionRepo
            .TryUpdateStatusAsync(
                sessionId,
                QrSessionStatus.Approved,
                QrSessionStatus.Consumed,
                Arg.Any<CancellationToken>()
            )
            .Returns(true);

        var idEncryption = Substitute.For<IIdEncryptionService>();
        idEncryption.TryDecrypt("qr-session-mfa").Returns(sessionId);

        var adminRepo = Substitute.For<IUserRepository>();
        adminRepo.GetWithRolesAsync(adminId, Arg.Any<CancellationToken>()).Returns(admin);

        var sessionIssuer = Substitute.For<ISessionIssuerService>();
        sessionIssuer
            .IssueAdminSessionAsync(
                Arg.Any<UserSessionIssueRequest>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                new SessionIssueResult(
                    Tokens: new TokenResponse(
                        AccessToken: "jwt-qr",
                        RefreshToken: "rt-qr",
                        ExpiresAt: DateTime.UtcNow.AddMinutes(15),
                        RequireMfaEnrollment: requireEnrollment
                    ),
                    IssuedRefreshToken: null,
                    AdminTokenData: null,
                    UsedPendingTicketChallenge: false
                )
            );

        var localizer = Substitute.For<ILocalizer>();
        localizer[Arg.Any<string>()].Returns(ci => ci.Arg<string>());

        var handler = new CheckQrSessionStatusCommandHandler(
            sessionRepo,
            adminRepo,
            Substitute.For<IRefreshTokenRepository>(),
            Substitute.For<IIdentityUnitOfWork>(),
            Substitute.For<IJwtService>(),
            Substitute.For<IAdminSecurityService>(),
            Substitute.For<IAdminPermissionCache>(),
            Substitute.For<ITwoFactorPendingTicketService>(),
            idEncryption,
            Substitute.For<IMapper>(),
            localizer,
            NullLogger<CheckQrSessionStatusCommandHandler>.Instance,
            sessionIssuerService: sessionIssuer
        );

        var result = await handler.Handle(
            new CheckQrSessionStatusCommand("qr-session-mfa"),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("approved");
        result.Value.RequireMfaEnrollment.Should().Be(requireEnrollment);
    }
}
