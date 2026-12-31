using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Attendance.Persistence;
using EduCare.Modules.Attendance.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Attendance;

public static class AttendanceModule
{
    public static IServiceCollection AddAttendanceModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<AttendanceDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_attendance"));

        services.AddScoped<AttendanceCacheHelper>();
        services.AddScoped<AttendanceAppService>();
        return services;
    }
}
