namespace GrainStockPro.Api.Common;

public static class UnitConversionHelper
{
    /// <summary>
    /// Converts a weight quantity between units using their kilogram conversion factors (base_factor_kg).
    /// Rounds to 3 decimal places matching PostgreSQL NUMERIC(18,3).
    /// </summary>
    public static decimal ConvertWeight(decimal weight, decimal fromFactorKg, decimal toFactorKg)
    {
        if (fromFactorKg <= 0 || toFactorKg <= 0)
        {
            throw new AppException("Unit conversion factors must be greater than zero.");
        }

        if (fromFactorKg == toFactorKg)
        {
            return Math.Round(weight, 3, MidpointRounding.AwayFromZero);
        }

        return Math.Round((weight * fromFactorKg) / toFactorKg, 3, MidpointRounding.AwayFromZero);
    }

    public static decimal ToQuintals(decimal weight, decimal fromFactorKg)
        => ConvertWeight(weight, fromFactorKg, 100m);
}
