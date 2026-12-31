using EduCare.BuildingBlocks.Persistence.MultiTenancy;
using EduCare.Modules.Students.Contracts;
using EduCare.Modules.Students.Persistence;
using EduCare.Modules.Students.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.Modules.Students;

public static class StudentsModule
{
    public static IServiceCollection AddStudentsModule(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<StudentsDbContext>((sp, options) =>
            options.UseEduCareTenantDatabase(sp, "__ef_migrations_students"));

        services.AddScoped<StudentEnrollmentService>();
        services.AddScoped<IStudentEnrollmentService>(sp => sp.GetRequiredService<StudentEnrollmentService>());
        services.AddScoped<IGuardianAccessChecker>(sp => sp.GetRequiredService<StudentEnrollmentService>());
        services.AddScoped<StudentsAppService>();
        services.AddScoped<StudentBulkImportService>();

        return services;
    }
}
