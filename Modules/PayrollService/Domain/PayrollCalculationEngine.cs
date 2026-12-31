using System.Globalization;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.Modules.Payroll.Contracts;

namespace EduCare.Modules.Payroll.Domain;

public sealed record CalculationLineInput(
    Guid ComponentId,
    string Code,
    string Name,
    SalaryComponentType ComponentType,
    SalaryCalculationType CalculationType,
    decimal Value,
    string? FormulaExpression,
    bool IsTaxable,
    bool EligibleForLop);

public sealed record ComputedComponentLine(
    Guid ComponentId,
    string Code,
    string Name,
    string ComponentType,
    decimal Amount,
    bool IsTaxable);

public sealed record StatutoryRuleInput(
    string Code,
    string Name,
    string ContributionSide, // Employee, Employer
    decimal RatePercent,
    decimal? WageCeiling,
    decimal? ThresholdAmount,
    decimal? MaxContribution);

public sealed record ComputedPayrollResult(
    decimal GrossMonthly,
    decimal PayableDays,
    decimal LopDays,
    decimal LopDeduction,
    decimal OvertimePay,
    decimal TotalEarnings,
    decimal TotalDeductions,
    decimal EmployerContributions,
    decimal NetPayable,
    IReadOnlyList<ComputedComponentLine> Earnings,
    IReadOnlyList<ComputedComponentLine> Deductions,
    IReadOnlyList<ComputedComponentLine> EmployerLines);

public static class PayrollDomainRules
{
    public static bool IsMakerCheckerViolation(Guid preparedByUserId, Guid approverUserId) =>
        preparedByUserId == approverUserId;

    public static bool CanModifyRun(PayrollRunStatus status) =>
        status is PayrollRunStatus.Draft or PayrollRunStatus.Calculated or PayrollRunStatus.Prepared;

    public static bool CanSubmitRun(PayrollRunStatus status) =>
        status is PayrollRunStatus.Calculated or PayrollRunStatus.Prepared;

    public static bool CanApproveOrRejectRun(PayrollRunStatus status) =>
        status is PayrollRunStatus.PendingApproval or PayrollRunStatus.Prepared;

    public static bool CanExecuteRun(PayrollRunStatus status) =>
        status == PayrollRunStatus.Approved;

    public static string BuildRunCacheKey(Guid tenantId, Guid runId) =>
        $"payroll:run:{tenantId:D}:{runId:D}";

    public static string CsvEscape(string? value)
    {
        if (string.IsNullOrEmpty(value)) { return string.Empty; }
        string safe = value.Trim();
        if (safe.Length > 0 && (safe[0] == '=' || safe[0] == '+' || safe[0] == '-' || safe[0] == '@'))
        {
            safe = "'" + safe;
        }
        return safe.Contains(',') || safe.Contains('"') || safe.Contains('\n') || safe.Contains('\r')
            ? $"\"{safe.Replace("\"", "\"\"")}\""
            : safe;
    }

    public static ComputedPayrollResult CalculateEmployeePayroll(
        IReadOnlyList<CalculationLineInput> components,
        int totalDaysInMonth,
        decimal lopDays,
        decimal overtimeHours,
        decimal overtimeHourlyRate,
        decimal adjustmentEarnings,
        decimal adjustmentDeductions,
        IReadOnlyList<StatutoryRuleInput> statutoryRules,
        decimal? customDivisor = null)
    {
        decimal divisor = customDivisor is > 0m ? customDivisor.Value : Math.Max(1, totalDaysInMonth);
        decimal clampedLop = Math.Clamp(lopDays, 0m, divisor);
        decimal payableDays = Math.Max(0m, decimal.Round(divisor - clampedLop, 2));

        decimal basicAmount = 0m;
        decimal baseEarningsSum = 0m;
        var earnings = new List<ComputedComponentLine>();
        var deductions = new List<ComputedComponentLine>();
        var employerLines = new List<ComputedComponentLine>();

        // Pass 1: Fixed & BASIC first so percentages/formulas resolve deterministically
        var orderedEarnings = components
            .Where(c => c.ComponentType == SalaryComponentType.Earning)
            .OrderBy(c => string.Equals(c.Code, "BASIC", StringComparison.OrdinalIgnoreCase) ? 0 : c.CalculationType == SalaryCalculationType.Fixed ? 1 : 2)
            .ToList();

        foreach (var comp in orderedEarnings)
        {
            decimal amount = comp.CalculationType switch
            {
                SalaryCalculationType.Fixed => comp.Value,
                SalaryCalculationType.PercentOfBasic => basicAmount * (comp.Value / 100m),
                SalaryCalculationType.PercentOfGross => baseEarningsSum * (comp.Value / 100m),
                SalaryCalculationType.Formula => SafeArithmeticEvaluator.Evaluate(comp.FormulaExpression, new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["BASIC"] = basicAmount,
                    ["GROSS"] = baseEarningsSum,
                    ["DAYS"] = payableDays,
                    ["LOP"] = clampedLop,
                    ["OT"] = overtimeHours
                }),
                _ => 0m
            };

            amount = Math.Max(0m, decimal.Round(amount, 2, MidpointRounding.ToEven));
            if (string.Equals(comp.Code, "BASIC", StringComparison.OrdinalIgnoreCase))
            {
                basicAmount = amount;
            }
            baseEarningsSum += amount;
            earnings.Add(new ComputedComponentLine(comp.ComponentId, comp.Code, comp.Name, "Earning", amount, comp.IsTaxable));
        }

        // LOP deduction applies ONLY to components marked EligibleForLop
        decimal lopEligibleBase = orderedEarnings
            .Zip(earnings, (inp, outp) => inp.EligibleForLop ? outp.Amount : 0m)
            .Sum();
        decimal lopDeduction = clampedLop > 0m
            ? decimal.Round((lopEligibleBase / divisor) * clampedLop, 2, MidpointRounding.ToEven)
            : 0m;

        decimal overtimePay = overtimeHours > 0m && overtimeHourlyRate > 0m
            ? decimal.Round(overtimeHours * overtimeHourlyRate, 2, MidpointRounding.ToEven)
            : 0m;

        if (overtimePay > 0m)
        {
            earnings.Add(new ComputedComponentLine(Guid.Empty, "OVERTIME", "Approved Overtime", "Earning", overtimePay, true));
        }
        if (adjustmentEarnings > 0m)
        {
            earnings.Add(new ComputedComponentLine(Guid.Empty, "ADJ_EARN", "Bonus / Reimbursement Adjustment", "Earning", decimal.Round(adjustmentEarnings, 2), true));
        }

        decimal totalEarnings = earnings.Sum(e => e.Amount);
        decimal effectiveGross = Math.Max(0m, baseEarningsSum - lopDeduction);

        // Pass 2: Structure deduction components
        foreach (var comp in components.Where(c => c.ComponentType == SalaryComponentType.Deduction))
        {
            decimal amount = comp.CalculationType switch
            {
                SalaryCalculationType.Fixed => comp.Value,
                SalaryCalculationType.PercentOfBasic => basicAmount * (comp.Value / 100m),
                SalaryCalculationType.PercentOfGross => effectiveGross * (comp.Value / 100m),
                SalaryCalculationType.Formula => SafeArithmeticEvaluator.Evaluate(comp.FormulaExpression, new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
                {
                    ["BASIC"] = basicAmount,
                    ["GROSS"] = effectiveGross,
                    ["DAYS"] = payableDays,
                    ["LOP"] = clampedLop,
                    ["OT"] = overtimeHours
                }),
                _ => 0m
            };
            amount = Math.Max(0m, decimal.Round(amount, 2, MidpointRounding.ToEven));
            deductions.Add(new ComputedComponentLine(comp.ComponentId, comp.Code, comp.Name, "Deduction", amount, false));
        }

        if (lopDeduction > 0m)
        {
            deductions.Add(new ComputedComponentLine(Guid.Empty, "LOP", $"Loss of Pay ({clampedLop} days)", "Deduction", lopDeduction, false));
        }
        if (adjustmentDeductions > 0m)
        {
            deductions.Add(new ComputedComponentLine(Guid.Empty, "ADJ_DED", "One-time Deduction / Fine", "Deduction", decimal.Round(adjustmentDeductions, 2), false));
        }

        // Pass 3: Configurable statutory rules (zero hardcoded permanent rates)
        foreach (var rule in statutoryRules)
        {
            if (rule.ThresholdAmount.HasValue && effectiveGross > rule.ThresholdAmount.Value)
            {
                continue;
            }
            decimal baseWage = rule.WageCeiling.HasValue ? Math.Min(basicAmount, rule.WageCeiling.Value) : basicAmount;
            if (rule.Code.Contains("ESI", StringComparison.OrdinalIgnoreCase))
            {
                baseWage = rule.WageCeiling.HasValue ? Math.Min(effectiveGross, rule.WageCeiling.Value) : effectiveGross;
            }
            decimal calc = decimal.Round(baseWage * (rule.RatePercent / 100m), 2, MidpointRounding.ToEven);
            if (rule.MaxContribution.HasValue)
            {
                calc = Math.Min(calc, rule.MaxContribution.Value);
            }
            if (calc <= 0m) { continue; }

            if (string.Equals(rule.ContributionSide, "Employer", StringComparison.OrdinalIgnoreCase))
            {
                employerLines.Add(new ComputedComponentLine(Guid.Empty, rule.Code, rule.Name, "Employer", calc, false));
            }
            else
            {
                deductions.Add(new ComputedComponentLine(Guid.Empty, rule.Code, rule.Name, "Statutory", calc, false));
            }
        }

        decimal totalDeductions = deductions.Sum(d => d.Amount);
        decimal employerTotal = employerLines.Sum(e => e.Amount);
        decimal netPayable = Math.Max(0m, decimal.Round(totalEarnings - totalDeductions, 2, MidpointRounding.ToEven));

        return new ComputedPayrollResult(
            baseEarningsSum,
            payableDays,
            clampedLop,
            lopDeduction,
            overtimePay,
            totalEarnings,
            totalDeductions,
            employerTotal,
            netPayable,
            earnings,
            deductions,
            employerLines);
    }
}

/// <summary>
/// Safe recursive-descent arithmetic evaluator supporting +, -, *, /, parentheses, decimals,
/// and allowlisted payroll identifiers (BASIC, GROSS, DAYS, LOP, OT). Zero dynamic code execution.
/// </summary>
public static class SafeArithmeticEvaluator
{
    public static decimal Evaluate(string? expression, IReadOnlyDictionary<string, decimal> variables)
    {
        if (string.IsNullOrWhiteSpace(expression)) { return 0m; }
        var parser = new Parser(expression, variables);
        decimal value = parser.ParseExpression();
        parser.SkipWhitespace();
        if (!parser.IsEnd)
        {
            throw new DomainException("INVALID_FORMULA", $"Unexpected token at position {parser.Position} in formula '{expression}'.");
        }
        return value;
    }

    private sealed class Parser(string src, IReadOnlyDictionary<string, decimal> vars)
    {
        public int Position { get; private set; }
        public bool IsEnd => Position >= src.Length;

        public void SkipWhitespace()
        {
            while (!IsEnd && char.IsWhiteSpace(src[Position])) { Position++; }
        }

        public decimal ParseExpression()
        {
            decimal left = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (Match('+')) { left += ParseTerm(); }
                else if (Match('-')) { left -= ParseTerm(); }
                else { return left; }
            }
        }

        private decimal ParseTerm()
        {
            decimal left = ParseFactor();
            while (true)
            {
                SkipWhitespace();
                if (Match('*')) { left *= ParseFactor(); }
                else if (Match('/'))
                {
                    decimal right = ParseFactor();
                    left = right == 0m ? 0m : left / right;
                }
                else { return left; }
            }
        }

        private decimal ParseFactor()
        {
            SkipWhitespace();
            if (Match('+')) { return ParseFactor(); }
            if (Match('-')) { return -ParseFactor(); }
            if (Match('('))
            {
                decimal inner = ParseExpression();
                SkipWhitespace();
                if (!Match(')')) { throw new DomainException("INVALID_FORMULA", "Unclosed parenthesis in formula."); }
                return inner;
            }

            if (!IsEnd && (char.IsDigit(src[Position]) || src[Position] == '.'))
            {
                int start = Position;
                while (!IsEnd && (char.IsDigit(src[Position]) || src[Position] == '.')) { Position++; }
                if (!decimal.TryParse(src[start..Position], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal num))
                {
                    throw new DomainException("INVALID_FORMULA", "Invalid numeric literal in formula.");
                }
                return num;
            }

            if (!IsEnd && char.IsLetter(src[Position]))
            {
                int start = Position;
                while (!IsEnd && (char.IsLetterOrDigit(src[Position]) || src[Position] == '_')) { Position++; }
                string ident = src[start..Position];
                if (!vars.TryGetValue(ident, out decimal val))
                {
                    throw new DomainException("INVALID_FORMULA", $"Unknown or disallowed identifier '{ident}' in salary formula.");
                }
                return val;
            }

            throw new DomainException("INVALID_FORMULA", $"Invalid token at position {Position} in salary formula.");
        }

        private bool Match(char c)
        {
            if (!IsEnd && src[Position] == c) { Position++; return true; }
            return false;
        }
    }
}
