using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Hr.Contracts;
using EduCare.Modules.Hr.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Hr;

public sealed class EmployeeAvailabilityService(HrDbContext db, ScopedTenantContext tenantContext) : IEmployeeAvailabilityService
{
    public async Task<IReadOnlyList<TeacherDirectoryItem>> ListActiveTeachersAsync(Guid tenantId, Guid? branchId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId, branchId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.Employees.AsNoTracking()
            .Include(e => e.TeacherProfile)
            .Where(e => e.TenantId == tenantId && e.IsTeacher && e.Status == EmployeeStatus.Active);
        if (branchId.HasValue)
        {
            query = query.Where(e => e.BranchId == branchId.Value);
        }

        return await query.OrderBy(e => e.FullName)
            .Select(e => new TeacherDirectoryItem(
                e.Id, e.LinkedUserId, e.EmployeeCode, e.FullName,
                e.TeacherProfile != null ? e.TeacherProfile.SubjectSpecializations : null))
            .ToListAsync(ct);
    }

    public async Task<IReadOnlySet<Guid>> GetEmployeeIdsOnApprovedLeaveAsync(Guid tenantId, DateOnly date, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ids = await db.EmployeeLeaves.AsNoTracking()
            .Where(l => l.TenantId == tenantId
                && l.Status == LeaveStatus.Approved
                && l.StartDate <= date && l.EndDate >= date)
            .Select(l => l.EmployeeId)
            .Distinct()
            .ToListAsync(ct);
        return ids.ToHashSet();
    }

    public async Task<bool> EmployeeBelongsToTenantAsync(Guid tenantId, Guid employeeId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.Employees.AsNoTracking().AnyAsync(e => e.TenantId == tenantId && e.Id == employeeId, ct);
    }
}

public static class HrModule
{
    public static IServiceCollection AddHrModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<HrDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_hr"));

        services.AddScoped<IEmployeeAvailabilityService, EmployeeAvailabilityService>();
        services.AddScoped<Services.HrCacheHelper>();
        services.AddScoped<Services.HrAppService>();
        services.AddScoped<Services.HrWorkforceService>();
        return services;
    }
}
