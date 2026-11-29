using AstraFlow.Mediator;
using Core.Application.Common;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="RebindOptionSetCommand"/> (P-4) -- moves an already-bound field version to a
/// different published option-set version. This is the only way a field ever follows a set's newer
/// item list, since publishing a set version never moves anything on its own.
///
/// <para>
/// Same shared applier as the bind path, with <c>expectAlreadyBound: true</c>, so a rebind on an
/// unbound field is refused rather than quietly acting as a first bind.
/// </para>
/// </summary>
public sealed class RebindOptionSetCommandHandler
    : IRequestHandler<RebindOptionSetCommand, Result<OptionSetBindingResult>>
{
    private readonly OptionSetBindingApplier _applier;

    public RebindOptionSetCommandHandler(OptionSetBindingApplier applier)
    {
        _applier = applier;
    }

    public Task<Result<OptionSetBindingResult>> Handle(
        RebindOptionSetCommand request,
        CancellationToken ct
    ) =>
        _applier.ApplyAsync(
            request.FieldVersionId,
            request.OptionSetVersionId,
            expectAlreadyBound: true,
            ct
        );
}
