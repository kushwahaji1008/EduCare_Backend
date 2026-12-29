using System.Text.Json;
using EduCore.BuildingBlocks.Application.Pagination;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.Modules.Platform.Contracts;
using EduCore.Modules.Platform.Persistence;
using EduCore.Modules.System.Persistence;

namespace EduCore.Modules.Platform.Models;

public sealed record UpdateTenantStatusRequest(TenantStatus Status, string Reason, int? GraceDays);
