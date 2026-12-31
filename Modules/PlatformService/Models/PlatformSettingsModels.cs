using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Domain;
using EduCare.Modules.Platform.Persistence;

namespace EduCare.Modules.Platform.Models;

public sealed record AddDomainRequest(string Hostname);

public sealed record CreateHolidayRequest(string Name, DateOnly Date, Guid? BranchId, bool IsOptional, string? Description, string? Category = "Public");

public sealed record UpsertTemplateRequest(string TemplateKey, string Channel, string Locale, string Subject, string Body, bool IsActive);
