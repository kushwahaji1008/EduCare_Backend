using EduCore.Api.Hubs;
using EduCore.BuildingBlocks.Abstractions.MultiTenancy;
using EduCore.BuildingBlocks.Abstractions.Ports;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Infrastructure.Time;
using EduCore.BuildingBlocks.Messaging;
using EduCore.BuildingBlocks.Persistence;
using EduCore.BuildingBlocks.Security;
using EduCore.HostComposition.Adapters;
using EduCore.HostComposition.Tenancy;
using EduCore.HostComposition.Workers;
using EduCore.Modules.Academics;
using EduCore.Modules.Academics.Persistence;
using EduCore.Modules.Analytics.Contracts;
using EduCore.Modules.Attendance;
using EduCore.Modules.Attendance.Persistence;
using EduCore.Modules.Automation;
using EduCore.Modules.Automation.Persistence;
using EduCore.Modules.Campus;
using EduCore.Modules.Campus.Persistence;
using EduCore.Modules.Communications;
using EduCore.Modules.Communications.Persistence;
using EduCore.Modules.Crm;
using EduCore.Modules.Crm.Persistence;
using EduCore.Modules.Exam;
using EduCore.Modules.Exam.Persistence;
using EduCore.Modules.Finance;
using EduCore.Modules.Finance.Persistence;
using EduCore.Modules.Hr;
using EduCore.Modules.Hr.Persistence;
using EduCore.Modules.Identity;
using EduCore.Modules.Identity.Persistence;
using EduCore.Modules.Learning;
using EduCore.Modules.Learning.Persistence;
using EduCore.Modules.Notification.Contracts;
using EduCore.Modules.Payroll;
using EduCore.Modules.Payroll.Persistence;
using EduCore.Modules.Platform;
using EduCore.Modules.Platform.Persistence;
using EduCore.Modules.Storage;
using EduCore.Modules.Students;
using EduCore.Modules.Students.Persistence;
using EduCore.Modules.System.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCore.HostComposition;

/// <summary>
/// Single Host Composition root registering all 15 isolated module services, their MVC
/// Controllers/V1 ApplicationParts, cross-module port adapters, SignalR hubs, workers,
/// and EF Core migrations. Contains zero endpoint definitions.
/// </summary>
public static class HostModuleRegistrationExtensions
{
    public static IServiceCollection AddEduCoreAllModules(
        this IServiceCollection services,
        IConfiguration configuration,
        bool includeWorkers = false,
        bool includeWebControllers = true)
    {
        services.AddEduCoreMessaging();
        services.AddEduCoreSecurity();
        services.AddEduCorePersistence(configuration);

        // Register all 15 isolated service modules
        services.AddPlatformModule(configuration);
        services.AddIdentityModule(configuration);
        services.AddCrmModule(configuration);
        services.AddStudentsModule(configuration);
        services.AddHrModule(configuration);
        services.AddAcademicsModule(configuration);
        services.AddAttendanceModule(configuration);
        services.AddExamService(configuration);
        services.AddLearningService(configuration);
        services.AddFinanceModule(configuration);
        services.AddPayrollService(configuration);
        services.AddCampusModule(configuration);
        services.AddCommunicationsModule(configuration);
        services.AddAutomationModule(configuration);
        services.AddStorageService(configuration);

        // Cross-module port adapters (zero module-to-module .csproj refs)
        services.AddScoped<ICurrentUser, CurrentUserFromSessionAdapter>();
        services.AddScoped<AuditEventRecorder>();
        services.AddScoped<IAuditEventRecorder>(sp => sp.GetRequiredService<AuditEventRecorder>());
        services.AddScoped<IPlatformTenantPort, PlatformTenantPortAdapter>();
        services.AddScoped<IEmployeeAvailabilityPort, EmployeeAvailabilityPortAdapter>();
        services.AddScoped<ITeacherAssignmentPort, TeacherAssignmentPortAdapter>();
        services.AddScoped<IStudentEnrollmentPort, StudentEnrollmentPortAdapter>();
        services.AddScoped<IAnalyticsSourcePort, AnalyticsSourcePortAdapter>();
        services.AddScoped<IPortalDataPort, PortalDataPortAdapter>();
        services.AddScoped<ITenantDatabaseProvisioner, TenantDatabaseProvisioner>();

        // Register ALL 15 modules' Controllers/V1 assemblies only for HTTP hosts (skipped by headless Worker)
        if (includeWebControllers)
        {
            var mvc = services.AddControllers(o => o.Filters.Add<EduCoreHttpResultFilter>());
            mvc.AddApplicationPart(typeof(PlatformModule).Assembly)
               .AddApplicationPart(typeof(IdentityModule).Assembly)
               .AddApplicationPart(typeof(CrmModule).Assembly)
               .AddApplicationPart(typeof(StudentsModule).Assembly)
               .AddApplicationPart(typeof(HrModule).Assembly)
               .AddApplicationPart(typeof(AcademicsModule).Assembly)
               .AddApplicationPart(typeof(AttendanceModule).Assembly)
               .AddApplicationPart(typeof(ExamServiceModule).Assembly)
               .AddApplicationPart(typeof(LearningServiceModule).Assembly)
               .AddApplicationPart(typeof(FinanceModule).Assembly)
               .AddApplicationPart(typeof(PayrollServiceModule).Assembly)
               .AddApplicationPart(typeof(CampusModule).Assembly)
               .AddApplicationPart(typeof(CommunicationsModule).Assembly)
               .AddApplicationPart(typeof(AutomationModule).Assembly)
               .AddApplicationPart(typeof(StorageServiceModule).Assembly);
        }

        services.AddSignalR();

        if (includeWorkers)
        {
            services.AddEduCoreBackgroundWorkers();
        }

        return services;
    }

    public static IEndpointRouteBuilder MapEduCoreEndpointsAndHubs(this IEndpointRouteBuilder app)
    {
        app.MapControllers();
        app.MapHub<NotificationHub>("/hubs/notifications");
        return app;
    }

    public static async Task RunEduCoreMigrationsAsync(IConfiguration configuration)
    {
        string? cs = configuration.GetConnectionString("Migrations")
            ?? configuration["EDUCORE_MIGRATIONS_CONNECTION"];
        if (string.IsNullOrWhiteSpace(cs))
        {
            throw new InvalidOperationException("Migration mode requires 'ConnectionStrings:Migrations' (educore_owner role).");
        }

        IClock clock = new SystemClock();
        ICurrentActor actor = new ScopedCurrentActor();

        await MigrateAsync<FoundationDbContext>(cs, "__ef_migrations_foundation", o => new FoundationDbContext(o, clock, actor));
        await MigrateAsync<PlatformDbContext>(cs, "__ef_migrations_platform", o => new PlatformDbContext(o, clock, actor), db => PlatformCatalogSeeder.SeedAsync(db));
        await MigrateAsync<IdentityDbContext>(cs, "__ef_migrations_identity", o => new IdentityDbContext(o, clock, actor), db => IdentityCatalogSeeder.SeedAsync(db));
        await MigrateAsync<CrmDbContext>(cs, "__ef_migrations_crm", o => new CrmDbContext(o, clock, actor));
        await MigrateAsync<StudentsDbContext>(cs, "__ef_migrations_students", o => new StudentsDbContext(o, clock, actor));
        await MigrateAsync<HrDbContext>(cs, "__ef_migrations_hr", o => new HrDbContext(o, clock, actor));
        await MigrateAsync<AcademicsDbContext>(cs, "__ef_migrations_academics", o => new AcademicsDbContext(o, clock, actor));
        await MigrateAsync<AttendanceDbContext>(cs, "__ef_migrations_attendance", o => new AttendanceDbContext(o, clock, actor));
        await MigrateAsync<ExamDbContext>(cs, "__ef_migrations_exam", o => new ExamDbContext(o, clock, actor));
        await MigrateAsync<LearningDbContext>(cs, "__ef_migrations_learning", o => new LearningDbContext(o, clock, actor));
        await MigrateAsync<FinanceDbContext>(cs, "__ef_migrations_finance", o => new FinanceDbContext(o, clock, actor));
        await MigrateAsync<PayrollDbContext>(cs, "__ef_migrations_payroll", o => new PayrollDbContext(o, clock, actor));
        await MigrateAsync<CampusDbContext>(cs, "__ef_migrations_campus", o => new CampusDbContext(o, clock, actor));
        await MigrateAsync<CommunicationsDbContext>(cs, "__ef_migrations_communications", o => new CommunicationsDbContext(o, clock, actor));
        await MigrateAsync<AutomationDbContext>(cs, "__ef_migrations_automation", o => new AutomationDbContext(o, clock, actor));
    }

    private static async Task MigrateAsync<TDb>(
        string cs,
        string historyTable,
        Func<DbContextOptions<TDb>, TDb> factory,
        Func<TDb, Task>? seeder = null) where TDb : DbContext
    {
        Console.WriteLine($"Applying {typeof(TDb).Name} migrations ({historyTable})...");
        var options = new DbContextOptionsBuilder<TDb>()
            .UseNpgsql(cs, n => n.MigrationsHistoryTable(historyTable, "public"))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var db = factory(options);
        await db.Database.MigrateAsync();
        if (seeder is not null)
        {
            await seeder(db);
        }
    }
}
