using Core.Application.Abstractions;
using Core.Application.Localization;

namespace AuthorizationGates.Tests;

/// <summary>
/// Returns each key unchanged. These tests assert on <c>Error.Code</c>, never on message text,
/// so a passthrough keeps the assertions about the guard rather than about a resource file.
/// </summary>
internal sealed class PassthroughLocalizer : ILocalizer
{
    public string this[string key] => key;

    public string this[string key, object args] => key;

    public string Entity(string entityName) => entityName;

    public string NotFound(string entityName) => $"{entityName} not found";

    public string AlreadyExists(string entityName) => $"{entityName} already exists";

    public string Required(string fieldName) => $"{fieldName} is required";

    public string InvalidFormat(string fieldName) => $"{fieldName} format is invalid";

    public string CreateSuccess(string entityName) => $"{entityName} created successfully";

    public string UpdateSuccess(string entityName) => $"{entityName} updated successfully";

    public string DeleteSuccess(string entityName) => $"{entityName} deleted successfully";

    public string Plural(string key, int count, object? args = null) => key;

    public string CurrentLanguage => "en";
}

/// <summary>
/// Trivial Guid round-trip, no real encryption. Matches the shape the CustomFields integration
/// suites already use so an encrypted id in a test is just the Guid's string form.
/// </summary>
internal sealed class FakeIdEncryptionService : IIdEncryptionService
{
    public string Encrypt(Guid id) => id.ToString();

    public Guid Decrypt(string encryptedId) => Guid.Parse(encryptedId);

    public Guid? TryDecrypt(string encryptedId) =>
        Guid.TryParse(encryptedId, out var id) ? id : null;

    public string EncryptInt(int id) => id.ToString();

    public int DecryptInt(string encryptedId) => int.Parse(encryptedId);

    public string EncryptString(string plainText) => plainText;

    public string DecryptString(string encryptedText) => encryptedText;
}

/// <summary>
/// A registry of two entity types owned by two different modules, which is what makes the
/// cross-permission case testable: holding <c>message-templates.view</c> must not open
/// <c>contact.person</c>, and the two keys here are what a caller can hold the wrong one of.
/// </summary>
internal sealed class TwoModuleEntityTypeRegistry : IEntityTypeRegistry
{
    /// <summary>Owned by Contacts, guarded by the <c>contact-people</c> resource.</summary>
    public const string ContactPersonKey = "contacts.person";

    /// <summary>The permission resource guarding <see cref="ContactPersonKey"/>.</summary>
    public const string ContactPersonResource = "person-profiles";

    /// <summary>Owned by Communication, guarded by the <c>message-templates</c> resource.</summary>
    public const string MessageTemplateKey = "communication.message-template";

    /// <summary>The permission resource guarding <see cref="MessageTemplateKey"/>.</summary>
    public const string MessageTemplateResource = "message-templates";

    private static readonly EntityTypeItem ContactPerson = new(
        ContactPersonKey,
        "Contacts",
        "Contact Person",
        "الشخص",
        ContactPersonResource
    );

    private static readonly EntityTypeItem MessageTemplate = new(
        MessageTemplateKey,
        "Communication",
        "Message Template",
        "قالب الرسالة",
        MessageTemplateResource
    );

    public void Register(
        string key,
        string owningModule,
        string displayNameEn,
        string displayNameAr,
        string permissionResource,
        bool hasFrontendScreen = true
    )
    {
        // No-op: the two entries are fixed at construction; nothing under test calls Register.
    }

    public bool IsRegistered(string key) => Get(key) is not null;

    public EntityTypeItem? Get(string key) =>
        key switch
        {
            ContactPersonKey => ContactPerson,
            MessageTemplateKey => MessageTemplate,
            _ => null,
        };

    public IReadOnlyList<EntityTypeItem> GetAll() => new[] { MessageTemplate, ContactPerson };
}

/// <summary>
/// An existence registry that models the one property the tenant-isolation gate depends on:
/// a row belongs to exactly one tenant, and asking for it under any other tenant answers "no".
///
/// <para>
/// This is the production contract, not a convenience. <c>IEntityExistenceChecker</c>
/// implementations query through their module's tenant-filtered DbContext, so a row seeded in
/// tenant A genuinely is invisible when the same id is looked up under tenant B. Encoding that
/// here is what lets a handler-level test prove the handler forwards the CALLER's tenant into
/// the check rather than a null or the row's own -- the substantive question, and the one a
/// blanket-permissive fake could never ask.
/// </para>
/// </summary>
internal sealed class TenantScopedEntityExistenceRegistry : IEntityExistenceRegistry
{
    private readonly Dictionary<(string Key, Guid Id), Guid?> _rows = [];

    /// <summary>Seeds one row of <paramref name="entityTypeKey"/> owned by <paramref name="tenantId"/>.</summary>
    public TenantScopedEntityExistenceRegistry WithRow(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId
    )
    {
        _rows[(entityTypeKey, entityId)] = tenantId;
        return this;
    }

    /// <summary>Every (tenant, id) pair this registry was asked about, in call order.</summary>
    public List<(Guid? TenantId, Guid EntityId)> Queries { get; } = [];

    public Task<bool> ExistsAsync(
        string entityTypeKey,
        Guid entityId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        Queries.Add((tenantId, entityId));

        var found =
            _rows.TryGetValue((entityTypeKey, entityId), out var owner) && owner == tenantId;
        return Task.FromResult(found);
    }

    public bool CanAnswerFor(string entityTypeKey) => _rows.Keys.Any(k => k.Key == entityTypeKey);

    public Task<IReadOnlySet<Guid>> ExistsBatchAsync(
        string entityTypeKey,
        IReadOnlyCollection<Guid> entityIds,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        var hits = new HashSet<Guid>();
        foreach (var id in entityIds)
        {
            Queries.Add((tenantId, id));
            if (_rows.TryGetValue((entityTypeKey, id), out var owner) && owner == tenantId)
            {
                hits.Add(id);
            }
        }

        return Task.FromResult<IReadOnlySet<Guid>>(hits);
    }
}
