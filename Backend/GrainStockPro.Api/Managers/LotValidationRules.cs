using GrainStockPro.Api.Common;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Pure, unit-testable domain validation rules for Lot creation, stack capacity,
/// and godown capacity checks. Called inside DB transactions with FOR UPDATE locks.
/// </summary>
public static class LotValidationRules
{
    /// <summary>
    /// Formats a unique lot number as GW-YYYY-000001.
    /// </summary>
    public static string FormatLotNumber(int year, int sequence)
    {
        if (year < 2000 || year > 2100)
        {
            throw new AppException("Invalid year for lot number generation.");
        }

        if (sequence <= 0)
        {
            throw new AppException("Sequence must be a positive integer.");
        }

        return $"GW-{year}-{sequence:D6}";
    }

    public static void ValidateLotAgainstInward(
        string inwardStatus,
        bool inwardIsCancelled,
        decimal inwardNetWeight,
        decimal alreadyLottedWeight,
        int inwardActualBags,
        int alreadyLottedBags,
        decimal requestedWeight,
        int requestedBags)
    {
        if (inwardIsCancelled)
        {
            throw new AppException("Cannot create a lot from a cancelled inward entry.");
        }

        if (inwardStatus is "DRAFT" or "GATE_IN" or "CANCELLED")
        {
            throw new AppException("Inward entry must be submitted (WEIGHED or QUALITY_CHECKED) before creating lots.");
        }

        if (requestedWeight <= 0)
        {
            throw new AppException("Lot initial weight must be greater than zero.");
        }

        if (requestedBags < 0)
        {
            throw new AppException("Lot initial bags cannot be negative.");
        }

        var remainingWeight = Math.Round(inwardNetWeight - alreadyLottedWeight, 3);
        if (requestedWeight > remainingWeight)
        {
            throw new AppException(
                $"Lot weight ({requestedWeight:0.000}) exceeds inward's remaining available weight ({remainingWeight:0.000}).");
        }

        if (inwardActualBags > 0)
        {
            var remainingBags = inwardActualBags - alreadyLottedBags;
            if (requestedBags > remainingBags)
            {
                throw new AppException(
                    $"Lot bags ({requestedBags}) exceeds inward's remaining available bags ({remainingBags}).");
            }
        }
    }

    public static void ValidateAllocationAgainstLot(
        bool lotIsCancelled,
        string lotStatus,
        decimal lotInitialWeight,
        decimal lotAlreadyAllocatedWeight,
        int lotInitialBags,
        int lotAlreadyAllocatedBags,
        decimal requestedWeight,
        int requestedBags)
    {
        if (lotIsCancelled || lotStatus == "CANCELLED")
        {
            throw new AppException("Cannot allocate a cancelled lot.");
        }

        if (lotStatus == "CLOSED")
        {
            throw new AppException("Cannot allocate a closed lot.");
        }

        if (requestedWeight <= 0)
        {
            throw new AppException("Allocated weight must be greater than zero.");
        }

        if (requestedBags < 0)
        {
            throw new AppException("Allocated bags cannot be negative.");
        }

        var remainingWeight = Math.Round(lotInitialWeight - lotAlreadyAllocatedWeight, 3);
        if (requestedWeight > remainingWeight)
        {
            throw new AppException(
                $"Allocation weight ({requestedWeight:0.000}) exceeds lot's unallocated weight ({remainingWeight:0.000}).");
        }

        if (lotInitialBags > 0)
        {
            var remainingBags = lotInitialBags - lotAlreadyAllocatedBags;
            if (requestedBags > remainingBags)
            {
                throw new AppException(
                    $"Allocation bags ({requestedBags}) exceeds lot's unallocated bags ({remainingBags}).");
            }
        }
    }

    public static void ValidateStackAndGodownCapacity(
        string stackCode,
        bool stackIsActive,
        string stackStatus,
        int stackMaxBags,
        int stackCurrentBags,
        decimal stackMaxWeight,
        decimal stackCurrentWeight,
        string godownCode,
        bool godownIsActive,
        decimal godownTotalCapacity,
        decimal godownOccupiedCapacity,
        int requestedBags,
        decimal requestedWeight)
    {
        if (!stackIsActive)
        {
            throw new AppException($"Stack '{stackCode}' is inactive and cannot accept stock.");
        }

        if (stackStatus is "BLOCKED" or "FUMIGATION")
        {
            throw new AppException($"Stack '{stackCode}' is currently '{stackStatus}' and unavailable for allocation.");
        }

        if (!godownIsActive)
        {
            throw new AppException($"Godown '{godownCode}' is inactive and cannot accept stock.");
        }

        var availableStackBags = stackMaxBags - stackCurrentBags;
        if (requestedBags > availableStackBags)
        {
            throw new AppException(
                $"Insufficient bag capacity in stack '{stackCode}'. Available: {availableStackBags}, Requested: {requestedBags}.");
        }

        var availableStackWeight = Math.Round(stackMaxWeight - stackCurrentWeight, 3);
        if (requestedWeight > availableStackWeight)
        {
            throw new AppException(
                $"Insufficient weight capacity in stack '{stackCode}'. Available: {availableStackWeight:0.000}, Requested: {requestedWeight:0.000}.");
        }

        var availableGodownCapacity = Math.Round(godownTotalCapacity - godownOccupiedCapacity, 3);
        if (requestedWeight > availableGodownCapacity)
        {
            throw new AppException(
                $"Insufficient capacity in godown '{godownCode}'. Available: {availableGodownCapacity:0.000}, Requested: {requestedWeight:0.000}.");
        }
    }

    public static string DetermineStackStatusAfterAllocation(
        int maxBags, int newCurrentBags, decimal maxWeight, decimal newCurrentWeight)
    {
        if (newCurrentWeight >= maxWeight || newCurrentBags >= maxBags)
        {
            return "FULL";
        }

        return newCurrentWeight > 0 || newCurrentBags > 0 ? "PARTIAL" : "EMPTY";
    }
}
