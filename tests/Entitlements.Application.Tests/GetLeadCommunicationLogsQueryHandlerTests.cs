using Core.Application.Abstractions;
using Entitlements.Application.Queries.Leads.GetLeadCommunicationLogs;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AwesomeAssertions;
using NSubstitute;

namespace Entitlements.Application.Tests;

/// <summary>
/// This handler's fix (aceb8987 -- bare-catch Decrypt -> TryDecrypt, plus a Guid.Empty check)
/// shipped with zero test coverage, unlike its two sibling fixes in the same batch. These
/// tests close that gap so a future regression (reverting to a throwing Decrypt, or dropping
/// the Guid.Empty check) fails the suite instead of merging silently.
/// </summary>
public sealed class GetLeadCommunicationLogsQueryHandlerTests
{
    private readonly ILeadCommunicationLogRepository _repository = Substitute.For<ILeadCommunicationLogRepository>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();
    private readonly GetLeadCommunicationLogsQueryHandler _handler;

    public GetLeadCommunicationLogsQueryHandlerTests()
    {
        _handler = new GetLeadCommunicationLogsQueryHandler(_repository, _idEncryption);
    }

    [Fact]
    public async Task Handle_ValidLeadId_ReturnsMappedEncryptedLogs()
    {
        var leadId = Guid.NewGuid();
        var logId = Guid.NewGuid();
        _idEncryption.TryDecrypt("encrypted-lead-id").Returns(leadId);
        _idEncryption.Encrypt(logId).Returns("encrypted-log-id");
        _repository.GetByLeadIdAsync(leadId, Arg.Any<CancellationToken>()).Returns(new List<LeadCommunicationLog>
        {
            new()
            {
                Id = logId,
                LeadId = leadId,
                Subject = "Welcome",
                BodyHtml = "<p>Hi</p>",
                BodyText = "Hi",
                SentByAdminName = "Ada",
                SentAt = new DateTime(2026, 1, 1),
                Status = CommunicationLogStatus.Sent,
                TemplateKey = "initial-contact",
                RecipientEmail = "lead@example.test",
                RecipientName = "Lead Name",
            },
        });

        var result = await _handler.Handle(
            new GetLeadCommunicationLogsQuery("encrypted-lead-id"), CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().ContainSingle();
        var log = result.Value.Single();
        log.Id.Should().Be("encrypted-log-id");
        log.Subject.Should().Be("Welcome");
        log.Status.Should().Be(nameof(CommunicationLogStatus.Sent));
    }

    [Fact]
    public async Task Handle_UndecryptableLeadId_ReturnsValidationError_RepositoryNeverCalled()
    {
        _idEncryption.TryDecrypt("garbage").Returns((Guid?)null);

        var result = await _handler.Handle(new GetLeadCommunicationLogsQuery("garbage"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repository.DidNotReceive().GetByLeadIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DecryptedGuidEmpty_ReturnsValidationError_RepositoryNeverCalled()
    {
        // The fix added this check specifically: TryDecrypt wraps the same Decrypt() and
        // returning Guid.Empty (rather than throwing/null) is a distinct case it must also reject.
        _idEncryption.TryDecrypt("encrypts-to-empty-guid").Returns(Guid.Empty);

        var result = await _handler.Handle(
            new GetLeadCommunicationLogsQuery("encrypts-to-empty-guid"), CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        await _repository.DidNotReceive().GetByLeadIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }
}
