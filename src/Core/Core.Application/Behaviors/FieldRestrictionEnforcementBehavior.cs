using System.Reflection;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;

namespace Core.Application.Behaviors;

/// <summary>
/// AstraFlow pipeline behavior that enforces field-level security (FLS) on the write path.
/// Closes the P0 finding in <c>SCRIPE_FieldLevelSecurity_Write_Path_Finding.md</c>: FLS was
/// enforced only on reads (<c>FieldProjectionMiddleware</c>), so a caller forbidden to read a
/// field could still write it. Commands opt-in by implementing either
/// <see cref="IHasRestrictableFields"/> or <see cref="IBlanketRestrictedWrite"/> -- a command
/// implementing neither is untouched by this behavior, exactly mirroring how
/// <see cref="FeatureCheckBehavior{TRequest,TResponse}"/> no-ops for requests that don't
/// implement <see cref="IRequireFeature"/>.
///
/// <para>
/// <b>Reject, never strip.</b> Per the finding's Â§8.4, a silently-stripped write would let a
/// client believe its save succeeded exactly as submitted. This behavior always fails the whole
/// request instead, and the error names only the resource -- never the restricted field's name
/// or value (finding Â§8.4's wording, repeated here deliberately).
/// </para>
///
/// <para>
/// <b>Known limitation -- documented, not hidden.</b> For <see cref="IHasRestrictableFields"/>,
/// a property whose restricted value happens to equal that property's CLR default (e.g. a caller
/// explicitly sends <c>0</c> for a <c>decimal</c> field that is also the type's default, or
/// explicitly sends <c>false</c> for a restricted <c>bool</c>) is indistinguishable from "not
/// sent" by this check and will NOT be blocked. This mirrors the accidental protection
/// <c>UpdateAdminCommandHandler</c>'s own <c>!= null</c> guards already have today (finding Â§4a)
/// -- it is a real, narrow gap, not a claim of full coverage.
/// </para>
/// </summary>
/// <typeparam name="TRequest">The request type</typeparam>
/// <typeparam name="TResponse">The response type (must be Result or Result&lt;T&gt;)</typeparam>
/// <summary>
/// Represents the FieldRestrictionEnforcementBehavior type.
/// </summary>
public sealed class FieldRestrictionEnforcementBehavior<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IRestrictedFieldsResolver _restrictedFieldsResolver;
    private readonly ILocalizer _localizer;

    public FieldRestrictionEnforcementBehavior(
        IRestrictedFieldsResolver restrictedFieldsResolver,
        ILocalizer localizer
    )
    {
        _restrictedFieldsResolver = restrictedFieldsResolver;
        _localizer = localizer;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        // Only enforce for requests that opt-in via one of the two marker interfaces.
        string resource;
        var isBlanket = false;

        if (request is IBlanketRestrictedWrite blanketRequest)
        {
            resource = blanketRequest.RestrictableResource;
            isBlanket = true;
        }
        else if (request is IHasRestrictableFields fieldRequest)
        {
            resource = fieldRequest.RestrictableResource;
        }
        else
        {
            return await next();
        }

        var restrictedFields = await _restrictedFieldsResolver.GetRestrictedFieldsAsync(
            resource,
            cancellationToken
        );

        // Covers both "resource has no restriction configured" (the overwhelmingly common case)
        // and "caller is the system-protected admin" (already handled inside the resolver).
        if (restrictedFields.Count == 0)
        {
            return await next();
        }

        if (isBlanket)
        {
            // Full-replace-with-omission-clears shape: no per-property signal exists at all, so
            // any restriction configured on the resource means refuse the entire write.
            return CreateFailureResult(BuildForbiddenError(resource));
        }

        foreach (
            var property in typeof(TRequest).GetProperties(
                BindingFlags.Public | BindingFlags.Instance
            )
        )
        {
            if (!property.CanRead)
            {
                continue;
            }

            if (!restrictedFields.Contains(property.Name))
            {
                continue;
            }

            var value = property.GetValue(request);
            var defaultValue = property.PropertyType.IsValueType
                ? Activator.CreateInstance(property.PropertyType)
                : null;

            if (!Equals(value, defaultValue))
            {
                return CreateFailureResult(BuildForbiddenError(resource));
            }
        }

        return await next();
    }

    /// <summary>
    /// Names the resource only, per finding Â§8.4 -- never the specific field or its value.
    /// </summary>
    private Error BuildForbiddenError(string resource) =>
        Error.Forbidden(
            ErrorCodes.FieldRestricted,
            _localizer["field.restrictedWrite", new { resource }]
        );

    // Reflection pattern reused verbatim from FeatureCheckBehavior.CreateFailureResult.
    private static TResponse CreateFailureResult(Error error)
    {
        if (typeof(TResponse) == typeof(Result))
        {
            return (TResponse)(object)Result.Failure(error);
        }

        var resultType = typeof(TResponse);
        if (
            resultType.IsGenericType
            && resultType.GetGenericTypeDefinition() == typeof(Result<>)
        )
        {
            var valueType = resultType.GetGenericArguments()[0];
            var failureMethod = typeof(Result)
                .GetMethod(nameof(Result.Failure), 1, [typeof(Error)])!
                .MakeGenericMethod(valueType);
            return (TResponse)failureMethod.Invoke(null, [error])!;
        }

        return (TResponse)(object)Result.Failure(error);
    }
}
