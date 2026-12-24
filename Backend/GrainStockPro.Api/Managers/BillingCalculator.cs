using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Configurable billing calculation engine.
/// Never assumes a universal formula — calculation is strictly driven by the
/// warehouse owner's BillingRateConfigDto (Daily/Monthly, Per Quintal/Per Bag, Fixed, or Flat).
/// </summary>
public static class BillingCalculator
{
    public static ChargeCalculationPreviewDto Calculate(
        BillingRateConfigDto config,
        DateOnly billingFrom,
        DateOnly billingTo,
        decimal quantityQuintals,
        int bagCount,
        decimal? overrideRate,
        decimal discountAmount,
        decimal? cgstPct,
        decimal? sgstPct,
        decimal? igstPct)
    {
        if (billingTo < billingFrom)
        {
            throw new AppException("Billing To date cannot be earlier than Billing From date.");
        }

        if (quantityQuintals < 0 || bagCount < 0)
        {
            throw new AppException("Billable quantity and bag count cannot be negative.");
        }

        var rate = overrideRate ?? config.RateAmount;
        if (rate < 0) throw new AppException("Rate amount cannot be negative.");
        if (discountAmount < 0) throw new AppException("Discount amount cannot be negative.");

        var actualDays = (billingTo.DayNumber - billingFrom.DayNumber) + 1;
        var effectiveDays = Math.Max(actualDays, config.MinBillDays);
        var monthBasis = config.DaysInMonthBasis > 0 ? config.DaysInMonthBasis : 30;

        decimal baseAmount;
        decimal billableUnits;
        string formula;

        switch (config.RateMethod)
        {
            case "DAILY_PER_QUINTAL":
                billableUnits = quantityQuintals;
                baseAmount = quantityQuintals * rate * effectiveDays;
                formula = $"{quantityQuintals:0.000} Qtl × ₹{rate:0.00} × {effectiveDays} day(s)";
                break;

            case "DAILY_PER_BAG":
                billableUnits = bagCount;
                baseAmount = bagCount * rate * effectiveDays;
                formula = $"{bagCount} bag(s) × ₹{rate:0.00} × {effectiveDays} day(s)";
                break;

            case "MONTHLY_PER_QUINTAL":
                billableUnits = quantityQuintals;
                if (config.ProrateDaily)
                {
                    baseAmount = quantityQuintals * rate * (effectiveDays / (decimal)monthBasis);
                    formula = $"{quantityQuintals:0.000} Qtl × ₹{rate:0.00} × ({effectiveDays}/{monthBasis} month)";
                }
                else
                {
                    var months = Math.Ceiling(effectiveDays / (decimal)monthBasis);
                    baseAmount = quantityQuintals * rate * months;
                    formula = $"{quantityQuintals:0.000} Qtl × ₹{rate:0.00} × {months:0} full month(s)";
                }
                break;

            case "MONTHLY_PER_BAG":
                billableUnits = bagCount;
                if (config.ProrateDaily)
                {
                    baseAmount = bagCount * rate * (effectiveDays / (decimal)monthBasis);
                    formula = $"{bagCount} bag(s) × ₹{rate:0.00} × ({effectiveDays}/{monthBasis} month)";
                }
                else
                {
                    var months = Math.Ceiling(effectiveDays / (decimal)monthBasis);
                    baseAmount = bagCount * rate * months;
                    formula = $"{bagCount} bag(s) × ₹{rate:0.00} × {months:0} full month(s)";
                }
                break;

            case "FIXED_PER_QUINTAL":
                billableUnits = quantityQuintals;
                baseAmount = quantityQuintals * rate;
                formula = $"{quantityQuintals:0.000} Qtl × ₹{rate:0.00} (fixed)";
                break;

            case "FIXED_PER_BAG":
                billableUnits = bagCount;
                baseAmount = bagCount * rate;
                formula = $"{bagCount} bag(s) × ₹{rate:0.00} (fixed)";
                break;

            case "FLAT_AMOUNT":
                billableUnits = 1m;
                baseAmount = rate;
                formula = $"Flat fee ₹{rate:0.00}";
                break;

            default:
                throw new AppException($"Unsupported rate method '{config.RateMethod}'.");
        }

        baseAmount = Math.Round(baseAmount, 2, MidpointRounding.AwayFromZero);
        if (discountAmount > baseAmount)
        {
            throw new AppException($"Discount (₹{discountAmount:0.00}) cannot exceed base amount (₹{baseAmount:0.00}).");
        }

        var taxableAmount = Math.Round(baseAmount - discountAmount, 2);
        var effCgst = cgstPct ?? config.DefaultCgstPct;
        var effSgst = sgstPct ?? config.DefaultSgstPct;
        var effIgst = igstPct ?? config.DefaultIgstPct;

        if (effCgst < 0 || effCgst > 100 || effSgst < 0 || effSgst > 100 || effIgst < 0 || effIgst > 100)
        {
            throw new AppException("GST percentages (CGST/SGST/IGST) must be between 0% and 100%.");
        }
        if (effIgst > 0 && (effCgst > 0 || effSgst > 0))
        {
            throw new AppException("Cannot combine IGST with CGST/SGST on the same charge bill.");
        }

        var totalTaxPct = effCgst + effSgst + effIgst;
        var taxAmount = Math.Round(taxableAmount * (totalTaxPct / 100m), 2, MidpointRounding.AwayFromZero);
        var totalAmount = Math.Round(taxableAmount + taxAmount, 2);

        return new ChargeCalculationPreviewDto
        {
            RateMethod = config.RateMethod,
            ActualDays = actualDays,
            EffectiveDays = effectiveDays,
            BillableUnits = billableUnits,
            RatePerUnit = rate,
            BaseAmount = baseAmount,
            DiscountAmount = discountAmount,
            TaxableAmount = taxableAmount,
            TaxAmount = taxAmount,
            TotalAmount = totalAmount,
            CalculationFormula = formula
        };
    }

    public static void ValidatePaymentAllocation(decimal paymentAmount, decimal? chargeBalance)
    {
        if (paymentAmount <= 0)
        {
            throw new AppException("Payment amount must be greater than zero.");
        }

        if (chargeBalance.HasValue && paymentAmount > chargeBalance.Value)
        {
            throw new AppException(
                $"Payment amount (₹{paymentAmount:0.00}) exceeds the charge's outstanding balance (₹{chargeBalance.Value:0.00}).");
        }
    }

    public static string ComputeChargeStatusAfterPayment(decimal newBalance) =>
        newBalance <= 0 ? "PAID" : "PARTIAL_PAID";
}
