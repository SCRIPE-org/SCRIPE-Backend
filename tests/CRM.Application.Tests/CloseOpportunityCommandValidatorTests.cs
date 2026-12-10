using CRM.Application.Commands.Opportunities;
using CRM.Domain.Enums;
using FluentValidation.TestHelper;
using Xunit;

namespace CRM.Application.Tests;

public class CloseOpportunityCommandValidatorTests
{
    private readonly CloseOpportunityCommandValidator _validator = new();

    [Fact]
    public void Validate_WithValidWonCommand_ShouldNotHaveErrors()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_opp_123",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Customer signed annual contract",
            ExpectedRowVersion: "AAAAAAAAB9c=",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_WithValidLostCommand_ShouldNotHaveErrors()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_opp_123",
            Outcome: OpportunityStatus.Lost,
            LossReasonCode: "pricing",
            ExpectedRowVersion: "AAAAAAAAB9c=",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public void Validate_MissingExpectedRowVersion_ShouldFailValidation()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_opp_123",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Deal finalized",
            ExpectedRowVersion: "",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.ExpectedRowVersion);
    }

    [Fact]
    public void Validate_LostWithCompetitorReason_WithoutCompetitorName_ShouldFailValidation()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_opp_123",
            Outcome: OpportunityStatus.Lost,
            LossReasonCode: "competitor",
            CompetitorName: null,
            ExpectedRowVersion: "AAAAAAAAB9c=",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.CompetitorName);
    }

    [Fact]
    public void Validate_LostWithCompetitorReason_WithCompetitorName_ShouldPassValidation()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_opp_123",
            Outcome: OpportunityStatus.Lost,
            LossReasonCode: "competitor",
            CompetitorName: "Rival Corp",
            ExpectedRowVersion: "AAAAAAAAB9c=",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.CompetitorName);
    }

    [Fact]
    public void Validate_WonWithoutCloseNotes_ShouldPassValidator_BecauseHandlerEnforcesTenantSetting()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "enc_opp_123",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "",
            ExpectedRowVersion: "AAAAAAAAB9c=",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldNotHaveValidationErrorFor(x => x.CloseNotes);
    }

    [Fact]
    public void Validate_MissingOpportunityId_ShouldFailValidation()
    {
        var command = new CloseOpportunityCommand(
            OpportunityId: "",
            Outcome: OpportunityStatus.Won,
            CloseNotes: "Contract signed",
            ExpectedRowVersion: "AAAAAAAAB9c=",
            IdempotencyKey: "test-idempotency-key-12345"
        );

        var result = _validator.TestValidate(command);

        result.ShouldHaveValidationErrorFor(x => x.OpportunityId);
    }
}
