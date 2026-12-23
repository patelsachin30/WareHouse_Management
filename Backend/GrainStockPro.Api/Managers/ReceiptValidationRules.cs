using GrainStockPro.Api.Common;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Pure, unit-testable rules for Warehouse Receipt numbering, quantity reconciliation,
/// multi-lot consistency, and cancellation eligibility.
/// </summary>
public static class ReceiptValidationRules
{
    public static string FormatReceiptNumber(int year, int sequence)
    {
        if (year < 2000 || year > 2100) throw new AppException("Invalid year for receipt number generation.");
        if (sequence <= 0) throw new AppException("Sequence must be positive.");
        return $"WR-{year}-{sequence:D6}";
    }

    public static void ValidateNoDuplicateLots(IReadOnlyCollection<long> lotIds)
    {
        if (lotIds.Count == 0)
        {
            throw new AppException("A warehouse receipt must contain at least one lot.");
        }

        if (lotIds.Distinct().Count() != lotIds.Count)
        {
            throw new AppException("Duplicate lots are not allowed on the same warehouse receipt.");
        }
    }

    public static void ValidateLotQuantityMatchesReceipt(
        string lotNo,
        decimal lotAvailableWeight,
        int lotAvailableBags,
        decimal? expectedWeight,
        int? expectedBags)
    {
        if (lotAvailableWeight <= 0)
        {
            throw new AppException($"Lot '{lotNo}' has no available quantity to receipt.");
        }

        if (expectedWeight.HasValue && Math.Round(expectedWeight.Value, 3) != Math.Round(lotAvailableWeight, 3))
        {
            throw new AppException(
                $"Receipt quantity ({expectedWeight.Value:0.000}) does not match lot '{lotNo}' available quantity ({lotAvailableWeight:0.000}).");
        }

        if (expectedBags.HasValue && expectedBags.Value != lotAvailableBags)
        {
            throw new AppException(
                $"Receipt bags ({expectedBags.Value}) does not match lot '{lotNo}' available bags ({lotAvailableBags}).");
        }
    }

    public static void ValidateReceiptCancellationEligible(
        bool isCancelled,
        string receiptStatus,
        string pledgeStatus,
        decimal totalReleasedWeight)
    {
        if (isCancelled || receiptStatus == "CANCELLED")
        {
            throw new AppException("Receipt is already cancelled.");
        }

        if (pledgeStatus == "PLEDGED")
        {
            throw new AppException("Pledged warehouse receipts cannot be cancelled until released by the bank.");
        }

        if (totalReleasedWeight > 0 || receiptStatus is "PARTIAL_RELEASED" or "FULL_RELEASED")
        {
            throw new AppException("Receipts with released stock cannot be cancelled.");
        }
    }
}
