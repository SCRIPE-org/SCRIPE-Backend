using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using AwesomeAssertions;
using Communication.Application.Commands;
using Core.Application.Abstractions;
using NSubstitute;
using Xunit;

namespace Communication.Application.Tests;

/// <summary>
/// UploadEmailAttachmentCommandHandler saves the file via IFileService but —
/// before this handler was wired up — never told the Media module about it,
/// so CanAccessFileQuery had no MediaFile row to find (F-100/Gap 1). It now
/// registers the saved file through IMediaFileRegistrar, scoped to the
/// uploading tenant (an email attachment is never meant to be anonymously or
/// cross-tenant visible, unlike a tenant branding logo).
/// </summary>
public sealed class UploadEmailAttachmentCommandHandlerTests
{
    private readonly IFileService _fileService = Substitute.For<IFileService>();
    private readonly IMediaFileRegistrar _mediaFileRegistrar =
        Substitute.For<IMediaFileRegistrar>();
    private readonly ICurrentUser _currentUser = Substitute.For<ICurrentUser>();
    private readonly UploadEmailAttachmentCommandHandler _handler;

    public UploadEmailAttachmentCommandHandlerTests()
    {
        _handler = new UploadEmailAttachmentCommandHandler(
            _fileService,
            _mediaFileRegistrar,
            _currentUser
        );
    }

    [Fact]
    public async Task Handle_RegistersTheSavedAttachment_ScopedToTheCallersTenant()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        _currentUser.EffectiveTenantId.Returns(tenantId);

        const string url = "/api/files/email-attachments/abcd1234_invoice.pdf";
        _fileService.GenerateUniqueFileName("invoice.pdf").Returns("abcd1234_invoice.pdf");
        _fileService
            .SaveFileAsync(
                Arg.Any<Stream>(),
                "invoice.pdf",
                "email-attachments",
                "abcd1234_invoice.pdf",
                Arg.Any<CancellationToken>()
            )
            .Returns(url);

        MediaFileRegistration? captured = null;
        await _mediaFileRegistrar.RegisterAsync(
            Arg.Do<MediaFileRegistration>(r => captured = r),
            Arg.Any<CancellationToken>()
        );

        var command = new UploadEmailAttachmentCommand(
            "invoice.pdf",
            4096,
            "application/pdf",
            new MemoryStream(new byte[] { 1, 2, 3 })
        );

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Url.Should().Be(url);

        captured
            .Should()
            .NotBeNull("the saved attachment must be registered so CanAccessFileQuery can find it");
        captured!.PublicUrl.Should().Be(url);
        captured.ContentType.Should().Be("application/pdf");
        captured.Size.Should().Be(4096);
        captured.TenantId.Should().Be(tenantId);
    }
}
