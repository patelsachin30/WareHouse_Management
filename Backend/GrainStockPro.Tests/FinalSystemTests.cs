using System.IdentityModel.Tokens.Jwt;
using System.IO.Compression;
using System.Net;
using System.Text;
using GrainStockPro.Api.Common;
using GrainStockPro.Api.DTOs;
using GrainStockPro.Api.Reports;
using Microsoft.Extensions.Options;
using QuestPDF.Infrastructure;

namespace GrainStockPro.Tests;

public sealed class FinalSystemTests
{
    static FinalSystemTests()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    [Fact]
    public void PasswordHasher_HashesAndVerifiesCorrectly_RejectsWrongOrInvalidHash()
    {
        var hasher = new BcryptPasswordHasher();
        var hash = hasher.HashPassword("StrongPass@2026");

        Assert.NotEqual("StrongPass@2026", hash);
        Assert.StartsWith("$2", hash);
        Assert.True(hasher.VerifyPassword("StrongPass@2026", hash));
        Assert.False(hasher.VerifyPassword("WrongPass", hash));
        Assert.False(hasher.VerifyPassword("StrongPass@2026", "not-a-bcrypt-hash"));
    }

    [Fact]
    public void JwtTokenGenerator_EmbedsOrganizationIsolationClaims()
    {
        var settings = Options.Create(new JwtSettings
        {
            Issuer = "GrainStockPro.Api",
            Audience = "GrainStockPro.Web",
            SigningKey = "SUPER_SECRET_TEST_KEY_MINIMUM_32_CHARS_LONG!",
            AccessTokenExpirationMinutes = 60
        });

        var generator = new JwtTokenGenerator(settings);
        var org1User = new AuthenticatedUserDto
        {
            UserId = 10, OrganizationId = 1, OrganizationCode = "MALWA-AGRO", OrganizationName = "Malwa Agro",
            RoleId = 1, RoleCode = "SUPER_ADMIN", Username = "admin1", Email = "a@malwa.dev", FullName = "Admin 1"
        };
        var org2User = new AuthenticatedUserDto
        {
            UserId = 20, OrganizationId = 2, OrganizationCode = "DECCAN-GRAIN", OrganizationName = "Deccan Grain",
            RoleId = 6, RoleCode = "SUPER_ADMIN", Username = "admin2", Email = "a@deccan.dev", FullName = "Admin 2"
        };

        var handler = new JwtSecurityTokenHandler();
        var jwt1 = handler.ReadJwtToken(generator.GenerateToken(org1User).Token);
        var jwt2 = handler.ReadJwtToken(generator.GenerateToken(org2User).Token);

        Assert.Equal("1", jwt1.Claims.First(c => c.Type == ClaimTypesConstants.OrganizationId).Value);
        Assert.Equal("2", jwt2.Claims.First(c => c.Type == ClaimTypesConstants.OrganizationId).Value);
        Assert.NotEqual(
            jwt1.Claims.First(c => c.Type == ClaimTypesConstants.OrganizationId).Value,
            jwt2.Claims.First(c => c.Type == ClaimTypesConstants.OrganizationId).Value);
    }

    [Fact]
    public void DomainExceptions_MapToExpectedHttpStatusCodes()
    {
        Assert.Equal(HttpStatusCode.BadRequest, new AppException("bad").StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, new UnauthorizedException().StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, new ForbiddenException().StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, new NotFoundException().StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, new ConflictException().StatusCode);
    }

    [Fact]
    public void ReportExporters_GenerateValidXlsxAndLandscapePdf()
    {
        var report = new ReportTableResultDto
        {
            ReportKey = "grain-stock",
            Title = "Grain-wise Stock",
            FilterSummary = "WarehouseId: 1",
            Columns = ["Grain Code", "Grain Name", "Lots", "Total Bags", "Stock (Qtl)"],
            Rows =
            [
                ["WHT", "Wheat", "2", "900", "450.000"],
                ["CHN", "Chana", "1", "200", "100.000"]
            ],
            TotalCount = 2,
            Page = 1,
            PageSize = 20
        };

        var xlsxBytes = SimpleXlsxExporter.Export(report);
        Assert.True(xlsxBytes.Length > 1000);
        using (var ms = new MemoryStream(xlsxBytes))
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Read))
        {
            Assert.NotNull(zip.GetEntry("xl/workbook.xml"));
            Assert.NotNull(zip.GetEntry("xl/worksheets/sheet1.xml"));
            using var reader = new StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
            var sheetXml = reader.ReadToEnd();
            Assert.Contains("Wheat", sheetXml);
            Assert.Contains("450.000", sheetXml);
        }

        var pdfBytes = TabularReportPdfGenerator.Generate(report, "Malwa Agro Warehousing");
        Assert.True(pdfBytes.Length > 4000);
        Assert.StartsWith("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
    }
}
