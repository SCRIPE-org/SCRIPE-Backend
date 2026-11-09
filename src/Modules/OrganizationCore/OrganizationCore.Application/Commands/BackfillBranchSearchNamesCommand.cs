using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Idempotency;
using Core.Application.Localization;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Commands;

/// <summary>Operator-invoked, bounded backfill for the OrganizationCore branch search projection.</summary>
public sealed record BackfillBranchSearchNamesCommand(int BatchSize)
    : ICommand<int>,
        IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
}

public sealed class BackfillBranchSearchNamesCommandHandler(
    IBranchRepository branches,
    ICurrentUser currentUser
) : IRequestHandler<BackfillBranchSearchNamesCommand, Result<int>>
{
    public async Task<Result<int>> Handle(
        BackfillBranchSearchNamesCommand request,
        CancellationToken ct
    )
    {
        if (!currentUser.IsSuperAdmin)
        {
            return Error.Forbidden(
                ErrorCodes.TenantAccessDenied,
                "Only a platform operator can backfill branch search keys."
            );
        }

        if (request.BatchSize is < 1 or > 500)
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Batch size must be between 1 and 500."
            );
        }

        var updated = await branches.BackfillNormalizedSearchNamesAsync(request.BatchSize, ct);
        return Result<int>.Success(updated);
    }
}
