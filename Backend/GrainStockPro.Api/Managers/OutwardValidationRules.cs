using GrainStockPro.Api.Common;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Pure, unit-testable rules guaranteeing stock never becomes negative during
/// partial/full outward releases, simultaneous requests, or reversals.
/// </summary>
public static class OutwardValidationRules
{
    public static string FormatOutwardNumber(int year, int seq) =>
        seq > 0 ? $"OUT-{year}-{seq:D6}" : throw new AppException("Sequence must be positive.");

    public static string FormatGatePassNumber(int year, int seq) =>
        seq > 0 ? $"GP-OUT-{year}-{seq:D6}" : throw new AppException("Sequence must be positive.");

    public static void ValidateNoDuplicateLines(IReadOnlyCollection<(long LotId, long AllocationId)> lines)
    {
        if (lines.Count == 0)
        {
            throw new AppException("Outward request must contain at least one lot and stack line.");
        }

        if (lines.Distinct().Count() != lines.Count)
        {
            throw new AppException("Duplicate lot and stack allocation lines are not allowed on the same outward.");
        }
    }

    public static void ValidateSufficientStock(
        string lotNo,
        string stackCode,
        bool lotCancelled,
        bool allocationCancelled,
        decimal lotAvailableWeight,
        int lotAvailableBags,
        decimal allocAvailableWeight,
        int allocAvailableBags,
        decimal stackCurrentWeight,
        int stackCurrentBags,
        decimal requestedWeight,
        int requestedBags)
    {
        if (lotCancelled) throw new AppException($"Lot '{lotNo}' is cancelled.");
        if (allocationCancelled) throw new AppException($"Stack allocation on '{stackCode}' for lot '{lotNo}' is cancelled.");
        if (requestedWeight <= 0) throw new AppException("Requested outward weight must be greater than zero.");
        if (requestedBags < 0) throw new AppException("Requested outward bags cannot be negative.");

        if (requestedWeight > allocAvailableWeight)
        {
            throw new AppException(
                $"Insufficient weight in stack '{stackCode}' for lot '{lotNo}'. Available: {allocAvailableWeight:0.000}, Requested: {requestedWeight:0.000}.");
        }

        if (requestedBags > allocAvailableBags)
        {
            throw new AppException(
                $"Insufficient bags in stack '{stackCode}' for lot '{lotNo}'. Available: {allocAvailableBags}, Requested: {requestedBags}.");
        }

        if (requestedWeight > lotAvailableWeight || requestedBags > lotAvailableBags)
        {
            throw new AppException(
                $"Insufficient lot stock for '{lotNo}'. Available: {lotAvailableWeight:0.000} ({lotAvailableBags} bags).");
        }

        if (requestedWeight > stackCurrentWeight || requestedBags > stackCurrentBags)
        {
            throw new AppException(
                $"Insufficient physical stock in stack '{stackCode}'. Available: {stackCurrentWeight:0.000} ({stackCurrentBags} bags).");
        }
    }

    public static void ValidateCanApprove(string outwardStatus, bool isCancelled)
    {
        if (isCancelled || outwardStatus == "CANCELLED")
        {
            throw new AppException("Cancelled outward request cannot be approved.");
        }

        if (outwardStatus is "APPROVED" or "DISPATCHED")
        {
            throw new ConflictException("Outward request is already approved. Duplicate stock deduction prevented.");
        }

        if (outwardStatus is not ("PENDING_APPROVAL" or "DRAFT"))
        {
            throw new AppException($"Outward request in status '{outwardStatus}' cannot be approved.");
        }
    }

    public static string ComputeReleaseType(bool allLotsFullyReleased) =>
        allLotsFullyReleased ? "FULL" : "PARTIAL";

    public static string ComputeLotStatusAfterRelease(decimal newAvailableWeight, int newAvailableBags) =>
        newAvailableWeight <= 0 && newAvailableBags <= 0 ? "CLOSED" : "PARTIAL_RELEASE";

    public static string ComputeAllocationStatusAfterRelease(decimal newAvailableWeight, int newAvailableBags) =>
        newAvailableWeight <= 0 && newAvailableBags <= 0 ? "RELEASED" : "PARTIAL";

    public static string ComputeStackStatusAfterChange(decimal maxWeight, int maxBags, decimal newWeight, int newBags)
    {
        if (newWeight <= 0 && newBags <= 0) return "EMPTY";
        if (newWeight >= maxWeight || newBags >= maxBags) return "FULL";
        return "PARTIAL";
    }
}
