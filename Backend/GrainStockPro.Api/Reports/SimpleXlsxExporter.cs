using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using GrainStockPro.Api.DTOs;

namespace GrainStockPro.Api.Reports;

/// <summary>
/// Generates standards-compliant OpenXML (.xlsx) spreadsheets using only built-in
/// .NET ZIP/XML APIs (zero third-party licensing or dependency overhead).
/// </summary>
public static class SimpleXlsxExporter
{
    public static byte[] Export(ReportTableResultDto report)
    {
        using var memoryStream = new MemoryStream();
        using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", ContentTypesXml);
            WriteEntry(archive, "_rels/.rels", RootRelsXml);
            WriteEntry(archive, "xl/workbook.xml", WorkbookXml(SanitizeSheetName(report.Title)));
            WriteEntry(archive, "xl/_rels/workbook.xml.rels", WorkbookRelsXml);
            WriteEntry(archive, "xl/styles.xml", StylesXml);
            WriteEntry(archive, "xl/worksheets/sheet1.xml", BuildWorksheetXml(report));
        }
        return memoryStream.ToArray();
    }

    private static string BuildWorksheetXml(ReportTableResultDto report)
    {
        var sb = new StringBuilder();
        sb.Append("""<?xml version="1.0" encoding="UTF-8" standalone="yes"?>""");
        sb.Append("""<worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");

        // Row 1: Report Title
        sb.Append("""<row r="1">""");
        sb.Append($"""<c r="A1" t="inlineStr" s="1"><is><t>{Escape(report.Title)}</t></is></c>""");
        sb.Append("</row>");

        // Row 2: Filter / metadata
        sb.Append("""<row r="2">""");
        sb.Append($"""<c r="A2" t="inlineStr"><is><t>{Escape($"Generated: {report.GeneratedAtUtc:yyyy-MM-dd HH:mm} UTC | {report.FilterSummary}")}</t></is></c>""");
        sb.Append("</row>");

        // Row 4: Column headers
        sb.Append("""<row r="4">""");
        for (var c = 0; c < report.Columns.Count; c++)
        {
            var colRef = $"{ColumnLetter(c)}4";
            sb.Append($"""<c r="{colRef}" t="inlineStr" s="2"><is><t>{Escape(report.Columns[c])}</t></is></c>""");
        }
        sb.Append("</row>");

        // Data rows starting at row 5
        var rowNum = 5;
        foreach (var row in report.Rows)
        {
            sb.Append($"""<row r="{rowNum}">""");
            for (var c = 0; c < row.Count; c++)
            {
                var cellRef = $"{ColumnLetter(c)}{rowNum}";
                var val = row[c] ?? string.Empty;
                var stripped = val.StartsWith('-') ? val[1..] : val;
                var isPlainNumber = val.Length <= 16 && val.Length > 0 &&
                    !val.Contains('+') && !stripped.Contains('-') &&
                    (!stripped.StartsWith('0') || stripped == "0" || stripped.StartsWith("0."));
                if (isPlainNumber && decimal.TryParse(val, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var num))
                {
                    sb.Append($"""<c r="{cellRef}"><v>{num.ToString(CultureInfo.InvariantCulture)}</v></c>""");
                    continue;
                }
                // Defense-in-depth: neutralize potential formula injection if re-exported to CSV
                var safeVal = val.Length > 0 && (val[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
                    ? "'" + val
                    : val;
                sb.Append($"""<c r="{cellRef}" t="inlineStr"><is><t>{Escape(safeVal)}</t></is></c>""");
            }
            sb.Append("</row>");
            rowNum++;
        }

        sb.Append("</sheetData></worksheet>");
        return sb.ToString();
    }

    private static void WriteEntry(ZipArchive archive, string path, string content)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Fastest);
        using var stream = entry.Open();
        using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string ColumnLetter(int zeroBasedIndex)
    {
        var result = string.Empty;
        var index = zeroBasedIndex;
        while (index >= 0)
        {
            result = (char)('A' + (index % 26)) + result;
            index = (index / 26) - 1;
        }
        return result;
    }

    private static string SanitizeSheetName(string name)
    {
        var cleaned = new string(name.Where(ch => !"\\/?*[]:".Contains(ch)).ToArray()).Trim();
        return cleaned.Length > 31 ? cleaned[..31] : (string.IsNullOrEmpty(cleaned) ? "Report" : cleaned);
    }

    private static string Escape(string input) => SecurityElement.Escape(input) ?? string.Empty;

    private const string ContentTypesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
          <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
          <Default Extension="xml" ContentType="application/xml"/>
          <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
          <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
          <Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/>
        </Types>
        """;

    private const string RootRelsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
        </Relationships>
        """;

    private static string WorkbookXml(string sheetName) => $"""
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
          <sheets>
            <sheet name="{Escape(sheetName)}" sheetId="1" r:id="rId1"/>
          </sheets>
        </workbook>
        """;

    private const string WorkbookRelsXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
          <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
          <Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/>
        </Relationships>
        """;

    private const string StylesXml = """
        <?xml version="1.0" encoding="UTF-8" standalone="yes"?>
        <styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <fonts count="3">
            <font><sz val="10"/><name val="Calibri"/></font>
            <font><b/><sz val="14"/><color rgb="FF14532D"/><name val="Calibri"/></font>
            <font><b/><sz val="10"/><color rgb="FFFFFFFF"/><name val="Calibri"/></font>
          </fonts>
          <fills count="3">
            <fill><patternFill patternType="none"/></fill>
            <fill><patternFill patternType="gray125"/></fill>
            <fill><patternFill patternType="solid"><fgColor rgb="FF14532D"/></patternFill></fill>
          </fills>
          <borders count="1"><border/></borders>
          <cellStyleXfs count="1"><xf/></cellStyleXfs>
          <cellXfs count="3">
            <xf numFmtId="0" fontId="0" fillId="0" borderId="0"/>
            <xf numFmtId="0" fontId="1" fillId="0" borderId="0" applyFont="1"/>
            <xf numFmtId="0" fontId="2" fillId="2" borderId="0" applyFont="1" applyFill="1"/>
          </cellXfs>
        </styleSheet>
        """;
}
