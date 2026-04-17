using AutoMapper;
using Core.Application.Abstractions;
using Core.Application.Mapping;
using Entitlements.Domain.Entities;

namespace Entitlements.Application.Mapping;

/// <summary>
/// Entitlements module ID resolvers - inherit from Core base classes.
/// Each resolver specifies which property to encrypt for its entity.
/// </summary>
// ============ FEATURE ============
public class FeatureIdResolver : BaseIdResolver<Feature>
{
    public FeatureIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        Feature src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.Id);
}

// ============ EDITION ============
public class EditionIdResolver : BaseIdResolver<Edition>
{
    public EditionIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        Edition src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.Id);
}

public class EditionTenantIdResolver : BaseNullableIdResolver<Edition>
{
    public EditionTenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string? Resolve(
        Edition src,
        object dest,
        string? member,
        ResolutionContext ctx
    ) => EncryptNullableId(src.CreatedByTenantId);
}

// ============ EDITION FEATURE ============
public class EditionFeatureIdResolver : BaseIdResolver<EditionFeature>
{
    public EditionFeatureIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        EditionFeature src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.Id);
}

public class EditionFeatureFeatureIdResolver : BaseIdResolver<EditionFeature>
{
    public EditionFeatureFeatureIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        EditionFeature src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.FeatureId);
}

// ============ SUBSCRIPTION ============
public class SubscriptionIdResolver : BaseIdResolver<TenantSubscription>
{
    public SubscriptionIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TenantSubscription src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.Id);
}

public class SubscriptionTenantIdResolver : BaseIdResolver<TenantSubscription>
{
    public SubscriptionTenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TenantSubscription src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.TenantId);
}

public class SubscriptionEditionIdResolver : BaseIdResolver<TenantSubscription>
{
    public SubscriptionEditionIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TenantSubscription src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.EditionId);
}

// ============ FEATURE OVERRIDE ============
public class OverrideIdResolver : BaseIdResolver<TenantFeatureOverride>
{
    public OverrideIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TenantFeatureOverride src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.Id);
}

public class OverrideTenantIdResolver : BaseIdResolver<TenantFeatureOverride>
{
    public OverrideTenantIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TenantFeatureOverride src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.TenantId);
}

public class OverrideFeatureIdResolver : BaseIdResolver<TenantFeatureOverride>
{
    public OverrideFeatureIdResolver(IIdEncryptionService idEncryption)
        : base(idEncryption) { }

    public override string Resolve(
        TenantFeatureOverride src,
        object dest,
        string member,
        ResolutionContext ctx
    ) => EncryptId(src.FeatureId);
}

// ============ INVOICE ============
public class InvoiceIdResolver : BaseIdResolver<Invoice>
{
    public InvoiceIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string Resolve(Invoice src, object dest, string member, ResolutionContext ctx)
        => EncryptId(src.Id);
}

public class InvoiceTenantIdResolver : BaseIdResolver<Invoice>
{
    public InvoiceTenantIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string Resolve(Invoice src, object dest, string member, ResolutionContext ctx)
        => EncryptId(src.TenantId);
}

public class InvoiceSubscriptionIdResolver : BaseNullableIdResolver<Invoice>
{
    public InvoiceSubscriptionIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string? Resolve(Invoice src, object dest, string? member, ResolutionContext ctx)
        => EncryptNullableId(src.SubscriptionId);
}

// ============ INVOICE LINE ITEM ============
public class InvoiceLineItemIdResolver : BaseIdResolver<InvoiceLineItem>
{
    public InvoiceLineItemIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string Resolve(InvoiceLineItem src, object dest, string member, ResolutionContext ctx)
        => EncryptId(src.Id);
}

// ============ PAYMENT TRANSACTION ============
public class TransactionIdResolver : BaseIdResolver<PaymentTransaction>
{
    public TransactionIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string Resolve(PaymentTransaction src, object dest, string member, ResolutionContext ctx)
        => EncryptId(src.Id);
}

public class TransactionInvoiceIdResolver : BaseNullableIdResolver<PaymentTransaction>
{
    public TransactionInvoiceIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string? Resolve(PaymentTransaction src, object dest, string? member, ResolutionContext ctx)
        => EncryptNullableId(src.InvoiceId);
}

public class TransactionTenantIdResolver : BaseIdResolver<PaymentTransaction>
{
    public TransactionTenantIdResolver(IIdEncryptionService idEncryption) : base(idEncryption) { }
    public override string Resolve(PaymentTransaction src, object dest, string member, ResolutionContext ctx)
        => EncryptId(src.TenantId);
}
