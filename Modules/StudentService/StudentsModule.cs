using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.BuildingBlocks.Persistence.MultiTenancy;
using EduCore.Modules.Students.Contracts;
using EduCore.Modules.Students.Persistence;
using EduCore.Modules.Students.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.Modules.Students;

public static class StudentsModule
{
    public static IServiceCollection AddStudentsModule(this IServiceCollection services, IConfiguration configuration)
    {
        string cs = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("Missing 'ConnectionStrings:Default'.");

        services.AddDbContext<StudentsDbContext>((sp, options) =>
            options.UseEduCoreTenantDatabase(sp, "__ef_migrations_students"));

        services.AddScoped<StudentEnrollmentService>();
        services.AddScoped<IStudentEnrollmentService>(sp => sp.GetRequiredService<StudentEnrollmentService>());
        services.AddScoped<IGuardianAccessChecker>(sp => sp.GetRequiredService<StudentEnrollmentService>());

        services.AddScoped<EduCore.Modules.Students.Services.StudentsAppService>();
        return services;
    }
}
