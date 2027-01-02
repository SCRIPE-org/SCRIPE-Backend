using Core.Application.Abstractions.Connections;

namespace Core.Application.Services.Connections;

public sealed partial class ConnectorPreCallGate
{
    private async Task<ConnectorOperationResult<IConnectorCredentialVaultHandle>> RefreshAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        ConnectorRefreshGrant grant,
        CancellationToken ct
    )
    {
        var connectionLock = _refreshCoordinator.GetLock(context.TenantId, context.ConnectionId);
        await connectionLock.WaitAsync(ct);
        try
        {
            // A queued request must prove the original authority before touching the vault again.
            var failure = await CheckRefreshAuthorityAsync(adapter, context, grant, ct);
            if (failure is not null)
                return failure;

            var cached = await _credentialVault.AcquireUseOnlyHandleAsync(context, ct);
            var checkedHandle = ValidateHandleAgainstContext(cached, context);
            if (checkedHandle.Failure is not null)
                return checkedHandle.Failure;

            // Reacquisition can overlap revocation or rotation, even within a single process.
            failure = await CheckRefreshAuthorityAsync(adapter, context, grant, ct);
            if (failure is not null)
                return failure;

            var current = checkedHandle.Handle!;
            if (!current.IsExpiredAt(UtcNow()))
                return ConnectorOperationResult.Success(current);

            var refreshed = await _credentialVault.RefreshUseOnlyHandleAsync(context, current, ct);
            var completed = ValidateHandleAgainstContext(refreshed, context);
            if (completed.Failure is not null)
                return completed.Failure;

            failure = await CheckRefreshAuthorityAsync(adapter, context, grant, ct);
            if (failure is not null)
                return failure;

            if (completed.Handle!.IsExpiredAt(UtcNow()))
                return ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
                    ConnectorOperationOutcome.StaleCredential,
                    Error.Unauthorized(
                        "Connector.StaleCredential",
                        "Refreshed connector credential is still expired."
                    )
                );
            return ConnectorOperationResult.Success(completed.Handle);
        }
        finally
        {
            connectionLock.Release();
        }
    }

    private async Task<ConnectorOperationResult<IConnectorCredentialVaultHandle>?> CheckRefreshAuthorityAsync(
        IConnectorAdapter adapter,
        ConnectorOperationContext context,
        ConnectorRefreshGrant expected,
        CancellationToken ct
    )
    {
        var binding = await AuthorizeBindingAsync(context, ct);
        if (binding.Failure is not null)
            return binding.Failure;

        if (binding.Binding!.RefreshGrant != expected || !expected.Authorizes(context, UtcNow()))
            return RefreshDenied();

        return ValidateCapabilityAndVersion(adapter, context);
    }

    private DateTimeOffset UtcNow() => new(DateTime.SpecifyKind(_clock.UtcNow, DateTimeKind.Utc));

    private static ConnectorOperationResult<IConnectorCredentialVaultHandle> RefreshDenied() =>
        ConnectorOperationResult.Failure<IConnectorCredentialVaultHandle>(
            ConnectorOperationOutcome.UnauthorizedBinding,
            Error.Forbidden(
                "Connector.RefreshDenied",
                "The connection has no current refresh grant for this operation."
            )
        );
}
