using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Academics.Contracts;
using EduCore.Modules.Academics.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Academics;

public sealed class TeacherAssignmentChecker(AcademicsDbContext db, ScopedTenantContext tenantContext) : ITeacherAssignmentChecker
{
    public async Task<bool> IsTeacherAssignedToGroupAsync(
        Guid tenantId, Guid teacherEmployeeId, Guid? sectionId, Guid? batchId, Guid? subjectId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.TeacherAssignments.AsNoTracking().AnyAsync(ta =>
            ta.TenantId == tenantId
            && ta.TeacherEmployeeId == teacherEmployeeId
            && (sectionId == null || ta.SectionId == sectionId)
            && (batchId == null || ta.BatchId == batchId)
            && (subjectId == null || ta.SubjectId == subjectId), ct);
    }

    public async Task<bool> IsUserAssignedAsTeacherAsync(
        Guid tenantId, Guid userId, Guid? sectionId, Guid? batchId, CancellationToken ct = default)
    {
        tenantContext.SetVerifiedTenant(tenantId);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return await db.TeacherAssignments.AsNoTracking().AnyAsync(ta =>
            ta.TenantId == tenantId
            && ta.TeacherUserId == userId
            && (sectionId == null || ta.SectionId == sectionId)
            && (batchId == null || ta.BatchId == batchId), ct);
    }
}

public static class AcademicsModule
{
    public static IServiceCollection AddAcademicsModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<AcademicsDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_academics"));

        services.AddScoped<ITeacherAssignmentChecker, TeacherAssignmentChecker>();
        services.AddScoped<EduCore.Modules.Academics.Services.AcademicsAppService>();
        return services;
    }
}
