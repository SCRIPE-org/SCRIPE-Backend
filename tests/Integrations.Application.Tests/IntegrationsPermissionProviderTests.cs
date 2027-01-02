using Integrations.Infrastructure.Providers;

namespace Integrations.Application.Tests;

public sealed class IntegrationsPermissionProviderTests
{
    [Theory]
    [InlineData("integrations.view", "View Integrations", "عرض التكاملات", "عرض قائمة التكاملات ومعلوماتها الأساسية.")]
    [InlineData("integrations.create", "Create Integration", "إنشاء تكامل", "إنشاء سجل تكامل جديد.")]
    [InlineData("integrations.update", "Update Integration", "تعديل تكامل", "تعديل تفاصيل تكامل موجود.")]
    [InlineData("integrations.delete", "Delete Integration", "حذف تكامل", "حذف سجل التكامل دون إزالته نهائيًا.")]
    public void IntegrationScopesExposeCanonicalArabicCopy(
        string code,
        string englishName,
        string arabicName,
        string arabicDescription
    )
    {
        var permissions = new IntegrationsPermissionProvider().GetPermissions();
        var permission = Assert.Single(permissions, item => item.Code == code);

        Assert.Equal(englishName, permission.NameEn);
        Assert.Equal(arabicName, permission.NameAr);
        Assert.Equal(arabicDescription, permission.DescriptionAr);
        Assert.Equal("Integrations", permission.RequiredModule);
        Assert.Equal("Integrations.Enabled", permission.RequiredFeature);
    }
}
