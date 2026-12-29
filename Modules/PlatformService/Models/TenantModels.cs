using System.Text.Json;
using EduCore.BuildingBlocks.Application.Messaging;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Platform.Domain;
using EduCore.Modules.Platform.Persistence;

namespace EduCore.Modules.Platform.Models;

public sealed record UpdateTenantSettingsRequest(
    string BrandingDisplayName,
    string DefaultTimezone,
    string DefaultCurrency,
    string? SupportEmail,
    string? SupportPhone,
    int WorkingDaysMask,
    int AcademicYearStartMonth,
    string DateFormat);

public sealed record CreateBranchRequest(string Code, string Name, string? AddressLine, string? City, string? State, string TimezoneId);

public sealed record UpdateBranchRequest(string Name, string? AddressLine, string? City, string? State, string TimezoneId, bool IsActive);

public sealed record SetBranchStatusRequest(bool IsActive);

public sealed record CreateInvitationRequest(string Email, string RoleCode, Guid? BranchId);

public sealed record RequestOffboardingRequest(string Reason);
