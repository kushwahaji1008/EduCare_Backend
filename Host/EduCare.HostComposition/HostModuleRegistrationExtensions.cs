using EduCare.Api.Hubs;
using EduCare.BuildingBlocks.Abstractions.MultiTenancy;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Infrastructure.Time;
using EduCare.BuildingBlocks.Messaging;
using EduCare.BuildingBlocks.Persistence;
using EduCare.BuildingBlocks.Security;
using EduCare.HostComposition.Adapters;
using EduCare.HostComposition.Tenancy;
using EduCare.HostComposition.Workers;
using EduCare.Modules.Academics;
using EduCare.Modules.Academics.Persistence;
using EduCare.Modules.Analytics.Contracts;
using EduCare.Modules.Attendance;
using EduCare.Modules.Attendance.Persistence;
using EduCare.Modules.Automation;
using EduCare.Modules.Automation.Persistence;
using EduCare.Modules.Campus;
using EduCare.Modules.Campus.Persistence;
using EduCare.Modules.Communications;
using EduCare.Modules.Communications.Persistence;
using EduCare.Modules.Crm;
using EduCare.Modules.Crm.Persistence;
using EduCare.Modules.Exam;
using EduCare.Modules.Exam.Persistence;
using EduCare.Modules.Finance;
using EduCare.Modules.Finance.Persistence;
using EduCare.Modules.Hr;
using EduCare.Modules.Hr.Persistence;
using EduCare.Modules.Identity;
using EduCare.Modules.Identity.Persistence;
using EduCare.Modules.Learning;
using EduCare.Modules.Learning.Persistence;
using EduCare.Modules.Notification.Contracts;
using EduCare.Modules.Payroll;
using EduCare.Modules.Payroll.Persistence;
using EduCare.Modules.Platform;
using EduCare.Modules.Platform.Persistence;
using EduCare.Modules.Storage;
using EduCare.Modules.Storage.Persistence;
using EduCare.Modules.Students;
using EduCare.Modules.Students.Persistence;
using EduCare.Modules.System.Persistence;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.HostComposition;

/// <summary>
/// Single Host Composition root registering all 15 isolated module services, their MVC
/// Controllers/V1 ApplicationParts, cross-module port adapters, SignalR hubs, workers,
/// and EF Core migrations. Contains zero endpoint definitions.
/// </summary>
public static class HostModuleRegistrationExtensions
{
    public static IServiceCollection AddEduCareAllModules(
        this IServiceCollection services,
        IConfiguration configuration,
        bool includeWorkers = false,
        bool includeWebControllers = true)
    {
        services.AddEduCareMessaging();
        services.AddEduCareSecurity();
        services.AddEduCarePersistence(configuration);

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
        services.AddScoped<IEmployeeDirectoryPort, EmployeeDirectoryPortAdapter>();
        services.AddScoped<IApprovedLeavePort, ApprovedLeavePortAdapter>();
        services.AddScoped<IEmployeeAttendanceSummaryPort, EmployeeAttendanceSummaryPortAdapter>();
        services.AddScoped<IEmployeeBankExportPort, EmployeeBankExportPortAdapter>();
        services.AddScoped<ITeacherAssignmentPort, TeacherAssignmentPortAdapter>();
        services.AddScoped<ITeacherAllocationPort, TeacherAllocationPortAdapter>();
        services.AddScoped<IAcademicStructurePort, AcademicStructurePortAdapter>();
        services.AddScoped<IStudentRosterPort, StudentRosterPortAdapter>();
        services.AddScoped<IStudentDirectoryPort, StudentDirectoryPortAdapter>();
        services.AddScoped<IRecipientDirectoryPort, RecipientDirectoryPortAdapter>();
        services.AddScoped<IFinanceStatusPort, FinanceStatusPortAdapter>();
        services.AddScoped<IStudentEnrollmentPort, StudentEnrollmentPortAdapter>();
        services.AddScoped<ICounsellorDirectoryPort, CounsellorDirectoryPortAdapter>();
        services.AddScoped<IAdmissionNotificationPort, AdmissionNotificationPortAdapter>();
        services.AddScoped<IAnalyticsSourcePort, AnalyticsSourcePortAdapter>();
        services.AddScoped<IAnalyticsReadPort, AnalyticsReadPortAdapter>();
        services.AddScoped<IPortalDataPort, PortalDataPortAdapter>();
        services.AddScoped<ITenantDatabaseProvisioner, TenantDatabaseProvisioner>();

        // Register ALL 15 modules' Controllers/V1 assemblies only for HTTP hosts (skipped by headless Worker)
        if (includeWebControllers)
        {
            var mvc = services.AddControllers(o => o.Filters.Add<EduCareHttpResultFilter>());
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
            services.AddEduCareBackgroundWorkers();
        }

        return services;
    }

    public static IEndpointRouteBuilder MapEduCareEndpointsAndHubs(this IEndpointRouteBuilder app)
    {
        app.MapControllers();
        app.MapHub<NotificationHub>("/hubs/notifications");
        return app;
    }

    public static async Task RunEduCareMigrationsAsync(IConfiguration configuration)
    {
        string? cs = configuration.GetConnectionString("Migrations")
            ?? configuration["EDUCARE_MIGRATIONS_CONNECTION"];
        if (string.IsNullOrWhiteSpace(cs))
        {
            throw new InvalidOperationException("Migration mode requires 'ConnectionStrings:Migrations' (educare_owner role).");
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
        await MigrateAsync<StorageDbContext>(cs, "__ef_migrations_storage", o => new StorageDbContext(o, clock, actor));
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
