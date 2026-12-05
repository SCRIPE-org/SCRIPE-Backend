using System;
using AstraFlow.Assertions;
using Hrms.Application.Services;
using Xunit;

namespace Hrms.Application.Tests.Commands;

public class EgyptAnnualLeaveCalculatorTests
{
    private readonly EgyptAnnualLeaveCalculator _calculator = new();

    [Fact]
    public void Calculate_WhenServiceLessThanSixMonths_ShouldReturnZeroDaysAndRequireReview()
    {
        // Reference year 2026. Hire date: 2025-10-01 (3 months before Jan 1 2026).
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2025, 10, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(0);
        result.StatutoryDays.Should().Be(0);
        result.RequiresReview.Should().BeTrue();
        result.RuleApplied.Should().Contain("UnderSixMonths");
    }

    [Fact]
    public void Calculate_WhenServiceBetweenSixMonthsAndOneYear_ShouldReturn15Days()
    {
        // Reference year 2026. Hire date: 2025-05-01 (8 months of service by Jan 1 2026).
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2025, 5, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(15);
        result.StatutoryDays.Should().Be(15);
        result.RequiresReview.Should().BeFalse();
        result.RuleApplied.Should().Contain("SixMonthsToYear15");
    }

    [Fact]
    public void Calculate_WhenStandardServiceBetweenOneAndTenYears_ShouldReturn21Days()
    {
        // Reference year 2026. Hire date: 2022-01-01 (4 years service).
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2022, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(21);
        result.StatutoryDays.Should().Be(21);
        result.RuleApplied.Should().Contain("Standard21");
    }

    [Fact]
    public void Calculate_WhenTotalCreditedServiceTenYearsOrMore_ShouldReturn30Days()
    {
        // 4 years company + 6 years prior service = 10 years total
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2022, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 6,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(30);
        result.StatutoryDays.Should().Be(30);
        result.RuleApplied.Should().Contain("TenYearsService30");
    }

    [Fact]
    public void Calculate_WhenAgeFiftyOrAbove_ShouldReturn30DaysEvenWithLowService()
    {
        // Hire date: 2024-01-01 (2 years service), but age 51 in 2026
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2024, 1, 1),
            DateOfBirth: new DateOnly(1974, 3, 10),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(30);
        result.StatutoryDays.Should().Be(30);
        result.RuleApplied.Should().Contain("AgeFifty30");
    }

    [Fact]
    public void Calculate_WhenEmployeeHasVerifiedDisability_ShouldReturn45Days()
    {
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2024, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: true,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(45);
        result.StatutoryDays.Should().Be(45);
        result.RuleApplied.Should().Contain("Disability45");
    }

    [Fact]
    public void Calculate_WhenHazardousOrRemoteWork_ShouldAddSevenDays()
    {
        // Standard 21 days + 7 hazardous days = 28 days
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2022, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: true,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(28);
        result.StatutoryDays.Should().Be(28);
        result.RuleApplied.Should().Contain("HazardousPlus7");
    }

    [Fact]
    public void Calculate_WhenCompanyPolicyHigherThanStatutory_ShouldGrantHigherDays()
    {
        // Standard statutory is 21 days. Company policy offers 26 days.
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2022, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: 26
        );

        var result = _calculator.Calculate(input);

        result.StatutoryDays.Should().Be(21);
        result.EntitledDays.Should().Be(26);
        result.RuleApplied.Should().Contain("CompanyPolicyOverride");
    }

    [Fact]
    public void Calculate_WhenCompanyPolicyLowerThanStatutoryFloor_ShouldPreserveStatutoryFloor()
    {
        // Standard statutory is 21 days. Company policy attempts to give 14 days.
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2022, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: 14
        );

        var result = _calculator.Calculate(input);

        result.StatutoryDays.Should().Be(21);
        result.EntitledDays.Should().Be(21); // Floor preserved!
        result.RequiresReview.Should().BeTrue();
        result.ReviewReason.Should().Contain("cannot undercut statutory minimum floor");
    }

    [Fact]
    public void Calculate_WhenHireDateInFuture_ShouldReturnReview()
    {
        var input = new AnnualLeaveCalculationInput(
            HireDate: new DateOnly(2027, 1, 1),
            DateOfBirth: new DateOnly(1995, 5, 15),
            LeaveYear: 2026,
            PriorServiceYears: 0,
            HasVerifiedDisability: false,
            IsHazardousLocation: false,
            CompanyPolicyDaysOverride: null
        );

        var result = _calculator.Calculate(input);

        result.EntitledDays.Should().Be(0);
        result.RequiresReview.Should().BeTrue();
        result.ReviewReason.Should().Contain("is after calculation year");
    }
}
