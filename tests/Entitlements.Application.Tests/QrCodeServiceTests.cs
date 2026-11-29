using Core.Application.Abstractions;
using Entitlements.Infrastructure.Services;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class QrCodeServiceTests
{
    [Fact]
    public void GenerateDataUri_ShouldDelegateToCoreQrCodeGenerator()
    {
        var coreGenerator = Substitute.For<IQrCodeGenerator>();
        coreGenerator
            .GeneratePngDataUri("https://scripe.app/verify/123", 7)
            .Returns("data:image/png;base64,QUJDRA==");

        var sut = new QrCodeService(coreGenerator);

        var result = sut.GenerateDataUri("https://scripe.app/verify/123", 7);

        Assert.Equal("data:image/png;base64,QUJDRA==", result);
        coreGenerator.Received(1).GeneratePngDataUri("https://scripe.app/verify/123", 7);
    }

    [Fact]
    public void GenerateDataUri_WithDefaultPixelsPerModule_ShouldPassFive()
    {
        var coreGenerator = Substitute.For<IQrCodeGenerator>();
        coreGenerator
            .GeneratePngDataUri("ATH-00001", 5)
            .Returns("data:image/png;base64,AQID");

        var sut = new QrCodeService(coreGenerator);

        var result = sut.GenerateDataUri("ATH-00001");

        Assert.Equal("data:image/png;base64,AQID", result);
        coreGenerator.Received(1).GeneratePngDataUri("ATH-00001", 5);
    }
}
