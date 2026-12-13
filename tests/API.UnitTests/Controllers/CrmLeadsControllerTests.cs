using API.Controllers.CRM;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.DataExchange;
using CRM.Application.Commands.Leads;
using CRM.Application.DTOs.Leads;
using CRM.Application.DTOs.Opportunities;
using CRM.Application.Mapping;
using CRM.Application.Queries.Leads;
using CRM.Domain.Entities;
using CRM.Domain.Enums;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class CrmLeadsControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    public CrmLeadsControllerTests()
    {
        _idEncryption
            .TryDecrypt(Arg.Any<string>())
            .Returns(ci =>
            {
                var s = ci.Arg<string>();
                if (string.IsNullOrWhiteSpace(s))
                    return null;
                if (s.StartsWith("enc_") && Guid.TryParse(s[4..], out var g))
                    return g;
                if (Guid.TryParse(s, out var direct))
                    return direct;
                return null;
            });

        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns(ci => "enc_" + ci.Arg<Guid>().ToString("N"));
    }

    [Fact]
    public async Task ConvertLead_WhenInitialConversion_Returns201CreatedWithResultDto()
    {
        // Arrange
        var leadGuid = Guid.NewGuid();
        var oppGuid = Guid.NewGuid();
        var encLeadId = "enc_" + leadGuid.ToString("N");

        var lead = new CrmLead
        {
            Id = leadGuid,
            Title = "Premier League Expansion",
            CompanyName = "Al Ahly Commercial",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppGuid,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var opp = new CrmOpportunity
        {
            Id = oppGuid,
            Title = "Premier League Expansion Deal",
            LeadId = leadGuid,
            PipelineId = Guid.NewGuid(),
            StageId = Guid.NewGuid(),
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 4, 5, 6 },
        };

        var leadDto = CrmLeadDtoMapper.MapToDto(
            lead,
            new HashSet<string>(),
            _idEncryption,
            isReplay: false
        );
        var oppDto = CrmOpportunityDtoMapper.MapToDto(
            opp,
            new HashSet<string>(),
            _idEncryption,
            isReplay: false
        );
        var convertResult = new ConvertLeadResultDto(leadDto, oppDto);

        _mediator
            .Send(Arg.Any<ConvertLeadToOpportunityCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<ConvertLeadResultDto>.Success(convertResult));

        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var request = new ConvertLeadRequestDto(
            OpportunityTitle: "Premier League Expansion Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(1),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "AAAAAA=="
        );

        // Act
        var response = await controller.ConvertLead(encLeadId, request, CancellationToken.None);

        // Assert
        response.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)response;
        objectResult.StatusCode.Should().Be(StatusCodes.Status201Created);
        objectResult.Value.Should().Be(convertResult);
        httpContext.Response.Headers.ContainsKey("Idempotency-Replayed").Should().BeFalse();
    }

    [Fact]
    public async Task ConvertLead_WhenIdempotencyReplay_Returns200OkWithIdempotencyReplayedHeader()
    {
        // Arrange
        var leadGuid = Guid.NewGuid();
        var oppGuid = Guid.NewGuid();
        var encLeadId = "enc_" + leadGuid.ToString("N");

        var lead = new CrmLead
        {
            Id = leadGuid,
            Title = "Premier League Expansion",
            CompanyName = "Al Ahly Commercial",
            Status = LeadStatus.Converted,
            ConvertedOpportunityId = oppGuid,
            RowVersion = new byte[] { 1, 2, 3 },
        };

        var opp = new CrmOpportunity
        {
            Id = oppGuid,
            Title = "Premier League Expansion Deal",
            LeadId = leadGuid,
            PipelineId = Guid.NewGuid(),
            StageId = Guid.NewGuid(),
            StageKey = "default.discovery",
            StageLabelEnSnapshot = "Discovery",
            Status = OpportunityStatus.Open,
            RowVersion = new byte[] { 4, 5, 6 },
        };

        var leadDto = CrmLeadDtoMapper.MapToDto(
            lead,
            new HashSet<string>(),
            _idEncryption,
            isReplay: true
        );
        var oppDto = CrmOpportunityDtoMapper.MapToDto(
            opp,
            new HashSet<string>(),
            _idEncryption,
            isReplay: true
        );
        var convertResult = new ConvertLeadResultDto(leadDto, oppDto);

        _mediator
            .Send(Arg.Any<ConvertLeadToOpportunityCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result<ConvertLeadResultDto>.Success(convertResult));

        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var request = new ConvertLeadRequestDto(
            OpportunityTitle: "Premier League Expansion Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(1),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "AAAAAA=="
        );

        // Act
        var response = await controller.ConvertLead(encLeadId, request, CancellationToken.None);

        // Assert
        response.Should().BeOfType<OkObjectResult>();
        var okResult = (OkObjectResult)response;
        okResult.StatusCode.Should().Be(StatusCodes.Status200OK);
        okResult.Value.Should().Be(convertResult);
        httpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }

    [Fact]
    public async Task ConvertLead_WhenInvalidEncryptedId_ReturnsNotFoundFromHandler()
    {
        // Arrange
        _mediator
            .Send(Arg.Any<ConvertLeadToOpportunityCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                (Result<ConvertLeadResultDto>)Error.NotFound("NotFound", "Lead was not found.")
            );

        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var request = new ConvertLeadRequestDto(
            OpportunityTitle: "Premier League Expansion Deal",
            EstimatedAmount: 500000m,
            CurrencyCode: "USD",
            TargetStageKey: "default.discovery",
            TargetCloseDate: DateTime.UtcNow.AddMonths(1),
            DealKind: DealKind.NewBusiness,
            DirectCreateRationale: null,
            ExpectedRowVersion: "AAAAAA=="
        );

        // Act
        var response = await controller.ConvertLead(
            "invalid_encrypted_id",
            request,
            CancellationToken.None
        );

        // Assert
        response.Should().BeOfType<ObjectResult>();
        var objectResult = (ObjectResult)response;
        objectResult.StatusCode.Should().Be(StatusCodes.Status404NotFound);
        objectResult.Value.Should().BeOfType<ErrorResponse>();
    }

    [Fact]
    public async Task PaymentGatewaySettingsController_TestConnection_WhenCredentialsInvalid_Returns502ErrorResponse()
    {
        var resolver =
            Substitute.For<Core.Application.Abstractions.Payment.IPaymentGatewayResolver>();
        var gateway = Substitute.For<Core.Application.Abstractions.Payment.IPaymentGateway>();
        resolver.IsEnabled(Core.Domain.Enums.PaymentGatewayType.Stripe).Returns(true);
        resolver.Resolve(Core.Domain.Enums.PaymentGatewayType.Stripe).Returns(gateway);
        gateway.VerifyConnectionAsync(Arg.Any<CancellationToken>()).Returns(false);

        var handler =
            new Entitlements.Application.Commands.Billing.TestPaymentGatewayConnection.TestPaymentGatewayConnectionCommandHandler(
                resolver
            );
        var mediator = Substitute.For<ISender>();
        mediator
            .Send(
                Arg.Any<Entitlements.Application.Commands.Billing.TestPaymentGatewayConnection.TestPaymentGatewayConnectionCommand>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(ci =>
                handler.Handle(
                    ci.Arg<Entitlements.Application.Commands.Billing.TestPaymentGatewayConnection.TestPaymentGatewayConnectionCommand>(),
                    ci.Arg<CancellationToken>()
                )
            );

        var controller = new API.Controllers.PaymentGatewaySettingsController(mediator);
        var response = await controller.TestConnection("Stripe", CancellationToken.None);

        var objectResult = response.Should().BeOfTypeAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status502BadGateway);
        var error = objectResult.Value.Should().BeOfTypeAndWhich<ErrorResponse>().Subject;
        error.ErrorCode.Should().Be("GATEWAY_CREDENTIALS_INVALID");
    }

    [Fact]
    public async Task ComplianceDashboardController_ExportDashboard_DelegatesToQueryAndSetsSelfEnforced()
    {
        var currentUser = Substitute.For<ICurrentUser>();
        currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        _mediator
            .Send(
                Arg.Any<Compliance.Application.Queries.Dashboard.ExportComplianceDashboardQuery>(),
                Arg.Any<CancellationToken>()
            )
            .Returns(
                Result.Success(
                    new Compliance.Application.DTOs.ReportFileDownload(
                        [1, 2, 3],
                        "text/csv; charset=utf-8",
                        "compliance-dashboard.csv"
                    )
                )
            );

        var controller = new API.Controllers.ComplianceDashboardController(_mediator, currentUser)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

        var response = await controller.ExportDashboard("csv", "en", CancellationToken.None);

        var fileResult = response.Should().BeOfTypeAndWhich<FileContentResult>().Subject;
        fileResult.ContentType.Should().Be("text/csv; charset=utf-8");
        fileResult.FileDownloadName.Should().Be("compliance-dashboard.csv");
        controller.HttpContext.Items[FieldLevelSecurityKeys.SelfEnforced].Should().Be(true);
    }

    [Fact]
    public async Task BillingController_CreateCheckoutSession_WhenUnknownGatewayOverride_Returns400ErrorResponse()
    {
        var controller = new API.Controllers.BillingController(_mediator);
        var request = new Entitlements.Application.DTOs.CreateCheckoutRequest(
            EditionId: "enc_ed",
            SubscriptionType: "Monthly",
            Currency: "USD",
            PromoCode: null,
            SuccessUrl: "https://example.test/ok",
            CancelUrl: "https://example.test/cancel",
            GenerateQrCode: false,
            SendToEmail: null,
            TenantName: "Acme",
            GatewayOverride: "InvalidGateway"
        );

        var response = await controller.CreateCheckoutSession(
            "enc_tenant",
            request,
            CancellationToken.None
        );

        var badRequest = response.Should().BeOfTypeAndWhich<BadRequestObjectResult>().Subject;
        badRequest.Value.Should().BeOfType<ErrorResponse>();
    }

    [Fact]
    public void GetIdempotencyKey_And_GetIdempotencyKeyOrEmpty_EnforceStrictHeaderPrecedenceOverBodyFallback()
    {
        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        // 1. Both headers present + fallbacks: Idempotency-Key wins
        httpContext.Request.Headers["Idempotency-Key"] = "  header-primary-key  ";
        httpContext.Request.Headers["X-Idempotency-Key"] = "header-legacy-key";
        API.Extensions.ErrorResultExtensions.GetIdempotencyKey(
                controller,
                "fallback-1",
                "fallback-2"
            )
            .Should()
            .Be("header-primary-key");
        API.Extensions.ErrorResultExtensions.GetIdempotencyKeyOrEmpty(
                controller,
                "fallback-1",
                "fallback-2"
            )
            .Should()
            .Be("header-primary-key");

        // 2. X-Idempotency-Key header present + body fallback passed as first argument: X-Idempotency-Key wins
        httpContext.Request.Headers.Remove("Idempotency-Key");
        API.Extensions.ErrorResultExtensions.GetIdempotencyKey(
                controller,
                "body-key-as-first-arg",
                "fallback-2"
            )
            .Should()
            .Be("header-legacy-key");
        API.Extensions.ErrorResultExtensions.GetIdempotencyKeyOrEmpty(
                controller,
                "body-key-as-first-arg",
                "fallback-2"
            )
            .Should()
            .Be("header-legacy-key");

        // 3. No headers present: fallbackKey wins over fallbackBodyKey
        httpContext.Request.Headers.Remove("X-Idempotency-Key");
        API.Extensions.ErrorResultExtensions.GetIdempotencyKey(
                controller,
                "  fallback-1  ",
                "fallback-2"
            )
            .Should()
            .Be("fallback-1");
        API.Extensions.ErrorResultExtensions.GetIdempotencyKeyOrEmpty(
                controller,
                "  fallback-1  ",
                "fallback-2"
            )
            .Should()
            .Be("fallback-1");

        // 4. Only fallbackBodyKey present
        API.Extensions.ErrorResultExtensions.GetIdempotencyKey(controller, null, "  fallback-2  ")
            .Should()
            .Be("fallback-2");
        API.Extensions.ErrorResultExtensions.GetIdempotencyKeyOrEmpty(
                controller,
                null,
                "  fallback-2  "
            )
            .Should()
            .Be("fallback-2");

        // 5. Nothing present
        API.Extensions.ErrorResultExtensions.GetIdempotencyKey(controller, null, null)
            .Should()
            .BeNull();
        API.Extensions.ErrorResultExtensions.GetIdempotencyKeyOrEmpty(controller, null, null)
            .Should()
            .Be(string.Empty);
    }

    [Fact]
    public void ToIdempotentResults_WhenResultIsReplay_Returns200OkAndSetsIdempotencyReplayedHeader()
    {
        var httpContext = new DefaultHttpContext();
        var controller = new LeadsController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var replayResult = Result.Replay("enc_12345");
        var actionResult = API.Extensions.ErrorResultExtensions.ToIdempotentCreatedResult(
            controller,
            replayResult,
            "/api/v1/items/enc_12345",
            new { id = "enc_12345" }
        );

        actionResult.Should().BeOfType<OkObjectResult>();
        httpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");

        var httpContext2 = new DefaultHttpContext();
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext2 };
        var nonGenericReplay = Result.Replay();
        var okResult = API.Extensions.ErrorResultExtensions.ToIdempotentOkResult(
            controller,
            nonGenericReplay,
            new { message = "ok" }
        );

        okResult.Should().BeOfType<OkObjectResult>();
        httpContext2.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }

    [Fact]
    public async Task BillingController_CreateCheckoutSession_WhenHandlerReturnsReplay_EmitsIdempotencyReplayedHeader()
    {
        var httpContext = new DefaultHttpContext();
        var ambient = new Core.Application.Idempotency.IdempotencyContext();
        ambient.SetIdempotencyKey("idem-checkout-1");
        using var _ = Core.Application.Idempotency.IdempotencyContext.BeginAmbientScope(ambient);

        var controller = new API.Controllers.BillingController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var request = new Entitlements.Application.DTOs.CreateCheckoutRequest(
            EditionId: "enc_ed",
            SubscriptionType: "Monthly",
            Currency: "USD",
            PromoCode: null,
            SuccessUrl: "https://example.test/ok",
            CancelUrl: "https://example.test/cancel",
            GenerateQrCode: false,
            SendToEmail: "billing@example.test",
            TenantName: "Acme",
            GatewayOverride: null
        );

        var checkoutResponse = new Entitlements.Application.DTOs.CheckoutSessionResponse(
            "cs_test_replay_123",
            "https://checkout.stripe.com/pay/cs_test_replay_123",
            null,
            false,
            DateTime.UtcNow.AddHours(1)
        );

        _mediator
            .Send(
                Arg.Is<Entitlements.Application.Commands.Billing.CreateCheckoutSession.CreateCheckoutSessionCommand>(
                    c => c.IdempotencyKey == "idem-checkout-1"
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Replay(checkoutResponse));

        var response = await controller.CreateCheckoutSession(
            "enc_tenant",
            request,
            CancellationToken.None
        );

        response.Should().BeOfType<OkObjectResult>();
        httpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }

    [Fact]
    public async Task AdminAuthController_Verify2FA_DispatchesCommandAndEmitsReplayHeaderOnReplay()
    {
        var httpContext = new DefaultHttpContext();
        var ambient = new Core.Application.Idempotency.IdempotencyContext();
        ambient.SetIdempotencyKey("idem-verify-2fa-1");
        using var _ = Core.Application.Idempotency.IdempotencyContext.BeginAmbientScope(ambient);

        var controller = new API.Controllers.AdminAuthController(_mediator)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var verifyResult = new global::Identity.Application.Commands.Auth.Verify2FAResult(
            "jwt-1",
            "refresh-1",
            DateTime.UtcNow.AddHours(1)
        );

        _mediator
            .Send(
                Arg.Is<global::Identity.Application.Commands.Auth.Verify2FACommand>(c =>
                    c.TwoFactorPendingToken == "pending-tok-1"
                    && c.TwoFactorCode == "123456"
                    && c.IdempotencyKey == "idem-verify-2fa-1"
                ),
                Arg.Any<CancellationToken>()
            )
            .Returns(Result.Replay(verifyResult));

        var response = await controller.Verify2FA(
            new global::Identity.Application.DTOs.Auth.Verify2FARequest(
                "",
                null,
                "123456",
                TwoFactorPendingToken: "pending-tok-1",
                StaySignedIn: true
            )
        );

        response.Should().BeOfType<OkObjectResult>();
        httpContext.Response.Headers["Idempotency-Replayed"].ToString().Should().Be("true");
    }
}
