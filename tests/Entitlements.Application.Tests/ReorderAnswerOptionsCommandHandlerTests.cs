using AstraFlow.Assertions;
using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Onboarding.ReorderAnswerOptions;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class ReorderAnswerOptionsCommandHandlerTests
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo =
        Substitute.For<IOnboardingAnswerOptionRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption = Substitute.For<IIdEncryptionService>();

    private ReorderAnswerOptionsCommandHandler CreateSut() =>
        new(_optionRepo, _unitOfWork, _idEncryption);

    [Fact]
    public async Task Handle_ValidExactOptionSet_ReordersAndSaves()
    {
        var questionId = Guid.NewGuid();
        var first = Option(questionId, sortOrder: 10);
        var second = Option(questionId, sortOrder: 20);

        _idEncryption.TryDecrypt("question").Returns(questionId);
        _idEncryption.TryDecrypt("first").Returns(first.Id);
        _idEncryption.TryDecrypt("second").Returns(second.Id);
        _optionRepo
            .GetTrackedByQuestionAsync(questionId, Arg.Any<CancellationToken>())
            .Returns([first, second]);

        var result = await CreateSut()
            .Handle(
                new ReorderAnswerOptionsCommand("question", ["second", "first"]),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeTrue();
        second.SortOrder.Should().Be(0);
        first.SortOrder.Should().Be(1);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DuplicateOptionIds_ReturnsValidationAndDoesNotSave()
    {
        var questionId = Guid.NewGuid();
        var optionId = Guid.NewGuid();

        _idEncryption.TryDecrypt("question").Returns(questionId);
        _idEncryption.TryDecrypt("same").Returns(optionId);

        var result = await CreateSut()
            .Handle(
                new ReorderAnswerOptionsCommand("question", ["same", "same"]),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("duplicate_option_id");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_MissingOrDeletedOption_ReturnsConflictAndDoesNotSave()
    {
        var questionId = Guid.NewGuid();
        var first = Option(questionId, sortOrder: 10);
        var missing = Guid.NewGuid();

        _idEncryption.TryDecrypt("question").Returns(questionId);
        _idEncryption.TryDecrypt("first").Returns(first.Id);
        _idEncryption.TryDecrypt("missing").Returns(missing);
        _optionRepo
            .GetTrackedByQuestionAsync(questionId, Arg.Any<CancellationToken>())
            .Returns([first]);

        var result = await CreateSut()
            .Handle(
                new ReorderAnswerOptionsCommand("question", ["first", "missing"]),
                CancellationToken.None
            );

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("option_order_mismatch");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static OnboardingAnswerOption Option(Guid questionId, int sortOrder) =>
        new()
        {
            Id = Guid.NewGuid(),
            OnboardingQuestionId = questionId,
            Value = $"option-{sortOrder}",
            LabelEn = $"Option {sortOrder}",
            LabelAr = $"Option {sortOrder}",
            SortOrder = sortOrder,
            IsActive = true,
        };
}
