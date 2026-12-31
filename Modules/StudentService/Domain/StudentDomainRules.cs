using System.Text;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.Modules.Students.Contracts;

namespace EduCare.Modules.Students.Domain;

/// <summary>
/// Pure domain rules for StudentService lifecycle transitions, phone normalization,
/// confidential note authorization, quota checks, and RFC-4180 CSV bulk import parsing.
/// </summary>
public static class StudentDomainRules
{
    public static readonly string[] ConfidentialNoteRoles =
    [
        RoleCodes.TenantOwner,
        RoleCodes.TenantAdmin,
        RoleCodes.Principal,
        RoleCodes.BranchManager
    ];

    public static bool IsValidLifecycleTransition(StudentStatus from, StudentStatus to)
    {
        if (from == to)
        {
            return true;
        }

        return (from, to) switch
        {
            (StudentStatus.Active, StudentStatus.Inactive) => true,
            (StudentStatus.Inactive, StudentStatus.Active) => true,
            (StudentStatus.Active, StudentStatus.Promoted) => true,
            (StudentStatus.Promoted, StudentStatus.Active) => true,
            (StudentStatus.Active, StudentStatus.Transferred) => true,
            (StudentStatus.Active, StudentStatus.Withdrawn) => true,
            (StudentStatus.Active, StudentStatus.Alumni) => true,
            (StudentStatus.Inactive, StudentStatus.Withdrawn) => true,
            (StudentStatus.Withdrawn, StudentStatus.Active) => true, // Authorized re-admission
            _ => false
        };
    }

    public static string NormalizePhone(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string trimmed = raw.Trim();
        var sb = new StringBuilder(trimmed.Length);
        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (char.IsAsciiDigit(c) || (c == '+' && sb.Length == 0))
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    public static bool CanAccessConfidentialNotes(IReadOnlyCollection<string> roles)
        => roles.Any(r => ConfidentialNoteRoles.Contains(r, StringComparer.OrdinalIgnoreCase));

    public static bool CanAddStudents(long currentCount, int delta, long? maxStudentsLimit)
        => !maxStudentsLimit.HasValue || maxStudentsLimit.Value <= 0 || currentCount + delta <= maxStudentsLimit.Value;

    public static string EscapeCsvCell(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        string safe = value;
        // Neutralize spreadsheet formula injection (=, +, -, @, tab, CR).
        if (safe[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            safe = "'" + safe;
        }

        if (safe.IndexOfAny([',', '"', '\n', '\r']) >= 0)
        {
            return $"\"{safe.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";
        }

        return safe;
    }

    public static List<List<string>> ParseCsv(string content)
    {
        var rows = new List<List<string>>();
        if (string.IsNullOrWhiteSpace(content))
        {
            return rows;
        }

        var row = new List<string>();
        var field = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < content.Length; i++)
        {
            char c = content[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < content.Length && content[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"')
            {
                inQuotes = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString().Trim());
                field.Clear();
            }
            else if (c == '\r')
            {
                continue;
            }
            else if (c == '\n')
            {
                row.Add(field.ToString().Trim());
                field.Clear();
                if (row.Any(cell => cell.Length > 0))
                {
                    rows.Add(row);
                }

                row = [];
            }
            else
            {
                field.Append(c);
            }
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString().Trim());
            if (row.Any(cell => cell.Length > 0))
            {
                rows.Add(row);
            }
        }

        return rows;
    }
}
