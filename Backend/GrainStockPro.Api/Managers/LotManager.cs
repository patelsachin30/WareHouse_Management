using System.Data;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

/// <summary>
/// Transactional Lot Management engine.
/// Generates unique GW-YYYY-000001 lot numbers, validates inward remaining balance,
/// supports multi-godown / multi-stack allocations with strict capacity locking,
/// and posts immutable Stock_Ledger entries.
/// </summary>
public sealed class LotManager : ILotManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public LotManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<LotDto>> GetPagedAsync(LotFilterDto filter, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var orgId = _tenant.OrganizationId;
        var lotNoPattern = string.IsNullOrWhiteSpace(filter.LotNo) ? null : $"%{filter.LotNo.Trim()}%";
        var status = string.IsNullOrWhiteSpace(filter.Status) ? null : filter.Status.Trim().ToUpperInvariant();

        const string whereSql = """
            WHERE l.organization_id = @OrgId
              AND (@TraderId::BIGINT IS NULL OR l.trader_id = @TraderId)
              AND (@GrainId::BIGINT IS NULL OR l.grain_id = @GrainId)
              AND (@WarehouseId::BIGINT IS NULL OR l.warehouse_id = @WarehouseId)
              AND (@FromDate::DATE IS NULL OR l.deposit_date >= @FromDate)
              AND (@ToDate::DATE IS NULL OR l.deposit_date <= @ToDate)
              AND (@Status::TEXT IS NULL OR l.lot_status = @Status)
              AND (@LotNoPattern::TEXT IS NULL OR l.lot_no ILIKE @LotNoPattern)
              AND (@GodownId::BIGINT IS NULL OR EXISTS (
                    SELECT 1 FROM lot_allocation la
                    WHERE la.organization_id = l.organization_id
                      AND la.lot_id = l.lot_id
                      AND la.godown_id = @GodownId
                      AND la.is_cancelled = FALSE
              ))
              AND (@StackId::BIGINT IS NULL OR EXISTS (
                    SELECT 1 FROM lot_allocation la
                    WHERE la.organization_id = l.organization_id
                      AND la.lot_id = l.lot_id
                      AND la.stack_id = @StackId
                      AND la.is_cancelled = FALSE
              ))
            """;

        var countSql = $"SELECT COUNT(*)::INT FROM lot_master l {whereSql};";
        var listSql = $"""
            SELECT
                l.lot_id, l.organization_id, l.lot_no,
                l.inward_id, i.inward_no,
                l.warehouse_id, w.warehouse_name,
                l.trader_id, t.business_name AS trader_name,
                l.grain_id, g.grain_name,
                l.unit_id, u.unit_code,
                l.crop_year, l.grade_code, l.bag_type, l.moisture_pct,
                l.initial_bags, l.initial_weight, l.net_dry_weight,
                l.allocated_bags, l.allocated_weight,
                (l.initial_bags - l.allocated_bags) AS unallocated_bags,
                (l.initial_weight - l.allocated_weight) AS unallocated_weight,
                l.released_bags, l.released_weight, l.shrinkage_weight,
                l.available_bags, l.available_weight,
                l.monthly_storage_rate, l.declared_rate_per_unit,
                l.deposit_date, l.expected_release_date,
                l.lot_status, l.approval_status, l.is_cancelled, l.cancellation_reason,
                COALESCE(asum.alloc_count, 0)::INT AS allocation_count,
                asum.stack_summary,
                l.created_on, l.modified_on
            FROM lot_master l
            INNER JOIN inward_transaction i ON i.organization_id = l.organization_id AND i.inward_id = l.inward_id
            INNER JOIN warehouse_master w ON w.organization_id = l.organization_id AND w.warehouse_id = l.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = l.organization_id AND t.trader_id = l.trader_id
            INNER JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            INNER JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            LEFT JOIN LATERAL (
                SELECT
                    COUNT(*)::INT AS alloc_count,
                    STRING_AGG(DISTINCT gd.godown_code || '/' || sm.stack_code, ', ') AS stack_summary
                FROM lot_allocation la
                INNER JOIN godown_master gd ON gd.organization_id = la.organization_id AND gd.godown_id = la.godown_id
                INNER JOIN stack_master sm ON sm.organization_id = la.organization_id AND sm.stack_id = la.stack_id
                WHERE la.organization_id = l.organization_id AND la.lot_id = l.lot_id AND la.is_cancelled = FALSE
            ) asum ON TRUE
            {whereSql}
            ORDER BY l.deposit_date DESC, l.lot_id DESC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new
        {
            OrgId = orgId,
            filter.TraderId,
            filter.GrainId,
            filter.WarehouseId,
            filter.GodownId,
            filter.StackId,
            LotNoPattern = lotNoPattern,
            filter.FromDate,
            filter.ToDate,
            Status = status,
            PageSize = pageSize,
            Offset = offset
        };

        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<LotDto>(listSql, param, cancellationToken: ct);
        return PagedResult<LotDto>.Create(items, total, page, pageSize);
    }

    public async Task<LotDto> GetByIdAsync(long lotId, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;

        const string sql = """
            SELECT
                l.lot_id, l.organization_id, l.lot_no,
                l.inward_id, i.inward_no,
                l.warehouse_id, w.warehouse_name,
                l.trader_id, t.business_name AS trader_name,
                l.grain_id, g.grain_name,
                l.unit_id, u.unit_code,
                l.crop_year, l.grade_code, l.bag_type, l.moisture_pct,
                l.initial_bags, l.initial_weight, l.net_dry_weight,
                l.allocated_bags, l.allocated_weight,
                (l.initial_bags - l.allocated_bags) AS unallocated_bags,
                (l.initial_weight - l.allocated_weight) AS unallocated_weight,
                l.released_bags, l.released_weight, l.shrinkage_weight,
                l.available_bags, l.available_weight,
                l.monthly_storage_rate, l.declared_rate_per_unit,
                l.deposit_date, l.expected_release_date,
                l.lot_status, l.approval_status, l.is_cancelled, l.cancellation_reason,
                l.created_on, l.modified_on
            FROM lot_master l
            INNER JOIN inward_transaction i ON i.organization_id = l.organization_id AND i.inward_id = l.inward_id
            INNER JOIN warehouse_master w ON w.organization_id = l.organization_id AND w.warehouse_id = l.warehouse_id
            INNER JOIN trader_master t ON t.organization_id = l.organization_id AND t.trader_id = l.trader_id
            INNER JOIN grain_master g ON g.organization_id = l.organization_id AND g.grain_id = l.grain_id
            INNER JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE l.organization_id = @OrgId AND l.lot_id = @LotId;
            """;

        var header = await _dbHelper.QueryFirstOrDefaultAsync<LotDto>(
            sql, new { OrgId = orgId, LotId = lotId }, cancellationToken: ct)
            ?? throw new NotFoundException("Lot not found in your organization.");

        var allocations = await GetAllocationHistoryAsync(lotId, ct);

        const string qtSql = """
            SELECT
                q.quality_test_id, q.organization_id, q.test_no, q.inward_id, i.inward_no,
                q.lot_id, l.lot_no, q.grain_id, g.grain_name, q.unit_id, u.unit_code,
                q.sample_code, q.sample_weight, q.moisture_pct, q.foreign_matter_pct, q.damaged_grain_pct,
                q.broken_grain_pct, q.weevilled_grain_pct, q.shrivelled_pct, q.oil_content_pct,
                q.odour_status, q.live_infestation, q.grade_code, q.test_result,
                COALESCE(q.inspector_name, usr.full_name) AS inspector_name,
                q.tested_on, q.remarks, q.approval_status, q.is_cancelled, q.created_on
            FROM quality_test q
            INNER JOIN inward_transaction i ON i.organization_id = q.organization_id AND i.inward_id = q.inward_id
            LEFT JOIN lot_master l ON l.organization_id = q.organization_id AND l.lot_id = q.lot_id
            INNER JOIN grain_master g ON g.organization_id = q.organization_id AND g.grain_id = q.grain_id
            INNER JOIN unit_master u ON u.organization_id = q.organization_id AND u.unit_id = q.unit_id
            LEFT JOIN user_master usr ON usr.organization_id = q.organization_id AND usr.user_id = q.tested_by
            WHERE q.organization_id = @OrgId AND (q.lot_id = @LotId OR (q.lot_id IS NULL AND q.inward_id = @InwardId))
            ORDER BY q.tested_on DESC;
            """;

        var qualityTests = await _dbHelper.QueryAsync<QualityTestDto>(
            qtSql, new { OrgId = orgId, LotId = lotId, header.InwardId }, cancellationToken: ct);

        return new LotDto
        {
            LotId = header.LotId,
            OrganizationId = header.OrganizationId,
            LotNo = header.LotNo,
            InwardId = header.InwardId,
            InwardNo = header.InwardNo,
            WarehouseId = header.WarehouseId,
            WarehouseName = header.WarehouseName,
            TraderId = header.TraderId,
            TraderName = header.TraderName,
            GrainId = header.GrainId,
            GrainName = header.GrainName,
            UnitId = header.UnitId,
            UnitCode = header.UnitCode,
            CropYear = header.CropYear,
            GradeCode = header.GradeCode,
            BagType = header.BagType,
            MoisturePct = header.MoisturePct,
            InitialBags = header.InitialBags,
            InitialWeight = header.InitialWeight,
            NetDryWeight = header.NetDryWeight,
            AllocatedBags = header.AllocatedBags,
            AllocatedWeight = header.AllocatedWeight,
            UnallocatedBags = header.UnallocatedBags,
            UnallocatedWeight = header.UnallocatedWeight,
            ReleasedBags = header.ReleasedBags,
            ReleasedWeight = header.ReleasedWeight,
            ShrinkageWeight = header.ShrinkageWeight,
            AvailableBags = header.AvailableBags,
            AvailableWeight = header.AvailableWeight,
            MonthlyStorageRate = header.MonthlyStorageRate,
            DeclaredRatePerUnit = header.DeclaredRatePerUnit,
            DepositDate = header.DepositDate,
            ExpectedReleaseDate = header.ExpectedReleaseDate,
            LotStatus = header.LotStatus,
            ApprovalStatus = header.ApprovalStatus,
            IsCancelled = header.IsCancelled,
            CancellationReason = header.CancellationReason,
            AllocationCount = allocations.Count(a => !a.IsCancelled),
            CreatedOn = header.CreatedOn,
            ModifiedOn = header.ModifiedOn,
            Allocations = allocations,
            QualityTests = qualityTests
        };
    }

    public async Task<LotDto> CreateAsync(CreateLotRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        var newLotId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            // Lock parent inward row to prevent concurrent over-lotting
            const string inwardSql = """
                SELECT warehouse_id, trader_id, grain_id, unit_id, actual_bags, actual_net_weight, inward_status, is_cancelled
                FROM inward_transaction
                WHERE organization_id = @OrgId AND inward_id = @InwardId
                FOR UPDATE;
                """;

            var inward = await _dbHelper.QueryFirstOrDefaultAsync<InwardLockRow>(
                inwardSql, new { OrgId = orgId, request.InwardId }, tx, cancellationToken: ct)
                ?? throw new NotFoundException("Inward entry not found in your organization.");

            const string existingLotsSql = """
                SELECT COALESCE(SUM(initial_weight), 0.000) AS lotted_weight,
                       COALESCE(SUM(initial_bags), 0)::INT AS lotted_bags
                FROM lot_master
                WHERE organization_id = @OrgId AND inward_id = @InwardId AND is_cancelled = FALSE;
                """;

            var totals = await _dbHelper.QueryFirstOrDefaultAsync<(decimal LottedWeight, int LottedBags)>(
                existingLotsSql, new { OrgId = orgId, request.InwardId }, tx, cancellationToken: ct);

            LotValidationRules.ValidateLotAgainstInward(
                inward.InwardStatus, inward.IsCancelled,
                inward.ActualNetWeight, totals.LottedWeight,
                inward.ActualBags, totals.LottedBags,
                request.InitialWeight, request.InitialBags);

            // Block lot creation if latest quality inspection for this inward failed (H-8)
            var latestQualityResult = await _dbHelper.ExecuteScalarAsync<string?>("""
                SELECT test_result
                FROM quality_test
                WHERE organization_id = @OrgId AND inward_id = @InwardId AND lot_id IS NULL AND is_cancelled = FALSE
                ORDER BY tested_on DESC, quality_test_id DESC
                LIMIT 1;
                """, new { OrgId = orgId, request.InwardId }, tx, cancellationToken: ct);
            if (string.Equals(latestQualityResult, "FAIL", StringComparison.OrdinalIgnoreCase))
            {
                throw new AppException("Cannot create a lot because the latest quality inspection for this inward FAILED.");
            }

            // Prevent duplicate Lot_No (auto-generated GW-YYYY-000001 or validated custom)
            var lotNo = string.IsNullOrWhiteSpace(request.CustomLotNo)
                ? await GenerateLotNumberAsync(orgId, request.DepositDate.Year, tx, ct)
                : request.CustomLotNo.Trim().ToUpperInvariant();

            var duplicate = await _dbHelper.ExecuteScalarAsync<bool>(
                "SELECT EXISTS (SELECT 1 FROM lot_master WHERE organization_id = @OrgId AND UPPER(lot_no) = @LotNo);",
                new { OrgId = orgId, LotNo = lotNo }, tx, cancellationToken: ct);
            if (duplicate)
            {
                throw new ConflictException($"Lot number '{lotNo}' already exists in your organization.");
            }

            const string insertLotSql = """
                INSERT INTO lot_master (
                    organization_id, lot_no, inward_id, warehouse_id, trader_id, grain_id, unit_id,
                    crop_year, grade_code, bag_type, moisture_pct,
                    initial_bags, initial_weight, net_dry_weight,
                    allocated_bags, allocated_weight, released_bags, released_weight, shrinkage_weight,
                    available_bags, available_weight, monthly_storage_rate, declared_rate_per_unit,
                    deposit_date, expected_release_date, lot_status, approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @LotNo, @InwardId, @WarehouseId, @TraderId, @GrainId, @UnitId,
                    @CropYear, @GradeCode, @BagType, @MoisturePct,
                    @InitialBags, @InitialWeight, @InitialWeight,
                    0, 0.000, 0, 0.000, 0.000,
                    @InitialBags, @InitialWeight, @MonthlyStorageRate, @DeclaredRatePerUnit,
                    @DepositDate, @ExpectedReleaseDate, 'OPEN', 'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING lot_id;
                """;

            var lotId = await _dbHelper.ExecuteScalarAsync<long>(insertLotSql, new
            {
                OrgId = orgId,
                LotNo = lotNo,
                request.InwardId,
                inward.WarehouseId,
                inward.TraderId,
                inward.GrainId,
                inward.UnitId,
                CropYear = request.CropYear?.Trim(),
                request.GradeCode,
                request.BagType,
                request.MoisturePct,
                request.InitialBags,
                request.InitialWeight,
                request.MonthlyStorageRate,
                request.DeclaredRatePerUnit,
                request.DepositDate,
                request.ExpectedReleaseDate,
                UserId = userId
            }, tx, cancellationToken: ct);

            // If initial stack allocations were provided, execute them atomically
            if (request.Allocations is { Count: > 0 })
            {
                await ExecuteAllocationsInsideTxAsync(orgId, lotId, userId, request.Allocations, tx, ct);
            }

            // If the inward is now completely lotted, update inward_status to LOT_CREATED
            var remainingAfter = Math.Round(inward.ActualNetWeight - (totals.LottedWeight + request.InitialWeight), 3);
            if (remainingAfter == 0)
            {
                await _dbHelper.ExecuteAsync(
                    "UPDATE inward_transaction SET inward_status = 'LOT_CREATED', modified_by = @UserId WHERE organization_id = @OrgId AND inward_id = @InwardId;",
                    new { UserId = userId, OrgId = orgId, request.InwardId }, tx, cancellationToken: ct);
            }

            return lotId;
        }, cancellationToken: ct);

        return await GetByIdAsync(newLotId, ct);
    }

    public async Task<LotDto> AllocateAsync(long lotId, AllocateLotRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var userId = _tenant.UserId;

        await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            await ExecuteAllocationsInsideTxAsync(orgId, lotId, userId, request.Allocations, tx, ct);
            return true;
        }, cancellationToken: ct);

        return await GetByIdAsync(lotId, ct);
    }

    public async Task<IReadOnlyList<LotAllocationDto>> GetAllocationHistoryAsync(long lotId, CancellationToken ct = default)
    {
        const string sql = """
            SELECT
                la.allocation_id, la.lot_id, l.lot_no,
                la.warehouse_id, w.warehouse_name,
                la.godown_id, g.godown_name,
                la.stack_id, s.stack_code, s.stack_name,
                la.allocation_seq, la.unit_id, u.unit_code,
                la.allocated_bags, la.allocated_weight,
                la.released_bags, la.released_weight,
                la.available_bags, la.available_weight,
                la.allocation_date, la.allocation_status,
                la.is_cancelled, la.cancellation_reason, la.created_on
            FROM lot_allocation la
            INNER JOIN lot_master l ON l.organization_id = la.organization_id AND l.lot_id = la.lot_id
            INNER JOIN warehouse_master w ON w.organization_id = la.organization_id AND w.warehouse_id = la.warehouse_id
            INNER JOIN godown_master g ON g.organization_id = la.organization_id AND g.godown_id = la.godown_id
            INNER JOIN stack_master s ON s.organization_id = la.organization_id AND s.stack_id = la.stack_id
            INNER JOIN unit_master u ON u.organization_id = la.organization_id AND u.unit_id = la.unit_id
            WHERE la.organization_id = @OrgId AND la.lot_id = @LotId
            ORDER BY la.allocation_seq ASC, la.allocation_id ASC;
            """;

        return await _dbHelper.QueryAsync<LotAllocationDto>(
            sql, new { OrgId = _tenant.OrganizationId, LotId = lotId }, cancellationToken: ct);
    }

    private async Task ExecuteAllocationsInsideTxAsync(
        long orgId,
        long lotId,
        long userId,
        IReadOnlyList<CreateLotAllocationItemDto> allocations,
        IDbTransaction tx,
        CancellationToken ct)
    {
        const string lotLockSql = """
            SELECT l.lot_id, l.inward_id, l.warehouse_id, l.trader_id, l.grain_id, l.unit_id,
                   u.base_factor_kg AS unit_factor_kg,
                   l.initial_bags, l.initial_weight, l.allocated_bags, l.allocated_weight,
                   l.released_weight, l.lot_status, l.is_cancelled
            FROM lot_master l
            JOIN unit_master u ON u.organization_id = l.organization_id AND u.unit_id = l.unit_id
            WHERE l.organization_id = @OrgId AND l.lot_id = @LotId
            FOR UPDATE OF l;
            """;

        var lot = await _dbHelper.QueryFirstOrDefaultAsync<LotLockRow>(
            lotLockSql, new { OrgId = orgId, LotId = lotId }, tx, cancellationToken: ct)
            ?? throw new NotFoundException("Lot not found in your organization.");

        var runningAllocatedBags = lot.AllocatedBags;
        var runningAllocatedWeight = lot.AllocatedWeight;

        var nextSeq = await _dbHelper.ExecuteScalarAsync<int>(
            "SELECT COALESCE(MAX(allocation_seq), 0)::INT + 1 FROM lot_allocation WHERE organization_id = @OrgId AND lot_id = @LotId;",
            new { OrgId = orgId, LotId = lotId }, tx, cancellationToken: ct);

        // Sort by (GodownId, StackId) to eliminate cross-lot deadlock risk under concurrent allocations (M-5)
        var sortedAllocations = allocations
            .OrderBy(a => a.GodownId)
            .ThenBy(a => a.StackId)
            .ToList();

        foreach (var item in sortedAllocations)
        {
            LotValidationRules.ValidateAllocationAgainstLot(
                lot.IsCancelled, lot.LotStatus,
                lot.InitialWeight, runningAllocatedWeight,
                lot.InitialBags, runningAllocatedBags,
                item.AllocatedWeight, item.AllocatedBags);

            // Lock godown and stack in consistent parent->child order
            const string godownLockSql = """
                SELECT g.godown_id, g.godown_code, g.total_capacity, g.occupied_capacity, g.is_active,
                       u.base_factor_kg AS capacity_factor_kg
                FROM godown_master g
                JOIN unit_master u ON u.organization_id = g.organization_id AND u.unit_id = g.capacity_unit_id
                WHERE g.organization_id = @OrgId AND g.warehouse_id = @WarehouseId AND g.godown_id = @GodownId
                FOR UPDATE OF g;
                """;
            var godown = await _dbHelper.QueryFirstOrDefaultAsync<GodownLockRow>(
                godownLockSql, new { OrgId = orgId, lot.WarehouseId, item.GodownId }, tx, cancellationToken: ct)
                ?? throw new AppException("Selected godown does not belong to the lot's warehouse.");

            const string stackLockSql = """
                SELECT s.stack_id, s.stack_code, s.max_bags, s.current_bags, s.max_weight, s.current_weight,
                       s.stack_status, s.is_active, u.base_factor_kg AS capacity_factor_kg
                FROM stack_master s
                JOIN unit_master u ON u.organization_id = s.organization_id AND u.unit_id = s.capacity_unit_id
                WHERE s.organization_id = @OrgId AND s.warehouse_id = @WarehouseId AND s.godown_id = @GodownId AND s.stack_id = @StackId
                FOR UPDATE OF s;
                """;
            var stack = await _dbHelper.QueryFirstOrDefaultAsync<StackLockRow>(
                stackLockSql, new { OrgId = orgId, lot.WarehouseId, item.GodownId, item.StackId }, tx, cancellationToken: ct)
                ?? throw new AppException("Selected stack does not belong to the specified godown and warehouse.");

            // Normalize allocation weight into stack's and godown's capacity units (C-3)
            var weightInStackUnit = UnitConversionHelper.ConvertWeight(item.AllocatedWeight, lot.UnitFactorKg, stack.CapacityFactorKg);
            var weightInGodownUnit = UnitConversionHelper.ConvertWeight(item.AllocatedWeight, lot.UnitFactorKg, godown.CapacityFactorKg);

            // Validate capacity in each entity's own unit
            LotValidationRules.ValidateStackAndGodownCapacity(
                stack.StackCode, stack.IsActive, stack.StackStatus,
                stack.MaxBags, stack.CurrentBags, stack.MaxWeight, stack.CurrentWeight,
                godown.GodownCode, godown.IsActive, godown.TotalCapacity, godown.OccupiedCapacity,
                item.AllocatedBags, weightInStackUnit);

            if (godown.OccupiedCapacity + weightInGodownUnit > godown.TotalCapacity)
            {
                throw new AppException($"Godown '{godown.GodownCode}' capacity exceeded. Available: {godown.TotalCapacity - godown.OccupiedCapacity:0.000}.");
            }

            const string insertAllocSql = """
                INSERT INTO lot_allocation (
                    organization_id, lot_id, warehouse_id, godown_id, stack_id, allocation_seq, unit_id,
                    allocated_bags, allocated_weight, released_bags, released_weight,
                    available_bags, available_weight, allocation_date, allocation_status,
                    approval_status, approved_by, approved_on, created_by
                )
                VALUES (
                    @OrgId, @LotId, @WarehouseId, @GodownId, @StackId, @Seq, @UnitId,
                    @AllocatedBags, @AllocatedWeight, 0, 0.000,
                    @AllocatedBags, @AllocatedWeight, @AllocationDate, 'ACTIVE',
                    'APPROVED', @UserId, NOW(), @UserId
                )
                RETURNING allocation_id;
                """;

            var allocationId = await _dbHelper.ExecuteScalarAsync<long>(insertAllocSql, new
            {
                OrgId = orgId,
                LotId = lotId,
                lot.WarehouseId,
                item.GodownId,
                item.StackId,
                Seq = nextSeq++,
                lot.UnitId,
                item.AllocatedBags,
                item.AllocatedWeight,
                item.AllocationDate,
                UserId = userId
            }, tx, cancellationToken: ct);

            // Update stack & godown capacity using unit-normalized weights
            var newStackBags = stack.CurrentBags + item.AllocatedBags;
            var newStackWeight = Math.Round(stack.CurrentWeight + weightInStackUnit, 3);
            var newStackStatus = LotValidationRules.DetermineStackStatusAfterAllocation(
                stack.MaxBags, newStackBags, stack.MaxWeight, newStackWeight);

            await _dbHelper.ExecuteAsync("""
                UPDATE stack_master
                SET current_bags = @Bags, current_weight = @Weight, stack_status = @Status, modified_by = @UserId
                WHERE organization_id = @OrgId AND stack_id = @StackId;
                """,
                new { Bags = newStackBags, Weight = newStackWeight, Status = newStackStatus, UserId = userId, OrgId = orgId, item.StackId },
                tx, cancellationToken: ct);

            await _dbHelper.ExecuteAsync("""
                UPDATE godown_master
                SET occupied_capacity = occupied_capacity + @Weight, modified_by = @UserId
                WHERE organization_id = @OrgId AND godown_id = @GodownId;
                """,
                new { Weight = weightInGodownUnit, UserId = userId, OrgId = orgId, item.GodownId },
                tx, cancellationToken: ct);

            // Append immutable Stock_Ledger movement record (balance converted to lot unit if needed)
            var ledgerBalanceWeight = UnitConversionHelper.ConvertWeight(newStackWeight, stack.CapacityFactorKg, lot.UnitFactorKg);
            var ledgerEntryNo = await GenerateLedgerNoAsync(orgId, item.AllocationDate.Year, tx, ct);
            await _dbHelper.ExecuteAsync("""
                INSERT INTO stock_ledger (
                    organization_id, entry_no, movement_date,
                    warehouse_id, godown_id, stack_id, trader_id, grain_id, lot_id, unit_id,
                    source_type, source_id, source_detail_id, movement_type,
                    bags_in, bags_out, weight_in, weight_out, balance_bags, balance_weight, remarks, created_by
                )
                VALUES (
                    @OrgId, @EntryNo, NOW(),
                    @WarehouseId, @GodownId, @StackId, @TraderId, @GrainId, @LotId, @UnitId,
                    'INWARD', @InwardId, @AllocationId, 'IN',
                    @Bags, 0, @Weight, 0.000, @BalanceBags, @BalanceWeight, @Remarks, @UserId
                );
                """,
                new
                {
                    OrgId = orgId,
                    EntryNo = ledgerEntryNo,
                    lot.WarehouseId,
                    item.GodownId,
                    item.StackId,
                    lot.TraderId,
                    lot.GrainId,
                    LotId = lotId,
                    lot.UnitId,
                    lot.InwardId,
                    AllocationId = allocationId,
                    Bags = item.AllocatedBags,
                    Weight = item.AllocatedWeight,
                    BalanceBags = newStackBags,
                    BalanceWeight = ledgerBalanceWeight,
                    Remarks = $"Lot allocation to stack {stack.StackCode}",
                    UserId = userId
                }, tx, cancellationToken: ct);

            runningAllocatedBags += item.AllocatedBags;
            runningAllocatedWeight = Math.Round(runningAllocatedWeight + item.AllocatedWeight, 3);
        }

        // Update lot allocated totals & status
        var nextLotStatus = lot.ReleasedWeight > 0 ? "PARTIAL_RELEASE" : "ALLOCATED";
        await _dbHelper.ExecuteAsync("""
            UPDATE lot_master
            SET allocated_bags = @AllocatedBags,
                allocated_weight = @AllocatedWeight,
                lot_status = @LotStatus,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND lot_id = @LotId;
            """,
            new
            {
                AllocatedBags = runningAllocatedBags,
                AllocatedWeight = runningAllocatedWeight,
                LotStatus = nextLotStatus,
                UserId = userId,
                OrgId = orgId,
                LotId = lotId
            }, tx, cancellationToken: ct);
    }

    private async Task<string> GenerateLotNumberAsync(long orgId, int year, IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + 30000L + year }, tx, cancellationToken: ct);

        var prefix = $"GW-{year}-";
        var nextSeq = await _dbHelper.ExecuteScalarAsync<int>("""
            SELECT COALESCE(MAX(CAST(SPLIT_PART(lot_no, '-', 3) AS INT)), 0) + 1
            FROM lot_master
            WHERE organization_id = @OrgId
              AND lot_no LIKE @Prefix
              AND SPLIT_PART(lot_no, '-', 3) ~ '^[0-9]+$';
            """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);

        return LotValidationRules.FormatLotNumber(year, nextSeq);
    }

    private async Task<string> GenerateLedgerNoAsync(long orgId, int year, IDbTransaction tx, CancellationToken ct)
    {
        await _dbHelper.ExecuteAsync(
            "SELECT pg_advisory_xact_lock(@LockKey);",
            new { LockKey = (orgId * 100000L) + 40000L + year }, tx, cancellationToken: ct);

        var prefix = $"STL-{year}-";
        var nextSeq = await _dbHelper.ExecuteScalarAsync<int>("""
            SELECT COALESCE(MAX(CAST(SPLIT_PART(entry_no, '-', 3) AS INT)), 0) + 1
            FROM stock_ledger
            WHERE organization_id = @OrgId
              AND entry_no LIKE @Prefix
              AND SPLIT_PART(entry_no, '-', 3) ~ '^[0-9]+$';
            """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);

        return $"{prefix}{nextSeq:D6}";
    }

    private sealed class InwardLockRow
    {
        public long WarehouseId { get; init; }
        public long TraderId { get; init; }
        public long GrainId { get; init; }
        public long UnitId { get; init; }
        public int ActualBags { get; init; }
        public decimal ActualNetWeight { get; init; }
        public string InwardStatus { get; init; } = string.Empty;
        public bool IsCancelled { get; init; }
    }

    private sealed class LotLockRow
    {
        public long LotId { get; init; }
        public long InwardId { get; init; }
        public long WarehouseId { get; init; }
        public long TraderId { get; init; }
        public long GrainId { get; init; }
        public long UnitId { get; init; }
        public decimal UnitFactorKg { get; init; } = 100m;
        public int InitialBags { get; init; }
        public decimal InitialWeight { get; init; }
        public int AllocatedBags { get; init; }
        public decimal AllocatedWeight { get; init; }
        public decimal ReleasedWeight { get; init; }
        public string LotStatus { get; init; } = string.Empty;
        public bool IsCancelled { get; init; }
    }

    private sealed class GodownLockRow
    {
        public long GodownId { get; init; }
        public string GodownCode { get; init; } = string.Empty;
        public decimal TotalCapacity { get; init; }
        public decimal OccupiedCapacity { get; init; }
        public decimal CapacityFactorKg { get; init; } = 100m;
        public bool IsActive { get; init; }
    }

    private sealed class StackLockRow
    {
        public long StackId { get; init; }
        public string StackCode { get; init; } = string.Empty;
        public int MaxBags { get; init; }
        public int CurrentBags { get; init; }
        public decimal MaxWeight { get; init; }
        public decimal CurrentWeight { get; init; }
        public decimal CapacityFactorKg { get; init; } = 100m;
        public string StackStatus { get; init; } = string.Empty;
        public bool IsActive { get; init; }
    }
}
