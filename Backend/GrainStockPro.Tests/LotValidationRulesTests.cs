using GrainStockPro.Api.Common;
using GrainStockPro.Api.Managers;

namespace GrainStockPro.Tests;

public sealed class LotValidationRulesTests
{
    [Theory]
    [InlineData(2026, 1, "GW-2026-000001")]
    [InlineData(2026, 42, "GW-2026-000042")]
    [InlineData(2027, 123456, "GW-2027-123456")]
    public void FormatLotNumber_ReturnsExpectedFormat(int year, int sequence, string expected)
    {
        var result = LotValidationRules.FormatLotNumber(year, sequence);
        Assert.Equal(expected, result);
    }

    [Fact]
    public void FormatLotNumber_RejectsZeroOrNegativeSequence()
    {
        Assert.Throws<AppException>(() => LotValidationRules.FormatLotNumber(2026, 0));
        Assert.Throws<AppException>(() => LotValidationRules.FormatLotNumber(2026, -5));
    }

    [Fact]
    public void ValidateLotAgainstInward_AllowsValidMultiLotSplit()
    {
        // First lot 400 QTL of 600 QTL inward
        LotValidationRules.ValidateLotAgainstInward("WEIGHED", false, 600.000m, 0m, 1200, 0, 400.000m, 800);
        // Second lot 200 QTL remaining
        LotValidationRules.ValidateLotAgainstInward("QUALITY_CHECKED", false, 600.000m, 400.000m, 1200, 800, 200.000m, 400);
    }

    [Fact]
    public void ValidateLotAgainstInward_RejectsWeightExceedingInwardAvailable()
    {
        var ex = Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateLotAgainstInward("WEIGHED", false, 600.000m, 450.000m, 1200, 900, 151.000m, 300));
        Assert.Contains("remaining available weight", ex.Message);
    }

    [Fact]
    public void ValidateLotAgainstInward_RejectsBagsExceedingInwardAvailable()
    {
        var ex = Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateLotAgainstInward("WEIGHED", false, 600.000m, 400.000m, 1200, 900, 100.000m, 301));
        Assert.Contains("remaining available bags", ex.Message);
    }

    [Fact]
    public void ValidateLotAgainstInward_RejectsDraftOrCancelledInward()
    {
        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateLotAgainstInward("DRAFT", false, 600m, 0m, 1200, 0, 100m, 200));
        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateLotAgainstInward("WEIGHED", true, 600m, 0m, 1200, 0, 100m, 200));
    }

    [Fact]
    public void ValidateAllocationAgainstLot_AllowsMultipleStackSplitsWithinLot()
    {
        LotValidationRules.ValidateAllocationAgainstLot(false, "OPEN", 400m, 0m, 800, 0, 250m, 500);
        LotValidationRules.ValidateAllocationAgainstLot(false, "ALLOCATED", 400m, 250m, 800, 500, 150m, 300);
    }

    [Fact]
    public void ValidateAllocationAgainstLot_RejectsOverAllocation()
    {
        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateAllocationAgainstLot(false, "ALLOCATED", 400m, 300m, 800, 600, 100.001m, 200));
        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateAllocationAgainstLot(false, "ALLOCATED", 400m, 300m, 800, 600, 50m, 201));
    }

    [Fact]
    public void ValidateAllocationAgainstLot_RejectsClosedOrCancelledLot()
    {
        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateAllocationAgainstLot(false, "CLOSED", 400m, 0m, 800, 0, 50m, 100));
        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateAllocationAgainstLot(true, "OPEN", 400m, 0m, 800, 0, 50m, 100));
    }

    [Fact]
    public void ValidateStackAndGodownCapacity_RejectsStackWeightAndBagOverflow()
    {
        var weightEx = Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateStackAndGodownCapacity(
                "A-S01", true, "PARTIAL", 1000, 500, 500m, 400m,
                "GD-A", true, 5000m, 400m, 100, 120m));
        Assert.Contains("weight capacity", weightEx.Message);

        var bagEx = Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateStackAndGodownCapacity(
                "A-S01", true, "PARTIAL", 1000, 950, 500m, 200m,
                "GD-A", true, 5000m, 200m, 60, 30m));
        Assert.Contains("bag capacity", bagEx.Message);
    }

    [Fact]
    public void ValidateStackAndGodownCapacity_RejectsGodownOverflowAndBlockedStack()
    {
        var gdEx = Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateStackAndGodownCapacity(
                "A-S01", true, "EMPTY", 1000, 0, 500m, 0m,
                "GD-A", true, 500m, 450m, 100, 100m));
        Assert.Contains("godown", gdEx.Message);

        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateStackAndGodownCapacity(
                "A-S01", true, "BLOCKED", 1000, 0, 500m, 0m,
                "GD-A", true, 5000m, 0m, 100, 50m));

        Assert.Throws<AppException>(() =>
            LotValidationRules.ValidateStackAndGodownCapacity(
                "A-S01", true, "FUMIGATION", 1000, 0, 500m, 0m,
                "GD-A", true, 5000m, 0m, 100, 50m));
    }

    [Theory]
    [InlineData(1000, 0, 500, 0, "EMPTY")]
    [InlineData(1000, 300, 500, 150, "PARTIAL")]
    [InlineData(1000, 1000, 500, 450, "FULL")]
    [InlineData(1000, 900, 500, 500, "FULL")]
    public void DetermineStackStatusAfterAllocation_ReturnsAccurateStatus(
        int maxBags, int newBags, decimal maxWeight, decimal newWeight, string expected)
    {
        Assert.Equal(expected,
            LotValidationRules.DetermineStackStatusAfterAllocation(maxBags, newBags, maxWeight, newWeight));
    }
}
