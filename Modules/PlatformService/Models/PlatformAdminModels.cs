using System.Text.Json;
using EduCare.BuildingBlocks.Application.Pagination;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.Modules.Platform.Contracts;
using EduCare.Modules.Platform.Persistence;
using EduCare.Modules.System.Persistence;

namespace EduCare.Modules.Platform.Models;

public sealed record UpdateTenantStatusRequest(TenantStatus Status, string Reason, int? GraceDays);
