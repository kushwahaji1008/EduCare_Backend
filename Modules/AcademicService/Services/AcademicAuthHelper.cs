using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.Modules.Academics.Domain;
using FluentValidation.Results;

namespace EduCare.Modules.Academics.Services;

internal static class AcademicAuthHelper
{
    public static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(
        IAuthorizationPolicyContext ctx,
        bool requireTenantScope = true)
    {
        var session = ctx.CurrentSession;
        if (session is null)
        {
            return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue."));
        }

        if (session.MfaSetupRequired)
        {
            return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource."));
        }

        if (requireTenantScope && !session.ActiveTenantId.HasValue)
        {
            return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action."));
        }

        return (session, null);
    }

    public static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(
        IAuthorizationPolicyContext ctx,
        string permissionCode,
        Guid? requiredBranchId = null)
    {
        var (session, err) = CheckAuthenticated(ctx, requireTenantScope: true);
        if (err is not null || session is null)
        {
            return (null, err);
        }

        if (!ctx.HasPermission(permissionCode))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'."));
        }

        if (requiredBranchId.HasValue && !ctx.HasBranchAccess(requiredBranchId.Value))
        {
            return (null, ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You are not authorized to access records for this branch."));
        }

        return (session, null);
    }

    public static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckReadAccess(
        IAuthorizationPolicyContext ctx,
        Guid? requiredBranchId = null)
    {
        var (session, err) = CheckAuthenticated(ctx, requireTenantScope: true);
        if (err is not null || session is null)
        {
            return (null, err);
        }

        if (!ctx.HasPermission(PermissionCodes.AcademicsRead) && !ctx.HasPermission(PermissionCodes.AcademicsManage))
        {
            return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing required permission 'academics.read'."));
        }

        if (requiredBranchId.HasValue && !ctx.HasBranchAccess(requiredBranchId.Value)
            && !session.Roles.Contains(RoleCodes.Student, StringComparer.OrdinalIgnoreCase)
            && !session.Roles.Contains(RoleCodes.Parent, StringComparer.OrdinalIgnoreCase))
        {
            return (null, ServiceOutcome.Fail(403, "BRANCH_ACCESS_DENIED", "Branch access denied", "You are not authorized to access records for this branch."));
        }

        return (session, null);
    }

    public static ServiceOutcome ValidationFailed(ValidationResult result) =>
        new(400, Body: new
        {
            status = 400,
            errorCode = "VALIDATION_FAILED",
            code = "VALIDATION_FAILED",
            title = "Validation failed",
            detail = string.Join(" ", result.Errors.Select(e => e.ErrorMessage).Distinct()),
            errors = result.Errors.Select(e => new { field = e.PropertyName, message = e.ErrorMessage }).ToArray()
        });

    public static ServiceOutcome ConflictProblem(IReadOnlyList<DetailedTimetableConflict> conflicts, string detail) =>
        new(409, Body: new
        {
            success = false,
            status = 409,
            code = conflicts[0].Code,
            errorCode = conflicts[0].Code,
            title = "Timetable conflict detected",
            detail,
            errors = conflicts.Select(c => new
            {
                code = c.Code,
                message = c.Message,
                entryId = c.EntryId,
                conflictingEntryId = c.ConflictingEntryId,
                teacherEmployeeId = c.TeacherEmployeeId,
                roomId = c.RoomId,
                sectionId = c.SectionId,
                batchId = c.BatchId,
                resolution = c.Resolution
            }).ToArray(),
            conflicts
        });

    public static bool IsManager(AuthenticatedSessionSnapshot session) =>
        session.Permissions.Contains(PermissionCodes.AcademicsManage, StringComparer.OrdinalIgnoreCase);

    public static bool IsStudentOnly(AuthenticatedSessionSnapshot session) =>
        !IsManager(session)
        && session.Roles.Contains(RoleCodes.Student, StringComparer.OrdinalIgnoreCase)
        && !session.Roles.Contains(RoleCodes.Teacher, StringComparer.OrdinalIgnoreCase)
        && !session.Roles.Contains(RoleCodes.Parent, StringComparer.OrdinalIgnoreCase);

    public static bool IsParentOnly(AuthenticatedSessionSnapshot session) =>
        !IsManager(session)
        && session.Roles.Contains(RoleCodes.Parent, StringComparer.OrdinalIgnoreCase)
        && !session.Roles.Contains(RoleCodes.Teacher, StringComparer.OrdinalIgnoreCase);

    public static bool IsTeacherOnly(AuthenticatedSessionSnapshot session) =>
        !IsManager(session)
        && session.Roles.Contains(RoleCodes.Teacher, StringComparer.OrdinalIgnoreCase);
}
