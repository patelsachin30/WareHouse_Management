using System.Text;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers;
using GrainStockPro.Api.Reports;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Tests;

public sealed class ReceiptValidationAndPdfTests
{
    static ReceiptValidationAndPdfTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Theory]
    [InlineData(2026, 1, "WR-2026-000001")]
    [InlineData(2026, 99, "WR-2026-000099")]
    public void FormatReceiptNumber_ReturnsExpectedFormat(int year, int seq, string expected)
    {
        Assert.Equal(expected, ReceiptValidationRules.FormatReceiptNumber(year, seq));
    }

    [Fact]
    public void ValidateNoDuplicateLots_RejectsEmptyAndDuplicates()
    {
        Assert.Throws<AppException>(() => ReceiptValidationRules.ValidateNoDuplicateLots([]));
        Assert.Throws<AppException>(() => ReceiptValidationRules.ValidateNoDuplicateLots([1, 2, 1]));
        ReceiptValidationRules.ValidateNoDuplicateLots([1, 2, 3]);
    }

    [Fact]
    public void ValidateLotQuantityMatchesReceipt_EnforcesExactReconciliation()
    {
        ReceiptValidationRules.ValidateLotQuantityMatchesReceipt("GW-2026-000001", 400.000m, 800, 400.000m, 800);
        Assert.Throws<AppException>(() =>
            ReceiptValidationRules.ValidateLotQuantityMatchesReceipt("GW-2026-000001", 400.000m, 800, 399.500m, 800));
        Assert.Throws<AppException>(() =>
            ReceiptValidationRules.ValidateLotQuantityMatchesReceipt("GW-2026-000001", 400.000m, 800, 400.000m, 799));
        Assert.Throws<AppException>(() =>
            ReceiptValidationRules.ValidateLotQuantityMatchesReceipt("GW-2026-000001", 0m, 0, null, null));
    }

    [Fact]
    public void ValidateReceiptCancellationEligible_BlocksPledgedReleasedOrCancelled()
    {
        ReceiptValidationRules.ValidateReceiptCancellationEligible(false, "ISSUED", "UNPLEDGED", 0m);
        Assert.Throws<AppException>(() =>
            ReceiptValidationRules.ValidateReceiptCancellationEligible(true, "CANCELLED", "UNPLEDGED", 0m));
        Assert.Throws<AppException>(() =>
            ReceiptValidationRules.ValidateReceiptCancellationEligible(false, "ISSUED", "PLEDGED", 0m));
        Assert.Throws<AppException>(() =>
            ReceiptValidationRules.ValidateReceiptCancellationEligible(false, "PARTIAL_RELEASED", "UNPLEDGED", 50m));
    }

    [Fact]
    public void QuestPdfGenerator_ProducesValidMultiLotA4Pdf()
    {
        var dto = new WarehouseReceiptDto
        {
            ReceiptId = 1,
            OrganizationName = "Malwa Agro Warehousing Pvt. Ltd.",
            OrganizationGstin = "23AABCM1234F1Z5",
            ReceiptNo = "WR-2026-000001",
            ReceiptDate = new DateOnly(2026, 12, 23),
            ReceiptType = "NON_NEGOTIABLE",
            WarehouseName = "Indore Main Depot",
            WarehouseAddress = "AB Road, Manglia, Indore, Madhya Pradesh 453771",
            WdraRegNo = "WDRA-MP-0101-A",
            TraderName = "Shree Ganesh Trading Co.",
            TraderMobile = "+91-9826100001",
            ValidFrom = new DateOnly(2026, 12, 23),
            ValidUntil = new DateOnly(2027, 6, 22),
            TotalLots = 2,
            TotalBags = 1200,
            TotalWeight = 600.000m,
            TotalQuantityQuintals = 600.000m,
            UnitCode = "QTL",
            DeclaredValue = 1560000.00m,
            InsuredValue = 1560000.00m,
            ReceiptStatus = "ISSUED",
            ApprovalStatus = "APPROVED",
            Details =
            [
                new ReceiptDetailDto
                {
                    LotNo = "GW-2026-000001", GrainName = "Wheat", GodownAndStack = "GD-A/A-S01, GD-A/A-S02",
                    GradeCode = "GRADE_A", MoisturePct = 11.20m, ForeignMatterPct = 0.80m, DamagedGrainPct = 1.00m,
                    ReceiptBags = 800, ReceiptWeight = 400.000m, QuantityQuintals = 400.000m, AssessedValue = 1060000.00m
                },
                new ReceiptDetailDto
                {
                    LotNo = "GW-2026-000002", GrainName = "Chana", GodownAndStack = "GD-A/A-S03",
                    GradeCode = "FAQ", MoisturePct = 11.80m, ForeignMatterPct = 1.20m, DamagedGrainPct = 1.40m,
                    ReceiptBags = 400, ReceiptWeight = 200.000m, QuantityQuintals = 200.000m, AssessedValue = 500000.00m
                }
            ]
        };

        var originalBytes = WarehouseReceiptPdfGenerator.Generate(dto, isReprint: false);
        var reprintBytes = WarehouseReceiptPdfGenerator.Generate(dto, isReprint: true);

        Assert.True(originalBytes.Length > 5000, $"Expected PDF > 5KB, got {originalBytes.Length}");
        Assert.True(reprintBytes.Length > 5000);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(originalBytes, 0, 5));
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(reprintBytes, 0, 5));
    }
}
