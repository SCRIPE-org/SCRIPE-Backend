using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Abstractions.Payment;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using Core.Domain.Enums;

namespace Entitlements.Application.Commands.Billing.TestPaymentGatewayConnection;

/// <summary>Tests live API connectivity and credential validity for a configured payment gateway.</summary>
[IdempotencyExempt(
    "Read-only payment gateway connectivity probe; transient failures must not be persisted as receipts"
)]
public sealed record TestPaymentGatewayConnectionCommand(string Gateway)
    : ICommand<PaymentGatewayConnectionTestResult>;

/// <summary>Result payload for <see cref="TestPaymentGatewayConnectionCommand"/>.</summary>
public sealed record PaymentGatewayConnectionTestResult(
    int StatusCode,
    bool Success,
    string Gateway,
    string? ErrorCode,
    string Message
);

/// <summary>Handles <see cref="TestPaymentGatewayConnectionCommand"/>.</summary>
public sealed class TestPaymentGatewayConnectionCommandHandler(IPaymentGatewayResolver resolver)
    : IRequestHandler<
        TestPaymentGatewayConnectionCommand,
        Result<PaymentGatewayConnectionTestResult>
    >
{
    /// <inheritdoc />
    public async Task<Result<PaymentGatewayConnectionTestResult>> Handle(
        TestPaymentGatewayConnectionCommand request,
        CancellationToken ct
    )
    {
        if (!Enum.TryParse<PaymentGatewayType>(request.Gateway, true, out var gatewayType))
        {
            return Result.Failure<PaymentGatewayConnectionTestResult>(
                Error.Validation(ErrorCodes.InvalidFormat, $"Unknown gateway: {request.Gateway}")
            );
        }

        if (!resolver.IsEnabled(gatewayType))
        {
            return Result.Success(
                new PaymentGatewayConnectionTestResult(
                    400,
                    false,
                    request.Gateway,
                    "GATEWAY_NOT_ENABLED",
                    $"Gateway '{request.Gateway}' is not enabled. Set '{request.Gateway}:Enabled' to true in appsettings.json and configure API credentials."
                )
            );
        }

        try
        {
            var gatewayImpl = resolver.Resolve(gatewayType);
            var isConnected = await gatewayImpl.VerifyConnectionAsync(ct);

            if (isConnected)
            {
                return Result.Success(
                    new PaymentGatewayConnectionTestResult(
                        200,
                        true,
                        request.Gateway,
                        null,
                        $"Successfully connected to {request.Gateway} API. Credentials are valid."
                    )
                );
            }

            return Result.Success(
                new PaymentGatewayConnectionTestResult(
                    502,
                    false,
                    request.Gateway,
                    "GATEWAY_CREDENTIALS_INVALID",
                    $"Gateway '{request.Gateway}' responded but credentials appear invalid. Check your ClientId/ClientSecret/ApiKey in appsettings.json."
                )
            );
        }
        catch (InvalidOperationException)
        {
            return Result.Success(
                new PaymentGatewayConnectionTestResult(
                    400,
                    false,
                    request.Gateway,
                    "GATEWAY_NOT_CONFIGURED",
                    $"Gateway '{request.Gateway}' is not configured or is missing required credentials."
                )
            );
        }
        catch (HttpRequestException)
        {
            return Result.Success(
                new PaymentGatewayConnectionTestResult(
                    502,
                    false,
                    request.Gateway,
                    "GATEWAY_NETWORK_ERROR",
                    $"Network error while contacting {request.Gateway} API."
                )
            );
        }
        catch (Exception)
        {
            return Result.Success(
                new PaymentGatewayConnectionTestResult(
                    500,
                    false,
                    request.Gateway,
                    ErrorCodes.InternalError,
                    $"Unexpected error testing {request.Gateway} connection."
                )
            );
        }
    }
}
