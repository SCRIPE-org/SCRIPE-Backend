using AstraFlow.Mapper;
using AstraFlow.Mapper.Conventions;

namespace Core.Application.Mapping.Resolvers;

/// <summary>
/// Convention value resolver that wraps AstraFlow's <see cref="SecureIdMapper.Encrypt(Guid?)"/>
/// method for reuse across all convention mapping profiles.
///
/// <para>
/// Use in any <see cref="ConventionMappingProfile"/> like:
/// <code>
/// ForMember(d => d.Id, m => m.ConvertUsing&lt;SecureIdEncryptResolver, Guid?&gt;())
/// </code>
/// </para>
/// </summary>
public sealed class SecureIdEncryptResolver : IConventionValueResolver<Guid?, string?>
{
    private readonly SecureIdMapper _ids;

    /// <summary>Creates a resolver backed by the SCRIPE secure ID mapper.</summary>
    public SecureIdEncryptResolver(SecureIdMapper ids)
    {
        _ids = ids;
    }

    /// <inheritdoc />
    public string? Resolve(Guid? source) =>
        source.HasValue ? _ids.Encrypt(source.Value) : null;
}

/// <summary>
/// Overload for non-nullable <see cref="Guid"/> source IDs.
/// </summary>
public sealed class SecureIdEncryptNonNullableResolver : IConventionValueResolver<Guid, string?>
{
    private readonly SecureIdMapper _ids;

    public SecureIdEncryptNonNullableResolver(SecureIdMapper ids)
    {
        _ids = ids;
    }

    /// <inheritdoc />
    public string? Resolve(Guid source) => _ids.Encrypt(source);
}
