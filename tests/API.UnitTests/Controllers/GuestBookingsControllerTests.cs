using API.Controllers.Venue;
using AstraFlow.Assertions;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using Venue.Application.Commands;
using Venue.Application.DTOs;
using Venue.Application.Services;
using Xunit;

namespace API.UnitTests.Controllers;

public sealed class GuestBookingsControllerTests
{
    private readonly ISender _mediator = Substitute.For<ISender>();
    private readonly IWebHostEnvironment _env = Substitute.For<IWebHostEnvironment>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly GuestSessionTokenService _sessionService;

    private readonly Guid _accessId = Guid.NewGuid();
    private readonly Guid _tenantId = Guid.NewGuid();
    private readonly Guid _reservationId = Guid.NewGuid();

    public GuestBookingsControllerTests()
    {
        _env.EnvironmentName.Returns("Production");

        _idEncryption
            .EncryptString(Arg.Any<string>())
            .Returns(callInfo => "enc_" + callInfo.Arg<string>());
        _idEncryption
            .DecryptString(Arg.Any<string>())
            .Returns(callInfo =>
            {
                var s = callInfo.Arg<string>();
                return s.StartsWith("enc_") ? s["enc_".Length..] : s;
            });

        _sessionService = new GuestSessionTokenService(_idEncryption);
    }

    [Fact]
    public async Task ExchangeSession_SetsHttpOnlyCookie_AndMasksTokenInJsonResponse()
    {
        var httpContext = new DefaultHttpContext();
        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var reservationView = new GuestReservationResponse(
            ReservationNumber: "RES-100",
            VenueName: "Main Arena",
            FacilityName: "Hall 1",
            ResourceName: "Court 1",
            StartUtc: DateTime.UtcNow.AddDays(1),
            EndUtc: DateTime.UtcNow.AddDays(1).AddHours(2),
            TimeZoneId: "UTC",
            Status: "Confirmed",
            Quantity: 1,
            CustomerName: "John",
            FinancialSummary: null,
            AllowedActions: ["View", "Cancel"],
            CanCancel: true,
            Instructions: null
        );

        var rawSessionToken = "secret-session-token-12345";
        var expiry = DateTime.UtcNow.AddHours(24);

        _mediator
            .Send(Arg.Any<ExchangeGuestSessionCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Success(
                    new ExchangeGuestSessionResponse(rawSessionToken, expiry, reservationView)
                )
            );

        var result = await controller.ExchangeSession(
            new ExchangeGuestSessionApiRequest("opaque-token-abc")
        );

        // Response must be 200 OK
        var okResult = result.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        var responsePayload = okResult
            .Value.Should()
            .BeOfTypeAndWhich<ExchangeGuestSessionResponse>()
            .Subject;

        // CRITICAL REQUIREMENT 3: Token must NOT be exposed in JSON to browser JavaScript
        responsePayload.GuestSessionToken.Should().BeEmpty();
        responsePayload.Reservation.ReservationNumber.Should().Be("RES-100");

        // Set-Cookie must be HttpOnly and Secure
        var setCookieHeaders = httpContext.Response.Headers.SetCookie.ToString();
        setCookieHeaders.Should().Contain("scr_guest_session=");
        setCookieHeaders.Should().Contain("httponly");
        setCookieHeaders.Should().Contain("samesite=lax");
        setCookieHeaders.Should().Contain("secure");
    }

    [Fact]
    public async Task CancelBooking_WithoutSessionCookie_ReturnsUnauthorized_BlockingCrossSiteCSRF()
    {
        // Simulate a cross-site POST where the browser omits SameSite=Lax cookie
        var httpContext = new DefaultHttpContext();
        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = await controller.CancelBooking(
            new GuestCancelBookingApiRequest("Cross-site cancel attempt")
        );

        // Must reject with 401 Unauthorized
        var unauthorizedResult = result
            .Should()
            .BeOfTypeAndWhich<UnauthorizedObjectResult>()
            .Subject;
        var errorResponse = unauthorizedResult
            .Value.Should()
            .BeOfTypeAndWhich<ErrorResponse>()
            .Subject;
        errorResponse.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);

        // Mediator should never be reached
        await _mediator
            .DidNotReceive()
            .Send(Arg.Any<CancelGuestReservationCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelBooking_WithValidHttpOnlyCookie_InvokesCancellation()
    {
        var httpContext = new DefaultHttpContext();

        // Issue a legitimate token
        var validToken = _sessionService.CreateSessionToken(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );

        httpContext.Request.Headers.Cookie = $"scr_guest_session={validToken}";
        httpContext.Request.Headers["Idempotency-Key"] = "guest-cancel-test-1";

        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        _mediator
            .Send(Arg.Any<CancelGuestReservationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new CancelGuestReservationResponse("RES-100", "Cancelled")));

        var result = await controller.CancelBooking(
            new GuestCancelBookingApiRequest("Customer request")
        );

        var okResult = result.Should().BeOfTypeAndWhich<OkObjectResult>().Subject;
        var responsePayload = okResult
            .Value.Should()
            .BeOfTypeAndWhich<CancelGuestReservationResponse>()
            .Subject;
        responsePayload.Status.Should().Be("Cancelled");

        await _mediator
            .Received(1)
            .Send(
                Arg.Is<CancelGuestReservationCommand>(c =>
                    c.Session.GuestAccessId == _accessId
                    && c.Session.TenantId == _tenantId
                    && c.Session.ReservationId == _reservationId
                    && c.IdempotencyKey == "guest-cancel-test-1"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task CancelBooking_WhenMediatorReturnsValidationFailure_ReturnsBadRequest()
    {
        var httpContext = new DefaultHttpContext();
        var validToken = _sessionService.CreateSessionToken(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );
        httpContext.Request.Headers.Cookie = $"scr_guest_session={validToken}";

        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        _mediator
            .Send(Arg.Any<CancelGuestReservationCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<CancelGuestReservationResponse>(
                    Error.Validation(
                        "Error.Validation",
                        "A non-empty Idempotency-Key header is required."
                    )
                )
            );

        var result = await controller.CancelBooking(
            new GuestCancelBookingApiRequest("Customer request")
        );

        var objectResult = result.Should().BeOfTypeAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status422UnprocessableEntity);
        await _mediator
            .Received(1)
            .Send(Arg.Any<CancelGuestReservationCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CancelBooking_AcceptsIdempotencyKeyFromHeader()
    {
        var httpContext = new DefaultHttpContext();
        var validToken = _sessionService.CreateSessionToken(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );
        httpContext.Request.Headers.Cookie = $"scr_guest_session={validToken}";
        httpContext.Request.Headers["Idempotency-Key"] = "header-key-7";

        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        _mediator
            .Send(Arg.Any<CancelGuestReservationCommand>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success(new CancelGuestReservationResponse("RES-100", "Cancelled")));

        var result = await controller.CancelBooking(
            new GuestCancelBookingApiRequest("Customer request")
        );

        result.Should().BeOfType<OkObjectResult>();
        await _mediator
            .Received(1)
            .Send(
                Arg.Is<CancelGuestReservationCommand>(command =>
                    command.IdempotencyKey == "header-key-7"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public void Logout_ClearsCookie_WithHttpOnlyFlag()
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Request.Headers.Cookie = "scr_guest_session=active-session-token";

        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        var result = controller.Logout();

        result.Should().BeOfType<OkObjectResult>();
        var setCookieHeader = httpContext.Response.Headers.SetCookie.ToString();
        setCookieHeader.Should().Contain("scr_guest_session=;");
        setCookieHeader.Should().Contain("httponly");
    }

    [Fact]
    public async Task CancelBooking_WithViewOnlyGuestCredential_Returns403Forbidden()
    {
        var httpContext = new DefaultHttpContext();
        var validToken = _sessionService.CreateSessionToken(
            _accessId,
            _tenantId,
            _reservationId,
            DateTime.UtcNow.AddHours(2)
        );
        httpContext.Request.Headers.Cookie = $"scr_guest_session={validToken}";
        httpContext.Request.Headers["Idempotency-Key"] = "guest-cancel-view-only";

        var controller = new GuestBookingsController(_mediator, _env, _sessionService)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };

        _mediator
            .Send(Arg.Any<CancelGuestReservationCommand>(), Arg.Any<CancellationToken>())
            .Returns(
                Result.Failure<CancelGuestReservationResponse>(
                    Error.Forbidden("Forbidden", "Guest credential does not grant Cancel action.")
                )
            );

        var result = await controller.CancelBooking(
            new GuestCancelBookingApiRequest("Attempted cancel with view-only token")
        );

        var objectResult = result.Should().BeOfTypeAndWhich<ObjectResult>().Subject;
        objectResult.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }
}
