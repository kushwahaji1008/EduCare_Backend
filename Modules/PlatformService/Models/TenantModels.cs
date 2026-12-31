using System.Text.Json;
using EduCare.BuildingBlocks.Application.Messaging;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Persistence;

namespace EduCare.Modules.Platform.Models;

public sealed record UpdateTenantSettingsRequest(
    string BrandingDisplayName,
    string DefaultTimezone,
    string DefaultCurrency,
    string? SupportEmail,
    string? SupportPhone,
    int WorkingDaysMask,
    int AcademicYearStartMonth,
    string DateFormat,
    string? GstNumber = null,
    string? PrimaryColorHex = null,
    int? AttendanceThresholdPercent = null,
    int? LateFeeGraceDays = null,
    string? LogoObjectKey = null);

public sealed record CreateBranchRequest(string Code, string Name, string? AddressLine, string? City, string? State, string TimezoneId);

public sealed record UpdateBranchRequest(string Name, string? AddressLine, string? City, string? State, string TimezoneId, bool IsActive);

public sealed record SetBranchStatusRequest(bool IsActive);

public sealed record CreateInvitationRequest(string Email, string RoleCode, Guid? BranchId);

public sealed record RequestOffboardingRequest(string Reason, string? ConfirmInstitutionName = null);
