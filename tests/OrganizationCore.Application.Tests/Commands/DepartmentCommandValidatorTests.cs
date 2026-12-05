using AstraFlow.Assertions;
using OrganizationCore.Application.Commands;

namespace OrganizationCore.Application.Tests.Commands;

public sealed class DepartmentCommandValidatorTests
{
    private readonly CreateDepartmentCommandValidator _createValidator = new();
    private readonly UpdateDepartmentCommandValidator _updateValidator = new();

    [Fact]
    public void CreateValidator_ShouldPass_ForLegacyNameOnlyCommand()
    {
        var command = new CreateDepartmentCommand("Test Department", "enc-branch", null);
        var result = _createValidator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Fact]
    public void CreateValidator_ShouldPass_ForBilingualCommandWithValidCode()
    {
        var command = new CreateDepartmentCommand(
            "Engineering",
            "enc-branch",
            null,
            Code: "ENG_01-A",
            NameEn: "Engineering",
            NameAr: "الهندسة",
            Description: "Main engineering team",
            IsActive: true
        );

        var result = _createValidator.Validate(command);
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("-ENG")]
    [InlineData("ENG 01")]
    [InlineData("ENG@01")]
    public void CreateValidator_ShouldFail_WhenCodeIsInvalidOrEmptyWithBilingualNames(
        string invalidCode
    )
    {
        var command = new CreateDepartmentCommand(
            "Engineering",
            "enc-branch",
            null,
            Code: invalidCode,
            NameEn: "Engineering",
            NameAr: "الهندسة"
        );

        var result = _createValidator.Validate(command);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void CreateValidator_ShouldFail_WhenCodeIsMissingWithBilingualNames()
    {
        var command = new CreateDepartmentCommand(
            "Engineering",
            "enc-branch",
            null,
            Code: null,
            NameEn: "Engineering",
            NameAr: "الهندسة"
        );

        var result = _createValidator.Validate(command);
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public void UpdateValidator_ShouldFail_WhenCodeIsInvalid()
    {
        var command = new UpdateDepartmentCommand(
            "enc-id",
            "Engineering",
            "enc-branch",
            null,
            Code: "BAD CODE!",
            NameEn: "Engineering",
            NameAr: "الهندسة"
        );

        var result = _updateValidator.Validate(command);
        result.IsValid.Should().BeFalse();
    }
}
