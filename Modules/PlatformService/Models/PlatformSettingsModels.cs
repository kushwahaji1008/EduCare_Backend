using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Platform.Domain;
using EduCore.Modules.Platform.Persistence;

namespace EduCore.Modules.Platform.Models;

public sealed record AddDomainRequest(string Hostname);

public sealed record CreateHolidayRequest(string Name, DateOnly Date, Guid? BranchId, bool IsOptional, string? Description);

public sealed record UpsertTemplateRequest(string TemplateKey, string Channel, string Locale, string Subject, string Body, bool IsActive);
