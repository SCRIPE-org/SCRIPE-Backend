using AstraFlow.Mediator;
using Core.Application.Common;

namespace CustomFields.Application.OptionSets;

/// <summary>
/// Handler for <see cref="BindOptionSetCommand"/> (P-4) -- the FIRST binding of a field version to a
/// published option-set version.
///
/// <para>
/// All the work is in <see cref="OptionSetBindingApplier"/>, shared with the rebind path so the two
/// cannot drift. This handler exists to fix one thing: <c>expectAlreadyBound: false</c>, so a bind
/// refuses on an already-bound field rather than silently performing a rebind -- the operation that
/// can deactivate options a tenant is already using.
/// </para>
/// </summary>
public sealed class BindOptionSetCommandHandler
    : IRequestHandler<BindOptionSetCommand, Result<OptionSetBindingResult>>
{
    private readonly OptionSetBindingApplier _applier;

    public BindOptionSetCommandHandler(OptionSetBindingApplier applier)
    {
        _applier = applier;
    }

    public Task<Result<OptionSetBindingResult>> Handle(
        BindOptionSetCommand request,
        CancellationToken ct
    ) =>
        _applier.ApplyAsync(
            request.FieldVersionId,
            request.OptionSetVersionId,
            expectAlreadyBound: false,
            ct
        );
}
