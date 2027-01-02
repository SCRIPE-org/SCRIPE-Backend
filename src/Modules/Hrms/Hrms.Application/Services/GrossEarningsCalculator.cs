using Hrms.Domain.Entities;
using Hrms.Domain.Enums;

namespace Hrms.Application.Services;

/// <summary>
/// Domain service calculating gross remuneration from factual HR compensation, attendance, and component records.
/// Enforces the Wage Basis Non-Normalization Law and strict non-payroll boundary.
/// </summary>
public class GrossEarningsCalculator : IGrossEarningsCalculator
{
    public GrossEarningsCalculationResult Calculate(
        StaffMember staff,
        IReadOnlyList<CompensationRecord> compensationRecords,
        IReadOnlyList<CompensationComponent> components,
        IReadOnlyList<AttendanceRecord> attendanceRecords,
        DateOnly periodStart,
        DateOnly periodEnd,
        Guid payrollRunId
    )
    {
        var lineItems = new List<PayrollLineItem>();
        var resultId = Guid.NewGuid();

        // 1. Resolve active compensation record overlapping [periodStart, periodEnd]
        var candidateRecords = compensationRecords
            .Where(r =>
                r.StaffMemberId == staff.Id
                && r.EffectiveFrom <= periodEnd
                && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= periodStart)
            )
            .OrderByDescending(r => r.EffectiveFrom)
            .ToList();

        if (candidateRecords.Count == 0)
        {
            var missingResult = new PayrollEmployeeResult
            {
                Id = resultId,
                TenantId = staff.TenantId,
                PayrollRunId = payrollRunId,
                StaffMemberId = staff.Id,
                WageBasis = WageBasis.Monthly,
                BaseRate = 0,
                BaseEarnings = 0,
                RecurringAllowances = 0,
                OneOffEarnings = 0,
                ApprovedOvertimeEarnings = 0,
                RecordedDeductions = 0,
                GrossEarnings = 0,
                EmployeeStatutoryWithholdings = 0,
                EmployerStatutoryContributions = 0,
                NetPayable = 0,
                RequiresReview = true,
                ReviewReason = "No active compensation record found for this period",
            };

            return new GrossEarningsCalculationResult(missingResult, lineItems);
        }

        var activeComp = candidateRecords.First();
        bool requiresReview = false;
        string? reviewReason = null;

        var orderedChronological = candidateRecords.OrderBy(r => r.EffectiveFrom).ToList();

        bool hasTrueDateOverlap = false;
        for (int i = 0; i < orderedChronological.Count - 1; i++)
        {
            var currEnd = orderedChronological[i].EffectiveTo ?? DateOnly.MaxValue;
            if (currEnd >= orderedChronological[i + 1].EffectiveFrom)
            {
                hasTrueDateOverlap = true;
                break;
            }
        }

        if (hasTrueDateOverlap)
        {
            requiresReview = true;
            reviewReason =
                "Multiple compensation records overlap this period; latest effective rate applied";
        }

        if (
            candidateRecords.Any(r =>
                !string.Equals(r.Currency, "EGP", StringComparison.OrdinalIgnoreCase)
            )
        )
        {
            requiresReview = true;
            var nonEgpCurrency = candidateRecords
                .First(r => !string.Equals(r.Currency, "EGP", StringComparison.OrdinalIgnoreCase))
                .Currency;
            reviewReason = string.IsNullOrEmpty(reviewReason)
                ? $"Non-EGP currency ({nonEgpCurrency}) requires manual rate review"
                : $"{reviewReason}; Non-EGP currency ({nonEgpCurrency}) requires manual rate review";
        }

        decimal baseEarnings = 0;
        int totalDaysInMonth = DateTime.DaysInMonth(periodStart.Year, periodStart.Month);
        var staffHireDate = DateOnly.FromDateTime(staff.HireDate);
        var staffEndDate = staff.EndDate.HasValue
            ? DateOnly.FromDateTime(staff.EndDate.Value)
            : (DateOnly?)null;
        var employedStart = staffHireDate > periodStart ? staffHireDate : periodStart;
        var employedEnd =
            staffEndDate.HasValue && staffEndDate.Value < periodEnd
                ? staffEndDate.Value
                : periodEnd;

        var effectiveSegments = hasTrueDateOverlap
            ? new[] { activeComp }
            : orderedChronological.ToArray();

        // 2. Compute Base Earnings according to Wage Basis and effective date segments
        switch (activeComp.WageBasis)
        {
            case WageBasis.Monthly:
                if (employedStart > employedEnd)
                {
                    baseEarnings = 0;
                    requiresReview = true;
                    reviewReason = "Employee employment interval is outside period dates";
                }
                else
                {
                    foreach (var segment in effectiveSegments)
                    {
                        var segStart = hasTrueDateOverlap
                            ? employedStart
                            : (
                                segment.EffectiveFrom > employedStart
                                    ? segment.EffectiveFrom
                                    : employedStart
                            );
                        var segEnd = hasTrueDateOverlap
                            ? employedEnd
                            : (
                                segment.EffectiveTo.HasValue
                                && segment.EffectiveTo.Value < employedEnd
                                    ? segment.EffectiveTo.Value
                                    : employedEnd
                            );

                        if (segStart > segEnd)
                        {
                            continue;
                        }

                        if (segStart == periodStart && segEnd == periodEnd)
                        {
                            baseEarnings += segment.BaseRate;
                            lineItems.Add(
                                new PayrollLineItem
                                {
                                    Id = Guid.NewGuid(),
                                    TenantId = staff.TenantId,
                                    PayrollEmployeeResultId = resultId,
                                    LineType = PayrollLineType.BaseWage,
                                    SourceEntityId = segment.Id,
                                    Description = "Monthly Base Salary",
                                    Amount = segment.BaseRate,
                                    CalculationDetails =
                                        $"Full monthly rate for {periodStart:yyyy-MM}",
                                    IsPendingReview = false,
                                }
                            );
                        }
                        else
                        {
                            int activeDays = segEnd.DayNumber - segStart.DayNumber + 1;
                            var segAmount = Math.Round(
                                (segment.BaseRate / totalDaysInMonth) * activeDays,
                                2,
                                MidpointRounding.AwayFromZero
                            );
                            baseEarnings += segAmount;
                            lineItems.Add(
                                new PayrollLineItem
                                {
                                    Id = Guid.NewGuid(),
                                    TenantId = staff.TenantId,
                                    PayrollEmployeeResultId = resultId,
                                    LineType = PayrollLineType.BaseWage,
                                    SourceEntityId = segment.Id,
                                    Description = "Monthly Base Salary (Pro-rated)",
                                    Amount = segAmount,
                                    CalculationDetails =
                                        $"Pro-rated: {activeDays}/{totalDaysInMonth} calendar days ({segStart:yyyy-MM-dd} to {segEnd:yyyy-MM-dd} @ {segment.BaseRate:F2} EGP/mo)",
                                    IsPendingReview = false,
                                }
                            );
                        }
                    }

                    baseEarnings = Math.Round(baseEarnings, 2, MidpointRounding.AwayFromZero);
                }
                break;

            case WageBasis.Daily:
                var staffAttendance = attendanceRecords
                    .Where(a =>
                        a.StaffMemberId == staff.Id
                        && a.Date >= periodStart
                        && a.Date <= periodEnd
                        && (
                            a.Status == AttendanceStatus.Present
                            || a.Status == AttendanceStatus.OnLeave
                        )
                    )
                    .ToList();

                int payableDays = staffAttendance.Count;
                foreach (var att in staffAttendance)
                {
                    var matchingRate = hasTrueDateOverlap
                        ? activeComp
                        : effectiveSegments.FirstOrDefault(r =>
                            r.EffectiveFrom <= att.Date
                            && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= att.Date)
                        ) ?? activeComp;
                    baseEarnings += matchingRate.BaseRate;
                }

                baseEarnings = Math.Round(baseEarnings, 2, MidpointRounding.AwayFromZero);
                lineItems.Add(
                    new PayrollLineItem
                    {
                        Id = Guid.NewGuid(),
                        TenantId = staff.TenantId,
                        PayrollEmployeeResultId = resultId,
                        LineType = PayrollLineType.BaseWage,
                        SourceEntityId = activeComp.Id,
                        Description = "Daily Base Earnings",
                        Amount = baseEarnings,
                        CalculationDetails =
                            $"{payableDays} payable days @ {activeComp.BaseRate:F2} EGP/day",
                        IsPendingReview = false,
                    }
                );
                break;

            case WageBasis.Hourly:
                var hourlyAttendance = attendanceRecords
                    .Where(a =>
                        a.StaffMemberId == staff.Id
                        && a.Date >= periodStart
                        && a.Date <= periodEnd
                        && a.CheckInTime.HasValue
                        && a.CheckOutTime.HasValue
                    )
                    .ToList();

                decimal totalHours = 0;
                decimal hourlyPay = 0;
                foreach (var punch in hourlyAttendance)
                {
                    var duration = punch.CheckOutTime!.Value - punch.CheckInTime!.Value;
                    if (duration > TimeSpan.Zero)
                    {
                        var hrs = (decimal)duration.TotalHours;
                        totalHours += hrs;
                        var matchingRate = hasTrueDateOverlap
                            ? activeComp
                            : effectiveSegments.FirstOrDefault(r =>
                                r.EffectiveFrom <= punch.Date
                                && (!r.EffectiveTo.HasValue || r.EffectiveTo.Value >= punch.Date)
                            ) ?? activeComp;
                        hourlyPay += hrs * matchingRate.BaseRate;
                    }
                }

                totalHours = Math.Round(totalHours, 2, MidpointRounding.AwayFromZero);
                baseEarnings = Math.Round(hourlyPay, 2, MidpointRounding.AwayFromZero);
                lineItems.Add(
                    new PayrollLineItem
                    {
                        Id = Guid.NewGuid(),
                        TenantId = staff.TenantId,
                        PayrollEmployeeResultId = resultId,
                        LineType = PayrollLineType.BaseWage,
                        SourceEntityId = activeComp.Id,
                        Description = "Hourly Base Earnings",
                        Amount = baseEarnings,
                        CalculationDetails =
                            $"{totalHours:F2} approved hours @ {activeComp.BaseRate:F2} EGP/hr",
                        IsPendingReview = false,
                    }
                );
                break;
        }

        // 3. Compensation Components (Allowances, Bonuses, Commissions, Deductions)
        decimal recurringAllowances = 0;
        decimal oneOffEarnings = 0;
        decimal recordedDeductions = 0;

        var staffComponents = components
            .Where(c =>
                c.StaffMemberId == staff.Id && c.Status == CompensationComponentStatus.Active
            )
            .ToList();

        foreach (var comp in staffComponents)
        {
            if (comp.Frequency == CompensationComponentFrequency.MonthlyRecurring)
            {
                if (
                    comp.EffectiveFrom <= periodEnd
                    && (!comp.EffectiveTo.HasValue || comp.EffectiveTo.Value >= periodStart)
                )
                {
                    if (comp.Category == CompensationComponentCategory.Deduction)
                    {
                        recordedDeductions += comp.Amount;
                        lineItems.Add(
                            new PayrollLineItem
                            {
                                Id = Guid.NewGuid(),
                                TenantId = staff.TenantId,
                                PayrollEmployeeResultId = resultId,
                                LineType = PayrollLineType.DeductionCandidate,
                                SourceEntityId = comp.Id,
                                Description = comp.Title,
                                Amount = comp.Amount,
                                CalculationDetails =
                                    "Monthly recurring deduction (pending statutory/legal withholding approval)",
                                IsPendingReview = true,
                            }
                        );
                        requiresReview = true;
                    }
                    else
                    {
                        recurringAllowances += comp.Amount;
                        var lineType =
                            comp.Category == CompensationComponentCategory.Bonus
                                ? PayrollLineType.Bonus
                            : comp.Category == CompensationComponentCategory.Commission
                                ? PayrollLineType.Commission
                            : PayrollLineType.Allowance;

                        lineItems.Add(
                            new PayrollLineItem
                            {
                                Id = Guid.NewGuid(),
                                TenantId = staff.TenantId,
                                PayrollEmployeeResultId = resultId,
                                LineType = lineType,
                                SourceEntityId = comp.Id,
                                Description = comp.Title,
                                Amount = comp.Amount,
                                CalculationDetails = $"Monthly recurring {comp.Category}",
                                IsPendingReview = false,
                            }
                        );
                    }
                }
            }
            else if (comp.Frequency == CompensationComponentFrequency.OneTime)
            {
                if (comp.EffectiveFrom >= periodStart && comp.EffectiveFrom <= periodEnd)
                {
                    if (comp.Category == CompensationComponentCategory.Deduction)
                    {
                        recordedDeductions += comp.Amount;
                        lineItems.Add(
                            new PayrollLineItem
                            {
                                Id = Guid.NewGuid(),
                                TenantId = staff.TenantId,
                                PayrollEmployeeResultId = resultId,
                                LineType = PayrollLineType.DeductionCandidate,
                                SourceEntityId = comp.Id,
                                Description = comp.Title,
                                Amount = comp.Amount,
                                CalculationDetails =
                                    $"One-time deduction on {comp.EffectiveFrom:yyyy-MM-dd} (pending authorization)",
                                IsPendingReview = true,
                            }
                        );
                        requiresReview = true;
                    }
                    else
                    {
                        oneOffEarnings += comp.Amount;
                        var lineType =
                            comp.Category == CompensationComponentCategory.Bonus
                                ? PayrollLineType.Bonus
                            : comp.Category == CompensationComponentCategory.Commission
                                ? PayrollLineType.Commission
                            : PayrollLineType.Allowance;

                        lineItems.Add(
                            new PayrollLineItem
                            {
                                Id = Guid.NewGuid(),
                                TenantId = staff.TenantId,
                                PayrollEmployeeResultId = resultId,
                                LineType = lineType,
                                SourceEntityId = comp.Id,
                                Description = comp.Title,
                                Amount = comp.Amount,
                                CalculationDetails =
                                    $"One-time {comp.Category} effective {comp.EffectiveFrom:yyyy-MM-dd}",
                                IsPendingReview = false,
                            }
                        );
                    }
                }
            }
        }

        // 4. Overtime Calculation from approved attendance punches
        decimal approvedOvertimeEarnings = 0;
        var approvedOvertimeRecords = attendanceRecords
            .Where(a =>
                a.StaffMemberId == staff.Id
                && a.Date >= periodStart
                && a.Date <= periodEnd
                && a.IsOvertimeApproved
                && a.ApprovedOvertimeMinutes > 0
            )
            .ToList();

        if (approvedOvertimeRecords.Count > 0)
        {
            var categorizedRecords = approvedOvertimeRecords
                .Where(a => a.OvertimeCategory != EgyptianOvertimeCategory.None)
                .GroupBy(a => a.OvertimeCategory)
                .ToList();

            foreach (var group in categorizedRecords)
            {
                int mins = group.Sum(x => x.ApprovedOvertimeMinutes);
                decimal pay = EgyptianOvertimeCalculator.CalculatePay(
                    activeComp.WageBasis,
                    activeComp.BaseRate,
                    mins,
                    group.Key
                );
                decimal mult = EgyptianOvertimeCalculator.ResolveMultiplier(group.Key);
                approvedOvertimeEarnings += pay;
                lineItems.Add(
                    new PayrollLineItem
                    {
                        Id = Guid.NewGuid(),
                        TenantId = staff.TenantId,
                        PayrollEmployeeResultId = resultId,
                        LineType = PayrollLineType.Overtime,
                        Description = $"Approved Overtime — {EgyptianOvertimeCalculator.GetDisplayLabel(group.Key)}",
                        Amount = pay,
                        CalculationDetails =
                            $"{mins} mins ({mins / 60m:0.##}h) × {mult:0.00}x Egyptian Labor Law rate ({activeComp.WageBasis} base {activeComp.BaseRate:F2} EGP)",
                        IsPendingReview = false,
                    }
                );
            }

            int legacyOvertimeMins = approvedOvertimeRecords
                .Where(a => a.OvertimeCategory == EgyptianOvertimeCategory.None)
                .Sum(a => a.ApprovedOvertimeMinutes);

            if (legacyOvertimeMins > 0)
            {
                if (activeComp.WageBasis == WageBasis.Hourly)
                {
                    decimal overtimeHours = legacyOvertimeMins / 60m;
                    decimal legacyPay = Math.Round(
                        overtimeHours * activeComp.BaseRate * 1.5m,
                        2
                    );
                    approvedOvertimeEarnings += legacyPay;
                    lineItems.Add(
                        new PayrollLineItem
                        {
                            Id = Guid.NewGuid(),
                            TenantId = staff.TenantId,
                            PayrollEmployeeResultId = resultId,
                            LineType = PayrollLineType.Overtime,
                            Description = "Approved Overtime (1.5x)",
                            Amount = legacyPay,
                            CalculationDetails =
                                $"{legacyOvertimeMins} approved overtime mins @ 1.5x hourly rate ({activeComp.BaseRate:F2} EGP)",
                            IsPendingReview = false,
                        }
                    );
                }
                else
                {
                    lineItems.Add(
                        new PayrollLineItem
                        {
                            Id = Guid.NewGuid(),
                            TenantId = staff.TenantId,
                            PayrollEmployeeResultId = resultId,
                            LineType = PayrollLineType.Overtime,
                            Description = "Approved Overtime",
                            Amount = 0,
                            CalculationDetails =
                                $"{legacyOvertimeMins} approved overtime mins recorded — pending employer rate/rule policy review",
                            IsPendingReview = true,
                        }
                    );
                    requiresReview = true;
                    reviewReason = string.IsNullOrEmpty(reviewReason)
                        ? $"{legacyOvertimeMins} approved overtime mins require policy rate review"
                        : $"{reviewReason}; {legacyOvertimeMins} overtime mins require policy review";
                }
            }
        }

        // 5. Total Gross Earnings (Deductions are NOT subtracted from gross!)
        decimal grossEarnings =
            baseEarnings + recurringAllowances + oneOffEarnings + approvedOvertimeEarnings;
        decimal netPayable = grossEarnings;

        var employeeResult = new PayrollEmployeeResult
        {
            Id = resultId,
            TenantId = staff.TenantId,
            PayrollRunId = payrollRunId,
            StaffMemberId = staff.Id,
            WageBasis = activeComp.WageBasis,
            BaseRate = activeComp.BaseRate,
            BaseEarnings = baseEarnings,
            RecurringAllowances = recurringAllowances,
            OneOffEarnings = oneOffEarnings,
            ApprovedOvertimeEarnings = approvedOvertimeEarnings,
            RecordedDeductions = recordedDeductions,
            GrossEarnings = grossEarnings,
            EmployeeStatutoryWithholdings = 0,
            EmployerStatutoryContributions = 0,
            NetPayable = netPayable,
            RequiresReview = requiresReview,
            ReviewReason = reviewReason,
            LineItems = lineItems,
        };

        return new GrossEarningsCalculationResult(employeeResult, lineItems);
    }
}
