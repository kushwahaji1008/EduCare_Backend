namespace EduCare.Modules.Identity.Models;

public sealed record CreatePlatformStaffRequest(
    string FullName,
    string Email,
    string RoleCode,
    string? Phone = null);

public sealed record UpdatePlatformStaffRoleRequest(string RoleCode);

public sealed record UpdatePlatformStaffStatusRequest(bool IsActive);
