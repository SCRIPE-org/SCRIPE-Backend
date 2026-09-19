using Core.Application.Abstractions;
using Entitlements.Application.Abstractions;
using Entitlements.Application.Commands.Onboarding.DeleteAnswerOption;
using Entitlements.Application.Commands.Onboarding.UpdateAnswerOption;
using Entitlements.Domain.Entities;
using Entitlements.Domain.Interfaces;
using AwesomeAssertions;
using NSubstitute;

namespace Entitlements.Application.Tests;

public sealed class AnswerOptionScopedMutationTests
{
    private readonly IOnboardingAnswerOptionRepository _optionRepo =
        Substitute.For<IOnboardingAnswerOptionRepository>();
    private readonly IEntitlementsUnitOfWork _unitOfWork =
        Substitute.For<IEntitlementsUnitOfWork>();
    private readonly IIdEncryptionService _idEncryption =
        Substitute.For<IIdEncryptionService>();

    [Fact]
    public async Task UpdateOption_WhenOptionBelongsToAnotherQuestion_ReturnsConflictAndDoesNotSave()
    {
        var routeQuestionId = Guid.NewGuid();
        var actualQuestionId = Guid.NewGuid();
        var option = Option(actualQuestionId);

        _idEncryption.TryDecrypt("route-question").Returns(routeQuestionId);
        _idEncryption.TryDecrypt("option").Returns(option.Id);
        _optionRepo.GetByIdAsync(option.Id, Arg.Any<CancellationToken>())
            .Returns(option);

        var sut = new UpdateAnswerOptionCommandHandler(_optionRepo, _unitOfWork, _idEncryption);

        var result = await sut.Handle(
            new UpdateAnswerOptionCommand(
                QuestionId: "route-question",
                OptionId: "option",
                Value: "new-value",
                LabelEn: "New value",
                LabelAr: "New value",
                SublabelEn: null,
                SublabelAr: null,
                IconKey: null,
                SignalWeight: 10,
                RelevanceBoost: 0),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("option_question_mismatch");
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DeleteOption_WhenOptionBelongsToAnotherQuestion_ReturnsConflictAndDoesNotDelete()
    {
        var routeQuestionId = Guid.NewGuid();
        var actualQuestionId = Guid.NewGuid();
        var option = Option(actualQuestionId);

        _idEncryption.TryDecrypt("route-question").Returns(routeQuestionId);
        _idEncryption.TryDecrypt("option").Returns(option.Id);
        _optionRepo.GetByIdAsync(option.Id, Arg.Any<CancellationToken>())
            .Returns(option);

        var sut = new DeleteAnswerOptionCommandHandler(_optionRepo, _unitOfWork, _idEncryption);

        var result = await sut.Handle(
            new DeleteAnswerOptionCommand("route-question", "option"),
            CancellationToken.None);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("option_question_mismatch");
        option.IsDeleted.Should().BeFalse();
        option.IsActive.Should().BeTrue();
        _optionRepo.DidNotReceive().Update(Arg.Any<OnboardingAnswerOption>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static OnboardingAnswerOption Option(Guid questionId) =>
        new()
        {
            Id = Guid.NewGuid(),
            OnboardingQuestionId = questionId,
            Value = "existing",
            LabelEn = "Existing",
            LabelAr = "Existing",
            SortOrder = 0,
            SignalWeight = 1,
            RelevanceBoost = 0,
            IsActive = true,
            IsDeleted = false,
        };
}
