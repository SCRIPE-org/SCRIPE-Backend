using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.SignupContent.CreateSignupCustomerLogo;
using Entitlements.Application.Commands.SignupContent.CreateSignupTrustMark;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

public class SignupContentCommandHandlerTests
{
    private readonly ISignupCustomerLogoRepository _logoRepo =
        Substitute.For<ISignupCustomerLogoRepository>();
    private readonly ISignupTrustMarkRepository _trustMarkRepo =
        Substitute.For<ISignupTrustMarkRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    [Fact]
    public async Task CreateCustomerLogo_UnsafeAssetUrl_ReturnsValidationFailure()
    {
        var sut = new CreateSignupCustomerLogoCommandHandler(_logoRepo, _unitOfWork, _idEncryption);

        var result = await sut.Handle(
            new CreateSignupCustomerLogoCommand(
                Key: "bank-one",
                Name: "Bank One",
                AssetUrl: "javascript:alert(1)",
                IsRealData: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("asset_url_invalid");
        await _logoRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task CreateCustomerLogo_HttpsAssetUrl_PersistsNormalizedLogo()
    {
        _logoRepo
            .GetByKeyAsync("bank-one", Arg.Any<CancellationToken>())
            .Returns((SignupCustomerLogo?)null);
        _logoRepo
            .GetActiveAsync(false, Arg.Any<CancellationToken>())
            .Returns(new List<SignupCustomerLogo>());
        _idEncryption.Encrypt(Arg.Any<Guid>()).Returns("enc-logo-id");

        var sut = new CreateSignupCustomerLogoCommandHandler(_logoRepo, _unitOfWork, _idEncryption);

        var result = await sut.Handle(
            new CreateSignupCustomerLogoCommand(
                Key: " Bank-One ",
                Name: " Bank One ",
                AssetUrl: "https://cdn.scripe.test/logos/bank-one.svg",
                IsRealData: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be("enc-logo-id");
        await _logoRepo
            .Received(1)
            .AddAsync(
                Arg.Is<SignupCustomerLogo>(logo =>
                    logo.Key == "bank-one"
                    && logo.Name == "Bank One"
                    && logo.AssetUrl == "https://cdn.scripe.test/logos/bank-one.svg"
                    && logo.IsRealData
                ),
                Arg.Any<CancellationToken>()
            );
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateTrustMark_UnsafeOptionalAssetUrl_ReturnsValidationFailure()
    {
        var sut = new CreateSignupTrustMarkCommandHandler(
            _trustMarkRepo,
            _unitOfWork,
            _idEncryption
        );

        var result = await sut.Handle(
            new CreateSignupTrustMarkCommand(
                Key: "soc2",
                Kind: "Compliance",
                LabelEn: "SOC 2",
                LabelAr: "SOC 2",
                IconKey: "shield",
                AssetUrl: "data:image/svg+xml;base64,PHN2Zy8+",
                IsRealData: true
            ),
            CancellationToken.None
        );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("asset_url_invalid");
        await _trustMarkRepo.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _unitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }
}
