using System.Text;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers;
using GrainStockPro.Api.Reports;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Tests;

public sealed class BillingCalculatorAndPdfTests
{
    static BillingCalculatorAndPdfTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public void Calculate_DailyPerQuintal_ComputesExactAmount()
    {
        var cfg = new BillingRateConfigDto { RateMethod = "DAILY_PER_QUINTAL", RateAmount = 0.75m, MinBillDays = 1 };
        var res = BillingCalculator.Calculate(cfg, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), 100.000m, 200, null, 0m, 0m, 0m, 0m);
        Assert.Equal(10, res.ActualDays);
        Assert.Equal(750.00m, res.TotalAmount);
    }

    [Fact]
    public void Calculate_DailyPerBag_WithMinDaysAndTax_ComputesExactAmount()
    {
        var cfg = new BillingRateConfigDto { RateMethod = "DAILY_PER_BAG", RateAmount = 0.40m, MinBillDays = 10 };
        var res = BillingCalculator.Calculate(cfg, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5), 50m, 100, null, 0m, 9m, 9m, 0m);
        Assert.Equal(5, res.ActualDays);
        Assert.Equal(10, res.EffectiveDays);
        Assert.Equal(400.00m, res.BaseAmount);
        Assert.Equal(72.00m, res.TaxAmount);
        Assert.Equal(472.00m, res.TotalAmount);
    }

    [Fact]
    public void Calculate_MonthlyPerQuintal_ProratedVsFullMonth()
    {
        var proratedCfg = new BillingRateConfigDto { RateMethod = "MONTHLY_PER_QUINTAL", RateAmount = 18.00m, MinBillDays = 1, ProrateDaily = true, DaysInMonthBasis = 30 };
        var prorated = BillingCalculator.Calculate(proratedCfg, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), 100m, 200, null, 0m, 0m, 0m, 0m);
        Assert.Equal(900.00m, prorated.BaseAmount);

        var fullMonthCfg = new BillingRateConfigDto { RateMethod = "MONTHLY_PER_QUINTAL", RateAmount = 18.00m, MinBillDays = 1, ProrateDaily = false, DaysInMonthBasis = 30 };
        var fullMonth = BillingCalculator.Calculate(fullMonthCfg, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 15), 100m, 200, null, 0m, 0m, 0m, 0m);
        Assert.Equal(1800.00m, fullMonth.BaseAmount);
    }

    [Fact]
    public void Calculate_FixedAndFlatMethods_ComputeCorrectly()
    {
        var fixedBag = new BillingRateConfigDto { RateMethod = "FIXED_PER_BAG", RateAmount = 5.00m };
        Assert.Equal(1000.00m, BillingCalculator.Calculate(fixedBag, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), 100m, 200, null, 0m, 0m, 0m, 0m).TotalAmount);

        var fixedQtl = new BillingRateConfigDto { RateMethod = "FIXED_PER_QUINTAL", RateAmount = 12.00m };
        Assert.Equal(1200.00m, BillingCalculator.Calculate(fixedQtl, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), 100m, 200, null, 0m, 0m, 0m, 0m).TotalAmount);

        var flat = new BillingRateConfigDto { RateMethod = "FLAT_AMOUNT", RateAmount = 500.00m };
        Assert.Equal(450.00m, BillingCalculator.Calculate(flat, new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 1), 100m, 200, null, 50m, 0m, 0m, 0m).TotalAmount);
    }

    [Fact]
    public void PaymentValidation_RejectsZeroNegativeOrOverpayment()
    {
        BillingCalculator.ValidatePaymentAllocation(500.00m, 1000.00m);
        Assert.Equal("PARTIAL_PAID", BillingCalculator.ComputeChargeStatusAfterPayment(500.00m));
        Assert.Equal("PAID", BillingCalculator.ComputeChargeStatusAfterPayment(0.00m));

        Assert.Throws<AppException>(() => BillingCalculator.ValidatePaymentAllocation(0m, 1000m));
        Assert.Throws<AppException>(() => BillingCalculator.ValidatePaymentAllocation(-10m, 1000m));
        Assert.Throws<AppException>(() => BillingCalculator.ValidatePaymentAllocation(1000.01m, 1000m));
    }

    [Fact]
    public void QuestPdf_GeneratesValidPaymentReceiptPdf()
    {
        var payment = new PaymentDto
        {
            OrganizationName = "Malwa Agro Warehousing Pvt. Ltd.",
            PaymentNo = "PAY-2026-000001",
            PaymentDate = new DateOnly(2026, 12, 23),
            WarehouseName = "Indore Main Depot",
            WarehouseAddress = "Manglia, Indore, MP",
            TraderName = "Shree Ganesh Trading Co.",
            TraderMobile = "+91-9826100001",
            ChargeNo = "CHG-2026-000001",
            PaymentType = "RECEIPT",
            PaymentMode = "NEFT",
            ReferenceNo = "UTR202612230001",
            BankName = "HDFC Bank",
            PaymentAmount = 5000.00m,
            AllocatedAmount = 5000.00m,
            UnallocatedAmount = 0.00m,
            PaymentStatus = "CLEARED"
        };

        var pdfBytes = PaymentReceiptPdfGenerator.Generate(payment);
        Assert.True(pdfBytes.Length > 4000);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }
}
