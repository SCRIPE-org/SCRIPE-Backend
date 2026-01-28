using AutoMapper;
using Core.Application.Abstractions;
using Core.Domain.Primitives;

namespace Core.Application.Mapping;

/// <summary>
/// Base resolver for encrypting entity IDs. All modules should use this.
/// </summary>
public abstract class BaseIdResolver<TSource> : IValueResolver<TSource, object, string>
    where TSource : class
{
    protected readonly IIdEncryptionService IdEncryption;

    protected BaseIdResolver(IIdEncryptionService idEncryption)
    {
        IdEncryption = idEncryption;
    }

    public abstract string Resolve(
        TSource source,
        object destination,
        string destMember,
        ResolutionContext context
    );

    protected string EncryptId(Guid id) => IdEncryption.Encrypt(id);

    protected string? EncryptNullableId(Guid? id) =>
        id.HasValue ? IdEncryption.Encrypt(id.Value) : null;
}

/// <summary>
/// Base resolver for nullable ID properties.
/// </summary>
public abstract class BaseNullableIdResolver<TSource> : IValueResolver<TSource, object, string?>
    where TSource : class
{
    protected readonly IIdEncryptionService IdEncryption;

    protected BaseNullableIdResolver(IIdEncryptionService idEncryption)
    {
        IdEncryption = idEncryption;
    }

    public abstract string? Resolve(
        TSource source,
        object destination,
        string? destMember,
        ResolutionContext context
    );

    protected string EncryptId(Guid id) => IdEncryption.Encrypt(id);

    protected string? EncryptNullableId(Guid? id) =>
        id.HasValue ? IdEncryption.Encrypt(id.Value) : null;
}

/// <summary>
/// Ready-to-use resolver for any entity that implements IEntity&lt;Guid&gt;.
/// Use directly in mapping profiles without creating custom resolver.
/// </summary>
public class EntityIdResolver<TSource> : BaseIdResolver<TSource>
    where TSource : class, IEntity<Guid>
{
    public EntityIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TSource source,
        object destination,
        string destMember,
        ResolutionContext context
    ) => EncryptId(source.Id);
}
