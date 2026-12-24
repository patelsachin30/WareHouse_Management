using System.Data;
using System.Text.RegularExpressions;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Generates deterministic, tenant- and hierarchy-scoped master codes
/// (Trader, Grain, Warehouse, Godown, Stack) with PostgreSQL advisory locks
/// so concurrent create requests never produce duplicate codes.
/// </summary>
public static partial class MasterCodeGenerator
{
    private const int LockNsTrader = 91000;
    private const int LockNsGrain = 92000;
    private const int LockNsWarehouse = 93000;
    private const int LockNsGodown = 94000;
    private const int LockNsStack = 95000;
    private const int LockNsOrganization = 96000;

    private const int MaxCodeLength = 30;

    public static string GetTraderPrefix(string? traderType)
    {
        return (traderType?.Trim().ToUpperInvariant()) switch
        {
            "FARMER" => "FRM",
            "FPO" => "FPO",
            "MILLER" => "MIL",
            "CORPORATE" => "COR",
            _ => "TRD"
        };
    }

    public static int GetTraderBucket(string? traderType)
    {
        return (traderType?.Trim().ToUpperInvariant()) switch
        {
            "FARMER" => 1,
            "FPO" => 2,
            "MILLER" => 3,
            "CORPORATE" => 4,
            _ => 5
        };
    }

    public static async Task<string> GenerateTraderCodeAsync(
        IDbHelper dbHelper,
        long orgId,
        string? traderType,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        var prefix = GetTraderPrefix(traderType);
        if (tx is not null)
        {
            await AcquireLockAsync(dbHelper, LockNsTrader + GetTraderBucket(traderType), unchecked((int)orgId), tx, ct);
        }

        var pattern = $"^{prefix}-([0-9]+)$";
        var nextSeq = await GetNextSequenceAsync(
            dbHelper,
            "trader_master",
            "trader_code",
            "organization_id = @OrgId",
            new { OrgId = orgId, Pattern = pattern },
            tx,
            ct);

        while (true)
        {
            var candidate = $"{prefix}-{nextSeq:D4}";
            var exists = await ExistsAsync(
                dbHelper,
                "trader_master",
                "organization_id = @OrgId AND UPPER(trader_code) = @Code",
                new { OrgId = orgId, Code = candidate },
                tx,
                ct);
            if (!exists) return candidate;
            nextSeq++;
        }
    }

    public static async Task<string> GenerateGrainCodeAsync(
        IDbHelper dbHelper,
        long orgId,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        const string prefix = "GRN";
        if (tx is not null)
        {
            await AcquireLockAsync(dbHelper, LockNsGrain, (int)(orgId % int.MaxValue), tx, ct);
        }

        var pattern = $"^{prefix}-([0-9]+)$";
        var nextSeq = await GetNextSequenceAsync(
            dbHelper,
            "grain_master",
            "grain_code",
            "organization_id = @OrgId",
            new { OrgId = orgId, Pattern = pattern },
            tx,
            ct);

        while (true)
        {
            var candidate = $"{prefix}-{nextSeq:D3}";
            var exists = await ExistsAsync(
                dbHelper,
                "grain_master",
                "organization_id = @OrgId AND UPPER(grain_code) = @Code",
                new { OrgId = orgId, Code = candidate },
                tx,
                ct);
            if (!exists) return candidate;
            nextSeq++;
        }
    }

    public static async Task<string> GenerateWarehouseCodeAsync(
        IDbHelper dbHelper,
        long orgId,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        if (tx is not null)
        {
            await AcquireLockAsync(dbHelper, LockNsWarehouse, (int)(orgId % int.MaxValue), tx, ct);
        }

        var orgCode = await dbHelper.ExecuteScalarAsync<string?>(
            "SELECT organization_code FROM organization_master WHERE organization_id = @OrgId;",
            new { OrgId = orgId },
            tx,
            cancellationToken: ct);

        var orgPrefix = SanitizeAlphaNum(orgCode, 3);
        var prefix = string.IsNullOrEmpty(orgPrefix) ? "WH" : $"{orgPrefix}-WH";
        var pattern = $"^{prefix}-([0-9]+)$";

        var nextSeq = await GetNextSequenceAsync(
            dbHelper,
            "warehouse_master",
            "warehouse_code",
            "organization_id = @OrgId",
            new { OrgId = orgId, Pattern = pattern },
            tx,
            ct);

        while (true)
        {
            var candidate = $"{prefix}-{nextSeq:D3}";
            var exists = await ExistsAsync(
                dbHelper,
                "warehouse_master",
                "organization_id = @OrgId AND UPPER(warehouse_code) = @Code",
                new { OrgId = orgId, Code = candidate },
                tx,
                ct);
            if (!exists) return candidate;
            nextSeq++;
        }
    }

    public static async Task<string> GenerateGodownCodeAsync(
        IDbHelper dbHelper,
        long orgId,
        long warehouseId,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        if (tx is not null)
        {
            await AcquireLockAsync(dbHelper, LockNsGodown + unchecked((int)(orgId % 1000)), unchecked((int)warehouseId), tx, ct);
        }

        var warehouseCode = await dbHelper.ExecuteScalarAsync<string?>(
            "SELECT warehouse_code FROM warehouse_master WHERE organization_id = @OrgId AND warehouse_id = @WarehouseId;",
            new { OrgId = orgId, WarehouseId = warehouseId },
            tx,
            cancellationToken: ct)
            ?? throw new NotFoundException("Selected warehouse not found in your organization.");

        // Reserve room for "-GD-" (4 chars) + up to 4 digits so total always <= 30 chars.
        var whPrefix = SanitizeCodePrefix(warehouseCode, MaxCodeLength - 8);
        var prefix = $"{whPrefix}-GD";
        var pattern = $"^{prefix}-([0-9]+)$";

        var nextSeq = await GetNextSequenceAsync(
            dbHelper,
            "godown_master",
            "godown_code",
            "organization_id = @OrgId AND warehouse_id = @WarehouseId",
            new { OrgId = orgId, WarehouseId = warehouseId, Pattern = pattern },
            tx,
            ct);

        while (true)
        {
            var candidate = $"{prefix}-{nextSeq:D2}";
            var exists = await ExistsAsync(
                dbHelper,
                "godown_master",
                "organization_id = @OrgId AND warehouse_id = @WarehouseId AND UPPER(godown_code) = @Code",
                new { OrgId = orgId, WarehouseId = warehouseId, Code = candidate },
                tx,
                ct);
            if (!exists) return candidate;
            nextSeq++;
        }
    }

    public static async Task<string> GenerateStackCodeAsync(
        IDbHelper dbHelper,
        long orgId,
        long godownId,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        if (tx is not null)
        {
            await AcquireLockAsync(dbHelper, LockNsStack + unchecked((int)(orgId % 1000)), unchecked((int)godownId), tx, ct);
        }

        var godownCode = await dbHelper.ExecuteScalarAsync<string?>(
            "SELECT godown_code FROM godown_master WHERE organization_id = @OrgId AND godown_id = @GodownId;",
            new { OrgId = orgId, GodownId = godownId },
            tx,
            cancellationToken: ct)
            ?? throw new NotFoundException("Selected godown not found in your organization.");

        // Reserve room for "-ST-" (4 chars) + up to 4 digits so total always <= 30 chars.
        var gdPrefix = SanitizeCodePrefix(godownCode, MaxCodeLength - 8);
        var prefix = $"{gdPrefix}-ST";
        var pattern = $"^{prefix}-([0-9]+)$";

        var nextSeq = await GetNextSequenceAsync(
            dbHelper,
            "stack_master",
            "stack_code",
            "organization_id = @OrgId AND godown_id = @GodownId",
            new { OrgId = orgId, GodownId = godownId, Pattern = pattern },
            tx,
            ct);

        while (true)
        {
            var candidate = $"{prefix}-{nextSeq:D2}";
            var exists = await ExistsAsync(
                dbHelper,
                "stack_master",
                "organization_id = @OrgId AND godown_id = @GodownId AND UPPER(stack_code) = @Code",
                new { OrgId = orgId, GodownId = godownId, Code = candidate },
                tx,
                ct);
            if (!exists) return candidate;
            nextSeq++;
        }
    }

    public static async Task<string> GenerateOrganizationCodeAsync(
        IDbHelper dbHelper,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        const string prefix = "ORG";
        if (tx is not null)
        {
            await AcquireLockAsync(dbHelper, LockNsOrganization, 1, tx, ct);
        }

        var pattern = $"^{prefix}-([0-9]+)$";
        var nextSeq = await GetNextSequenceAsync(
            dbHelper,
            "organization_master",
            "organization_code",
            "1 = 1",
            new { Pattern = pattern },
            tx,
            ct);

        while (true)
        {
            var candidate = $"{prefix}-{nextSeq:D4}";
            var exists = await ExistsAsync(
                dbHelper,
                "organization_master",
                "UPPER(organization_code) = @Code",
                new { Code = candidate },
                tx,
                ct);
            if (!exists) return candidate;
            nextSeq++;
        }
    }

    private static Task AcquireLockAsync(
        IDbHelper dbHelper, int lockNamespace, int lockKey, IDbTransaction tx, CancellationToken ct)
        => dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockNs, @LockKey);",
            new { LockNs = lockNamespace, LockKey = lockKey },
            tx,
            cancellationToken: ct);

    private static Task<int> GetNextSequenceAsync(
        IDbHelper dbHelper,
        string tableName,
        string columnName,
        string whereClause,
        object param,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        var sql = $"""
            SELECT COALESCE(
                MAX(
                    CASE
                        WHEN SUBSTRING(UPPER({columnName}) FROM @Pattern) ~ '^[0-9]+$'
                        THEN CAST(SUBSTRING(UPPER({columnName}) FROM @Pattern) AS INT)
                        ELSE 0
                    END
                ),
                0
            ) + 1
            FROM {tableName}
            WHERE {whereClause};
            """;

        return dbHelper.ExecuteScalarAsync<int>(sql, param, tx, cancellationToken: ct);
    }

    private static Task<bool> ExistsAsync(
        IDbHelper dbHelper,
        string tableName,
        string whereClause,
        object param,
        IDbTransaction? tx,
        CancellationToken ct)
    {
        var sql = $"SELECT EXISTS (SELECT 1 FROM {tableName} WHERE {whereClause});";
        return dbHelper.ExecuteScalarAsync<bool>(sql, param, tx, cancellationToken: ct);
    }

    private static string SanitizeAlphaNum(string? raw, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var clean = NonAlphaNumRegex().Replace(raw.Trim().ToUpperInvariant(), string.Empty);
        return clean.Length <= maxLen ? clean : clean[..maxLen];
    }

    private static string SanitizeCodePrefix(string raw, int maxLen)
    {
        var clean = NonCodeCharRegex().Replace(raw.Trim().ToUpperInvariant(), string.Empty).Trim('-');
        if (clean.Length > maxLen)
        {
            clean = clean[..maxLen].TrimEnd('-');
        }
        return string.IsNullOrEmpty(clean) ? "LOC" : clean;
    }

    [GeneratedRegex("[^A-Z0-9]")]
    private static partial Regex NonAlphaNumRegex();

    [GeneratedRegex("[^A-Z0-9-]")]
    private static partial Regex NonCodeCharRegex();
}
