using GrainStockPro.Api.Common;
using GrainStockPro.Api.DBHelper;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Managers.Interfaces;

namespace GrainStockPro.Api.Managers;

public sealed class TraderManager : ITraderManager
{
    private readonly IDbHelper _dbHelper;
    private readonly ICurrentTenantService _tenant;

    public TraderManager(IDbHelper dbHelper, ICurrentTenantService tenant)
    {
        _dbHelper = dbHelper;
        _tenant = tenant;
    }

    public async Task<PagedResult<TraderDto>> GetPagedAsync(
        string? search, string? traderType, bool? isActive, int page, int pageSize, CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var offset = (page - 1) * pageSize;
        var pattern = string.IsNullOrWhiteSpace(search) ? null : $"%{search.Trim()}%";
        var typeFilter = string.IsNullOrWhiteSpace(traderType) ? null : traderType.Trim().ToUpperInvariant();
        var orgId = _tenant.OrganizationId;

        const string countSql = """
            SELECT COUNT(*)::INT
            FROM trader_master
            WHERE organization_id = @OrgId
              AND (@TraderType::TEXT IS NULL OR trader_type = @TraderType)
              AND (@IsActive::BOOLEAN IS NULL OR is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR
                   trader_code ILIKE @Pattern OR
                   business_name ILIKE @Pattern OR
                   contact_person ILIKE @Pattern OR
                   mobile_no ILIKE @Pattern OR
                   COALESCE(gstin, '') ILIKE @Pattern);
            """;

        const string listSql = """
            SELECT trader_id, organization_id, trader_code, trader_type, business_name,
                   contact_person, mobile_no, alternate_mobile, email, gstin, pan,
                   mandi_license_no, aadhaar_last4, address_line1, city, district, state, pincode,
                   bank_name, bank_account_no, bank_ifsc, credit_limit, opening_balance,
                   current_balance, kyc_status, approval_status, is_active, created_on, modified_on
            FROM trader_master
            WHERE organization_id = @OrgId
              AND (@TraderType::TEXT IS NULL OR trader_type = @TraderType)
              AND (@IsActive::BOOLEAN IS NULL OR is_active = @IsActive)
              AND (@Pattern::TEXT IS NULL OR
                   trader_code ILIKE @Pattern OR
                   business_name ILIKE @Pattern OR
                   contact_person ILIKE @Pattern OR
                   mobile_no ILIKE @Pattern OR
                   COALESCE(gstin, '') ILIKE @Pattern)
            ORDER BY business_name ASC
            LIMIT @PageSize OFFSET @Offset;
            """;

        var param = new { OrgId = orgId, TraderType = typeFilter, IsActive = isActive, Pattern = pattern, PageSize = pageSize, Offset = offset };
        var total = await _dbHelper.ExecuteScalarAsync<int>(countSql, param, cancellationToken: ct);
        var items = await _dbHelper.QueryAsync<TraderDto>(listSql, param, cancellationToken: ct);
        return PagedResult<TraderDto>.Create(items, total, page, pageSize);
    }

    public Task<IReadOnlyList<LookupItemDto>> GetLookupAsync(CancellationToken ct = default)
    {
        const string sql = """
            SELECT trader_id AS id, trader_code AS code, business_name AS name
            FROM trader_master
            WHERE organization_id = @OrgId AND is_active = TRUE
            ORDER BY business_name;
            """;
        return _dbHelper.QueryAsync<LookupItemDto>(sql, new { OrgId = _tenant.OrganizationId }, cancellationToken: ct);
    }

    public async Task<TraderDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        const string sql = """
            SELECT trader_id, organization_id, trader_code, trader_type, business_name,
                   contact_person, mobile_no, alternate_mobile, email, gstin, pan,
                   mandi_license_no, aadhaar_last4, address_line1, city, district, state, pincode,
                   bank_name, bank_account_no, bank_ifsc, credit_limit, opening_balance,
                   current_balance, kyc_status, approval_status, is_active, created_on, modified_on
            FROM trader_master
            WHERE organization_id = @OrgId AND trader_id = @Id;
            """;
        return await _dbHelper.QueryFirstOrDefaultAsync<TraderDto>(
            sql, new { OrgId = _tenant.OrganizationId, Id = id }, cancellationToken: ct)
            ?? throw new NotFoundException("Trader not found in your organization.");
    }

    public async Task<TraderDto> CreateAsync(SaveTraderRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var code = request.TraderCode.Trim().ToUpperInvariant();
        var gstin = string.IsNullOrWhiteSpace(request.Gstin) ? null : request.Gstin.Trim().ToUpperInvariant();
        await EnsureNoDuplicatesAsync(orgId, code, gstin, null, ct);

        var newId = await _dbHelper.ExecuteInTransactionAsync(async (_, tx) =>
        {
            const string sql = """
                INSERT INTO trader_master (
                    organization_id, trader_code, trader_type, business_name, contact_person,
                    mobile_no, alternate_mobile, email, gstin, pan, mandi_license_no, aadhaar_last4,
                    address_line1, city, district, state, pincode,
                    bank_name, bank_account_no, bank_ifsc, credit_limit, opening_balance,
                    current_balance, kyc_status, approval_status, approved_by, approved_on, is_active, created_by
                )
                VALUES (
                    @OrgId, @TraderCode, @TraderType, @BusinessName, @ContactPerson,
                    @MobileNo, @AlternateMobile, @Email, @Gstin, @Pan, @MandiLicenseNo, @AadhaarLast4,
                    @AddressLine1, @City, @District, @State, @Pincode,
                    @BankName, @BankAccountNo, @BankIfsc, @CreditLimit, @OpeningBalance,
                    @OpeningBalance, @KycStatus, 'APPROVED', @UserId, NOW(), TRUE, @UserId
                )
                RETURNING trader_id;
                """;

            var id = await _dbHelper.ExecuteScalarAsync<long>(sql, new
            {
                OrgId = orgId,
                TraderCode = code,
                request.TraderType,
                BusinessName = request.BusinessName.Trim(),
                ContactPerson = request.ContactPerson.Trim(),
                MobileNo = request.MobileNo.Trim(),
                AlternateMobile = request.AlternateMobile?.Trim(),
                Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(),
                Gstin = gstin,
                Pan = string.IsNullOrWhiteSpace(request.Pan) ? null : request.Pan.Trim().ToUpperInvariant(),
                MandiLicenseNo = request.MandiLicenseNo?.Trim(),
                AadhaarLast4 = request.AadhaarLast4?.Trim(),
                AddressLine1 = request.AddressLine1.Trim(),
                City = request.City.Trim(),
                District = request.District?.Trim(),
                State = request.State.Trim(),
                Pincode = request.Pincode.Trim(),
                BankName = request.BankName?.Trim(),
                BankAccountNo = request.BankAccountNo?.Trim(),
                BankIfsc = string.IsNullOrWhiteSpace(request.BankIfsc) ? null : request.BankIfsc.Trim().ToUpperInvariant(),
                request.CreditLimit,
                request.OpeningBalance,
                request.KycStatus,
                UserId = _tenant.UserId
            }, tx, cancellationToken: ct);

            // Post opening balance to Trader_Ledger so ledger stays reconciled with Trader_Master.Current_Balance
            if (request.OpeningBalance != 0)
            {
                var whId = await _dbHelper.ExecuteScalarAsync<long?>(
                    "SELECT warehouse_id FROM warehouse_master WHERE organization_id = @OrgId AND is_active = TRUE ORDER BY warehouse_id ASC LIMIT 1;",
                    new { OrgId = orgId }, tx, cancellationToken: ct)
                    ?? throw new AppException("Create at least one active warehouse before setting a non-zero opening balance.");

                var year = DateTime.UtcNow.Year;
                await _dbHelper.ExecuteAsync(
                    "SELECT pg_advisory_xact_lock(@LockKey);",
                    new { LockKey = (orgId * 100000L) + 80000L + year }, tx, cancellationToken: ct);
                var prefix = $"TRL-{year}-";
                var seq = await _dbHelper.ExecuteScalarAsync<int>("""
                    SELECT COALESCE(MAX(CAST(SPLIT_PART(entry_no, '-', 3) AS INT)), 0) + 1
                    FROM trader_ledger
                    WHERE organization_id = @OrgId AND entry_no LIKE @Prefix AND SPLIT_PART(entry_no, '-', 3) ~ '^[0-9]+$';
                    """, new { OrgId = orgId, Prefix = $"{prefix}%" }, tx, cancellationToken: ct);

                var entryType = request.OpeningBalance > 0 ? "DEBIT" : "CREDIT";
                var amt = Math.Abs(request.OpeningBalance);
                await _dbHelper.ExecuteAsync("""
                    INSERT INTO trader_ledger (
                        organization_id, entry_no, entry_date, warehouse_id, trader_id,
                        source_type, source_id, entry_type, debit_amount, credit_amount,
                        running_balance, narration, created_by
                    )
                    VALUES (
                        @OrgId, @EntryNo, NOW(), @WarehouseId, @TraderId,
                        'OPENING', @TraderId, @EntryType, @Debit, @Credit,
                        @RunningBalance, 'Opening balance on trader creation', @UserId
                    );
                    """, new
                {
                    OrgId = orgId,
                    EntryNo = $"{prefix}{seq:D6}",
                    WarehouseId = whId,
                    TraderId = id,
                    EntryType = entryType,
                    Debit = entryType == "DEBIT" ? amt : 0m,
                    Credit = entryType == "CREDIT" ? amt : 0m,
                    RunningBalance = request.OpeningBalance,
                    UserId = _tenant.UserId
                }, tx, cancellationToken: ct);
            }

            return id;
        }, cancellationToken: ct);

        return await GetByIdAsync(newId, ct);
    }

    public async Task<TraderDto> UpdateAsync(long id, SaveTraderRequestDto request, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        var code = request.TraderCode.Trim().ToUpperInvariant();
        var gstin = string.IsNullOrWhiteSpace(request.Gstin) ? null : request.Gstin.Trim().ToUpperInvariant();

        await GetByIdAsync(id, ct);
        await EnsureNoDuplicatesAsync(orgId, code, gstin, id, ct);

        const string sql = """
            UPDATE trader_master
            SET trader_code = @TraderCode,
                trader_type = @TraderType,
                business_name = @BusinessName,
                contact_person = @ContactPerson,
                mobile_no = @MobileNo,
                alternate_mobile = @AlternateMobile,
                email = @Email,
                gstin = @Gstin,
                pan = @Pan,
                mandi_license_no = @MandiLicenseNo,
                aadhaar_last4 = @AadhaarLast4,
                address_line1 = @AddressLine1,
                city = @City,
                district = @District,
                state = @State,
                pincode = @Pincode,
                bank_name = @BankName,
                bank_account_no = @BankAccountNo,
                bank_ifsc = @BankIfsc,
                credit_limit = @CreditLimit,
                kyc_status = @KycStatus,
                modified_by = @UserId
            WHERE organization_id = @OrgId AND trader_id = @Id;
            """;

        await _dbHelper.ExecuteAsync(sql, new
        {
            TraderCode = code,
            request.TraderType,
            BusinessName = request.BusinessName.Trim(),
            ContactPerson = request.ContactPerson.Trim(),
            MobileNo = request.MobileNo.Trim(),
            AlternateMobile = request.AlternateMobile?.Trim(),
            Email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim().ToLowerInvariant(),
            Gstin = gstin,
            Pan = string.IsNullOrWhiteSpace(request.Pan) ? null : request.Pan.Trim().ToUpperInvariant(),
            MandiLicenseNo = request.MandiLicenseNo?.Trim(),
            AadhaarLast4 = request.AadhaarLast4?.Trim(),
            AddressLine1 = request.AddressLine1.Trim(),
            City = request.City.Trim(),
            District = request.District?.Trim(),
            State = request.State.Trim(),
            Pincode = request.Pincode.Trim(),
            BankName = request.BankName?.Trim(),
            BankAccountNo = request.BankAccountNo?.Trim(),
            BankIfsc = string.IsNullOrWhiteSpace(request.BankIfsc) ? null : request.BankIfsc.Trim().ToUpperInvariant(),
            request.CreditLimit,
            request.KycStatus,
            UserId = _tenant.UserId,
            OrgId = orgId,
            Id = id
        }, cancellationToken: ct);

        return await GetByIdAsync(id, ct);
    }

    public async Task<TraderDto> UpdateStatusAsync(long id, bool isActive, CancellationToken ct = default)
    {
        var orgId = _tenant.OrganizationId;
        if (!isActive)
        {
            var existing = await GetByIdAsync(id, ct);
            if (existing.CurrentBalance != 0)
            {
                throw new AppException($"Cannot deactivate trader '{existing.BusinessName}' with non-zero balance (₹{existing.CurrentBalance:0.00}).");
            }
            var hasActiveStock = await _dbHelper.ExecuteScalarAsync<bool>(
                "SELECT EXISTS (SELECT 1 FROM lot_master WHERE organization_id = @OrgId AND trader_id = @Id AND is_cancelled = FALSE AND available_weight > 0);",
                new { OrgId = orgId, Id = id }, cancellationToken: ct);
            if (hasActiveStock)
            {
                throw new AppException($"Cannot deactivate trader '{existing.BusinessName}' while they have active grain stock.");
            }
        }

        const string sql = """
            UPDATE trader_master SET is_active = @IsActive, modified_by = @UserId
            WHERE organization_id = @OrgId AND trader_id = @Id;
            """;
        var affected = await _dbHelper.ExecuteAsync(
            sql, new { IsActive = isActive, UserId = _tenant.UserId, OrgId = orgId, Id = id }, cancellationToken: ct);
        if (affected == 0) throw new NotFoundException("Trader not found in your organization.");
        return await GetByIdAsync(id, ct);
    }

    private async Task EnsureNoDuplicatesAsync(long orgId, string code, string? gstin, long? excludeId, CancellationToken ct)
    {
        const string codeSql = """
            SELECT EXISTS (
                SELECT 1 FROM trader_master
                WHERE organization_id = @OrgId
                  AND UPPER(trader_code) = @Code
                  AND (@ExcludeId::BIGINT IS NULL OR trader_id <> @ExcludeId)
            );
            """;
        if (await _dbHelper.ExecuteScalarAsync<bool>(codeSql, new { OrgId = orgId, Code = code, ExcludeId = excludeId }, cancellationToken: ct))
        {
            throw new ConflictException($"Trader code '{code}' already exists in your organization.");
        }

        if (!string.IsNullOrWhiteSpace(gstin))
        {
            const string gstSql = """
                SELECT EXISTS (
                    SELECT 1 FROM trader_master
                    WHERE organization_id = @OrgId
                      AND UPPER(gstin) = @Gstin
                      AND (@ExcludeId::BIGINT IS NULL OR trader_id <> @ExcludeId)
                );
                """;
            if (await _dbHelper.ExecuteScalarAsync<bool>(gstSql, new { OrgId = orgId, Gstin = gstin, ExcludeId = excludeId }, cancellationToken: ct))
            {
                throw new ConflictException($"A trader with GSTIN '{gstin}' already exists in your organization.");
            }
        }
    }
}
