using System.Text;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers;
using GrainStockPro.Api.Reports;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Tests;

public sealed class OutwardValidationAndConcurrencyTests
{
    static OutwardValidationAndConcurrencyTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public async Task SimultaneousOutwardRequests_NeverAllowNegativeStock()
    {
        // Simulates PostgreSQL row-level FOR UPDATE lock semantics across 10 concurrent approvals.
        var rowLock = new SemaphoreSlim(1, 1);
        decimal lotAvailWeight = 100.000m;
        int lotAvailBags = 200;
        decimal allocAvailWeight = 100.000m;
        int allocAvailBags = 200;
        decimal stackCurrentWeight = 100.000m;
        int stackCurrentBags = 200;

        int succeeded = 0;
        int failed = 0;

        var tasks = Enumerable.Range(1, 10).Select(async _ =>
        {
            await rowLock.WaitAsync();
            try
            {
                await Task.Yield();
                OutwardValidationRules.ValidateSufficientStock(
                    "GW-2026-000001", "A-S01",
                    false, false,
                    lotAvailWeight, lotAvailBags,
                    allocAvailWeight, allocAvailBags,
                    stackCurrentWeight, stackCurrentBags,
                    requestedWeight: 40.000m,
                    requestedBags: 80);

                lotAvailWeight -= 40.000m;
                lotAvailBags -= 80;
                allocAvailWeight -= 40.000m;
                allocAvailBags -= 80;
                stackCurrentWeight -= 40.000m;
                stackCurrentBags -= 80;
                Interlocked.Increment(ref succeeded);
            }
            catch (AppException)
            {
                Interlocked.Increment(ref failed);
            }
            finally
            {
                rowLock.Release();
            }
        });

        await Task.WhenAll(tasks);

        Assert.Equal(2, succeeded);
        Assert.Equal(8, failed);
        Assert.Equal(20.000m, lotAvailWeight);
        Assert.Equal(40, lotAvailBags);
        Assert.True(stackCurrentWeight >= 0);
        Assert.True(stackCurrentBags >= 0);
    }

    [Fact]
    public void ValidateCanApprove_PreventsDuplicateStockDeduction()
    {
        OutwardValidationRules.ValidateCanApprove("PENDING_APPROVAL", false);
        Assert.Throws<ConflictException>(() => OutwardValidationRules.ValidateCanApprove("APPROVED", false));
        Assert.Throws<ConflictException>(() => OutwardValidationRules.ValidateCanApprove("DISPATCHED", false));
        Assert.Throws<AppException>(() => OutwardValidationRules.ValidateCanApprove("PENDING_APPROVAL", true));
    }

    [Fact]
    public void ValidateNoDuplicateLines_RejectsDuplicateLotAllocation()
    {
        OutwardValidationRules.ValidateNoDuplicateLines([(1, 10), (1, 11), (2, 12)]);
        Assert.Throws<AppException>(() => OutwardValidationRules.ValidateNoDuplicateLines([(1, 10), (1, 10)]));
        Assert.Throws<AppException>(() => OutwardValidationRules.ValidateNoDuplicateLines([]));
    }

    [Theory]
    [InlineData(0, 0, "CLOSED", "RELEASED")]
    [InlineData(50, 100, "PARTIAL_RELEASE", "PARTIAL")]
    public void ReleaseStatusTransitions_ReturnExpectedValues(
        decimal availWeight, int availBags, string expectedLot, string expectedAlloc)
    {
        Assert.Equal(expectedLot, OutwardValidationRules.ComputeLotStatusAfterRelease(availWeight, availBags));
        Assert.Equal(expectedAlloc, OutwardValidationRules.ComputeAllocationStatusAfterRelease(availWeight, availBags));
    }

    [Fact]
    public void QuestPdf_GeneratesValidOutwardAndGatePassPdfs()
    {
        var outward = new OutwardDto
        {
            OutwardNo = "OUT-2026-000001",
            OutwardDate = new DateOnly(2026, 12, 23),
            OrganizationName = "Malwa Agro Warehousing Pvt. Ltd.",
            WarehouseName = "Indore Main Depot",
            WarehouseAddress = "Manglia, Indore, MP",
            TraderName = "Shree Ganesh Trading Co.",
            TraderMobile = "+91-9826100001",
            ReceiptNo = "WR-2026-000001",
            ReleaseType = "PARTIAL",
            VehicleNo = "MP09AB7788",
            DriverName = "Mohan Singh",
            DriverMobile = "+91-9826888001",
            TotalBags = 200,
            TotalNetWeight = 100.000m,
            UnitCode = "QTL",
            OutwardStatus = "DISPATCHED",
            GatePassNo = "GP-OUT-2026-000001",
            Details =
            [
                new OutwardDetailDto
                {
                    LotNo = "GW-2026-000001", GrainName = "Wheat", GodownName = "Godown A",
                    StackCode = "A-S01", RequestedBags = 200, RequestedWeight = 100.000m
                }
            ]
        };

        var gatePass = new GatePassDto
        {
            GatePassNo = "GP-OUT-2026-000001",
            OutwardNo = "OUT-2026-000001",
            WarehouseName = "Indore Main Depot",
            TraderName = "Shree Ganesh Trading Co.",
            VehicleNo = "MP09AB7788",
            DriverName = "Mohan Singh",
            DriverMobile = "+91-9826888001",
            TotalBags = 200,
            TotalWeight = 100.000m,
            UnitCode = "QTL",
            IssuedOn = DateTimeOffset.UtcNow,
            SecurityGuardName = "Kailash Tiwari"
        };

        var outwardPdf = OutwardPdfGenerator.GenerateOutwardNote(outward);
        var passPdf = OutwardPdfGenerator.GenerateGatePass(gatePass, outward);

        Assert.True(outwardPdf.Length > 4000);
        Assert.True(passPdf.Length > 4000);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(outwardPdf, 0, 5));
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(passPdf, 0, 5));
    }
}
