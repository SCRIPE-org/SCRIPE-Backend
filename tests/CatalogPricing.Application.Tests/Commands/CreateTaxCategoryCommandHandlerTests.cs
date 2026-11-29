using CatalogPricing.Application.Abstractions;
using CatalogPricing.Application.Commands;
using CatalogPricing.Domain.Entities;
using CatalogPricing.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Localization;
using Microsoft.Extensions.Logging;

namespace CatalogPricing.Application.Tests.Commands;

public sealed class CreateTaxCategoryCommandHandlerTests
{
    [Fact]
    public async Task Handle_AuthorizedValidInput_CreatesActiveTenantTaxCategory()
    {
        var tenantId = Guid.NewGuid();
        var taxes = Substitute.For<ITaxCategoryRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<ILocalizer>();
        currentUser.EffectiveTenantId.Returns(tenantId);
        currentUser.HasPermission("catalog-pricing.apply-discount-tax.manage").Returns(true);
        taxes.CodeExistsAsync("VAT14", Arg.Any<CancellationToken>()).Returns(false);
        ids.Encrypt(Arg.Any<Guid>()).Returns(call => call.Arg<Guid>().ToString("N"));
        localizer[Arg.Any<string>()].Returns("localized");
        unitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>()).Returns(1);
        var handler = new CreateTaxCategoryCommandHandler(
            taxes,
            unitOfWork,
            currentUser,
            ids,
            localizer,
            Substitute.For<ILogger<CreateTaxCategoryCommandHandler>>()
        );

        var result = await handler.Handle(
            new CreateTaxCategoryCommand("VAT", "vat14", .14m, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Code.Should().Be("VAT14");
        result.Value.RatePercentage.Should().Be(.14m);
        await taxes
            .Received(1)
            .AddAsync(
                Arg.Is<TaxCategory>(tax =>
                    tax.TenantId == tenantId
                    && tax.Status == TaxCategoryStatus.Active
                    && tax.Code == "VAT14"
                ),
                Arg.Any<CancellationToken>()
            );
    }

    [Fact]
    public async Task Handle_WithoutTaxPermission_FailsBeforeWriting()
    {
        var taxes = Substitute.For<ITaxCategoryRepository>();
        var unitOfWork = Substitute.For<ICatalogPricingUnitOfWork>();
        var currentUser = Substitute.For<ICurrentUser>();
        var ids = Substitute.For<IIdEncryptionService>();
        var localizer = Substitute.For<ILocalizer>();
        currentUser.EffectiveTenantId.Returns(Guid.NewGuid());
        currentUser.HasPermission(Arg.Any<string>()).Returns(false);
        localizer[Arg.Any<string>()].Returns("localized");
        var handler = new CreateTaxCategoryCommandHandler(
            taxes,
            unitOfWork,
            currentUser,
            ids,
            localizer,
            Substitute.For<ILogger<CreateTaxCategoryCommandHandler>>()
        );

        var result = await handler.Handle(
            new CreateTaxCategoryCommand("VAT", "VAT14", .14m, false),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        await taxes.DidNotReceive().AddAsync(Arg.Any<TaxCategory>(), Arg.Any<CancellationToken>());
    }
}
