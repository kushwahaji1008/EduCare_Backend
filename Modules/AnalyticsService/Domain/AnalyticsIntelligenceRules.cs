using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Common.Pdf;

namespace EduCare.Modules.Analytics.Domain;

public sealed record ReportDefinitionSpec(string ReportType, string Category, string RequiredPermission, IReadOnlyList<string> Columns);

public static partial class AnalyticsIntelligenceRules
{
    public const int DefaultMonthlyAiTokenQuota = 50_000;
    public const int MaxExportRows = 5_000;

    public static string BuildKpiCacheKey(Guid tenantId, Guid? branchId, string roleKey) =>
        $"analytics:kpi:{tenantId:D}:{(branchId.HasValue ? branchId.Value.ToString("D") : "all")}:{roleKey.Trim().ToLowerInvariant()}";

    public static string BuildAiTokensCacheKey(Guid tenantId) =>
        $"tenant:{tenantId:D}:ai_tokens_used";

    public static readonly IReadOnlyList<ReportDefinitionSpec> ReportCatalog =
    [
        new("Students", "Students", "students.read", ["admissionNumber", "fullName", "status", "className", "sectionName", "branchId"]),
        new("Admissions", "Admissions", "admissions.manage", ["applicationNumber", "applicantName", "status", "source", "createdAtUtc"]),
        new("Attendance", "Attendance", "attendance.approve", ["attendanceDate", "scopeType", "presentCount", "absentCount", "status"]),
        new("Academics", "Academics", "academics.read", ["name", "code", "capacity", "isActive"]),
        new("Examinations", "Examinations", "exams.read", ["code", "title", "status", "createdAtUtc"]),
        new("LMS", "LMS", "lms.manage", ["title", "dueAtUtc", "maxMarks", "status"]),
        new("FinanceInvoices", "Finance", "finance.read", ["invoiceNumber", "currency", "dueDate", "totalCharges", "balance"]),
        new("OverdueFees", "Finance", "finance.read", ["invoiceNumber", "dueDate", "daysOverdue", "balance"]),
        new("HR", "HR", "hr.read", ["employeeCode", "fullName", "status", "isTeacher"]),
        new("PayrollSummary", "Payroll", "hr.payroll.prepare", ["runCode", "year", "month", "status", "totalGross", "totalNetPay"]),
        new("Campus", "Campus", "campus.inventory.read", ["assetCode", "name", "category", "quantityOnHand", "reorderLevel"])
    ];

    public static readonly HashSet<string> AllowedAutomationTriggers = new(StringComparer.OrdinalIgnoreCase)
    {
        "StudentAbsentDetected",
        "FeeInvoiceGenerated",
        "finance.invoice.generated",
        "ExamResultsPublished",
        "AssignmentPublished",
        "EmployeeLeaveApproved",
        "AdmissionApplicationCreated",
        "Scheduled"
    };

    public static readonly HashSet<string> AllowedAutomationActions = new(StringComparer.OrdinalIgnoreCase)
    {
        "send_in_app",
        "send_email",
        "send_sms",
        "send_whatsapp",
        "create_task",
        "generate_report",
        "internal_workflow"
    };

    public static readonly HashSet<string> AllowedConditionOperators = new(StringComparer.OrdinalIgnoreCase)
    {
        "eq", "neq", "gt", "gte", "lt", "lte", "contains", "in"
    };

    public static ReportDefinitionSpec? FindReport(string reportType) =>
        ReportCatalog.FirstOrDefault(r => string.Equals(r.ReportType, reportType.Trim(), StringComparison.OrdinalIgnoreCase));

    public static (bool Valid, string? Error) ValidateAutomationDefinition(string triggerKey, string conditionsJson, string actionsJson)
    {
        if (!AllowedAutomationTriggers.Contains(triggerKey.Trim()))
        {
            return (false, $"Unsupported automation trigger '{triggerKey}'.");
        }

        try
        {
            using var condDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(conditionsJson) ? "{}" : conditionsJson);
            if (!ValidateConditionNode(condDoc.RootElement))
            {
                return (false, "Automation conditions must use allowlisted declarative fields/operators (eq, neq, gt, gte, lt, lte, contains, in) and logical and/or groups.");
            }
        }
        catch (JsonException)
        {
            return (false, "conditionsJson must be valid JSON.");
        }

        try
        {
            using var actDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(actionsJson) ? "[]" : actionsJson);
            if (actDoc.RootElement.ValueKind != JsonValueKind.Array || actDoc.RootElement.GetArrayLength() == 0)
            {
                return (false, "At least one allowlisted action is required.");
            }
            foreach (var elem in actDoc.RootElement.EnumerateArray())
            {
                string? actType = elem.ValueKind == JsonValueKind.String
                    ? elem.GetString()
                    : elem.TryGetProperty("type", out var t) ? t.GetString() : null;
                if (string.IsNullOrWhiteSpace(actType) || !AllowedAutomationActions.Contains(actType.Trim()))
                {
                    return (false, $"Action '{actType}' is not allowlisted.");
                }
            }
        }
        catch (JsonException)
        {
            return (false, "actionsJson must be valid JSON.");
        }

        return (true, null);
    }

    private static bool ValidateConditionNode(JsonElement node)
    {
        if (node.ValueKind != JsonValueKind.Object) { return false; }
        if (!node.EnumerateObject().Any()) { return true; }

        if (node.TryGetProperty("and", out var andArr) && andArr.ValueKind == JsonValueKind.Array)
        {
            return andArr.EnumerateArray().All(ValidateConditionNode);
        }
        if (node.TryGetProperty("or", out var orArr) && orArr.ValueKind == JsonValueKind.Array)
        {
            return orArr.EnumerateArray().All(ValidateConditionNode);
        }

        if (node.TryGetProperty("field", out var fieldProp) && node.TryGetProperty("op", out var opProp))
        {
            string? field = fieldProp.GetString();
            string? op = opProp.GetString();
            return !string.IsNullOrWhiteSpace(field) && !string.IsNullOrWhiteSpace(op) && AllowedConditionOperators.Contains(op.Trim());
        }

        // Legacy simple key/value threshold conditions allowed if flat primitives.
        return node.EnumerateObject().All(p => p.Value.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False);
    }

    public static bool EvaluateConditions(string conditionsJson, IReadOnlyDictionary<string, string> context)
    {
        using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(conditionsJson) ? "{}" : conditionsJson);
        return EvaluateNode(doc.RootElement, context);
    }

    private static bool EvaluateNode(JsonElement node, IReadOnlyDictionary<string, string> context)
    {
        if (node.ValueKind != JsonValueKind.Object || !node.EnumerateObject().Any()) { return true; }
        if (node.TryGetProperty("and", out var andArr) && andArr.ValueKind == JsonValueKind.Array)
        {
            return andArr.EnumerateArray().All(n => EvaluateNode(n, context));
        }
        if (node.TryGetProperty("or", out var orArr) && orArr.ValueKind == JsonValueKind.Array)
        {
            return orArr.EnumerateArray().Any(n => EvaluateNode(n, context));
        }

        if (node.TryGetProperty("field", out var fieldProp) && node.TryGetProperty("op", out var opProp))
        {
            string field = fieldProp.GetString() ?? "";
            string op = (opProp.GetString() ?? "eq").Trim().ToLowerInvariant();
            string expected = node.TryGetProperty("value", out var v) ? v.ToString() : "";
            if (!context.TryGetValue(field, out string? actual)) { return false; }

            if (decimal.TryParse(actual, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal aNum)
                && decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal eNum))
            {
                return op switch
                {
                    "eq" => aNum == eNum,
                    "neq" => aNum != eNum,
                    "gt" => aNum > eNum,
                    "gte" => aNum >= eNum,
                    "lt" => aNum < eNum,
                    "lte" => aNum <= eNum,
                    _ => false
                };
            }

            return op switch
            {
                "eq" => string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
                "neq" => !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase),
                "contains" => actual.Contains(expected, StringComparison.OrdinalIgnoreCase),
                "in" => expected.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Contains(actual, StringComparer.OrdinalIgnoreCase),
                _ => false
            };
        }

        return true;
    }

    public static bool IsValidCronExpression(string? cron)
    {
        if (string.IsNullOrWhiteSpace(cron)) { return true; }
        string[] parts = cron.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 5 && parts.All(p => CronFieldRegex().IsMatch(p));
    }

    [GeneratedRegex(@"^[\d\*\/,\-]+$", RegexOptions.Compiled)]
    private static partial Regex CronFieldRegex();

    [GeneratedRegex(@"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    [GeneratedRegex(@"\b\d{10,13}\b", RegexOptions.Compiled)]
    private static partial Regex PhoneRegex();

    public static string RedactPromptSummary(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) { return string.Empty; }
        string cleaned = EmailRegex().Replace(raw.Trim(), "[redacted-email]");
        cleaned = PhoneRegex().Replace(cleaned, "[redacted-phone]");
        return cleaned.Length > 240 ? cleaned[..240] : cleaned;
    }

    public static int EstimateTokens(string? text) =>
        string.IsNullOrWhiteSpace(text) ? 0 : Math.Max(1, (int)Math.Ceiling(text.Length / 4.0));

    public static string EscapeCsvCell(object? value)
    {
        string str = value switch
        {
            null => string.Empty,
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? string.Empty
        };
        if (str.Length > 0 && str[0] is '=' or '+' or '-' or '@')
        {
            str = "'" + str;
        }
        return $"\"{str.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
    }

    public static byte[] BuildCsvBytes(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, string watermark)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"# {watermark}");
        sb.AppendLine(string.Join(",", columns.Select(EscapeCsvCell)));
        foreach (var row in rows)
        {
            sb.AppendLine(string.Join(",", columns.Select(c => EscapeCsvCell(row.TryGetValue(c, out var v) ? v : null))));
        }
        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>Builds a minimal standards-compliant OpenXML .xlsx workbook with zero extra package dependencies.</summary>
    public static byte[] BuildXlsxBytes(IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, string sheetTitle)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, true))
        {
            WriteZipText(zip, "[Content_Types].xml",
                """<?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/></Types>""");
            WriteZipText(zip, "_rels/.rels",
                """<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>""");
            string safeName = SecurityElement.Escape(sheetTitle.Length > 28 ? sheetTitle[..28] : sheetTitle) ?? "Report";
            WriteZipText(zip, "xl/workbook.xml",
                $"""<?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="{safeName}" sheetId="1" r:id="rId1"/></sheets></workbook>""");
            WriteZipText(zip, "xl/_rels/workbook.xml.rels",
                """<?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/></Relationships>""");

            var sheet = new StringBuilder("""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>""");
            AppendXlsxRow(sheet, 1, columns.Select(c => (object?)c).ToList());
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                AppendXlsxRow(sheet, i + 2, columns.Select(c => r.TryGetValue(c, out var v) ? v : null).ToList());
            }
            sheet.Append("</sheetData></worksheet>");
            WriteZipText(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
        }
        return ms.ToArray();
    }

    private static void WriteZipText(ZipArchive zip, string path, string content)
    {
        var entry = zip.CreateEntry(path, CompressionLevel.Fastest);
        using var stream = entry.Open();
        byte[] bytes = Encoding.UTF8.GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }

    private static void AppendXlsxRow(StringBuilder sb, int rowIndex, List<object?> values)
    {
        sb.Append(CultureInfo.InvariantCulture, $"<row r=\"{rowIndex}\">");
        for (int c = 0; c < values.Count; c++)
        {
            string val = values[c] switch
            {
                null => string.Empty,
                IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
                _ => values[c]!.ToString() ?? string.Empty
            };
            string escaped = SecurityElement.Escape(val) ?? string.Empty;
            sb.Append(CultureInfo.InvariantCulture, $"<c t=\"inlineStr\"><is><t>{escaped}</t></is></c>");
        }
        sb.Append("</row>");
    }

    public static byte[] BuildPdfBytes(string title, IReadOnlyList<string> columns, IReadOnlyList<IReadOnlyDictionary<string, object?>> rows, string watermark)
    {
        var lines = new List<string>
        {
            watermark,
            $"Columns: {string.Join(" | ", columns)}",
            $"Row Count: {rows.Count}"
        };
        foreach (var row in rows.Take(44))
        {
            string line = string.Join(" | ", columns.Select(c => row.TryGetValue(c, out var v) ? v?.ToString() ?? "" : ""));
            lines.Add(line.Length > 100 ? line[..100] : line);
        }
        return SimplePdfBuilder.BuildSinglePageTextPdf(title, lines);
    }
}
