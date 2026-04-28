using Entitlements.Domain.Entities;

namespace TestCommon.Builders;

/// <summary>
/// Fluent builder for creating Edition test entities.
/// Usage: new EditionBuilder().WithName("Pro").WithGracePeriod(14).Build()
/// </summary>
public class EditionBuilder
{
    private Guid _id = Guid.NewGuid();
    private string _name = "Standard";
    private string _displayNameEn = "Standard Plan";
    private string _displayNameAr = "الخطة القياسية";
    private bool _isActive = true;
    private bool _isFree;
    private int _sortOrder;
    private int _gracePeriodDays = 7;
    private bool _allowSelfService = true;
    private bool _isRecommended;

    public EditionBuilder WithId(Guid id) { _id = id; return this; }
    public EditionBuilder WithName(string name) { _name = name; _displayNameEn = name; return this; }
    public EditionBuilder WithDisplayNames(string en, string ar) { _displayNameEn = en; _displayNameAr = ar; return this; }
    public EditionBuilder Free() { _isFree = true; return this; }
    public EditionBuilder Inactive() { _isActive = false; return this; }
    public EditionBuilder WithGracePeriod(int days) { _gracePeriodDays = days; return this; }
    public EditionBuilder WithSortOrder(int order) { _sortOrder = order; return this; }
    public EditionBuilder SelfService(bool enabled = true) { _allowSelfService = enabled; return this; }
    public EditionBuilder Recommended() { _isRecommended = true; return this; }

    public Edition Build()
    {
        return new Edition
        {
            Id = _id,
            Name = _name,
            DisplayNameEn = _displayNameEn,
            DisplayNameAr = _displayNameAr,
            IsActive = _isActive,
            GracePeriodDays = _gracePeriodDays,
            IsSelfServiceEnabled = _allowSelfService,
            CreatedAt = DateTime.UtcNow,
        };
    }
}
