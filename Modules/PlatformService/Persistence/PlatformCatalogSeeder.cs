using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.Modules.Platform.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Platform.Persistence;

/// <summary>
/// Idempotently seeds the 18 canonical feature_catalog rows and baseline SaaS plans
/// mapped strictly by service.* entitlement keys (PRD §8.1 / FR-PLT-007).
/// </summary>
public static class PlatformCatalogSeeder
{
    public static async Task SeedAsync(PlatformDbContext db, CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // 1. Seed the 18 canonical feature_catalog rows
        var existingCatalog = await db.FeatureCatalog.ToDictionaryAsync(f => f.Key, StringComparer.Ordinal, cancellationToken);
        foreach (var spec in EntitlementKeys.Catalog)
        {
            if (!existingCatalog.TryGetValue(spec.Key, out var item))
            {
                item = new FeatureCatalogItem
                {
                    Key = spec.Key,
                    ModuleName = spec.ModuleName,
                    DisplayName = spec.DisplayName,
                    Category = spec.Category,
                    IsMetered = spec.IsMetered,
                    MeterUnit = spec.MeterUnit,
                    SortOrder = spec.SortOrder
                };
                db.FeatureCatalog.Add(item);
                existingCatalog[spec.Key] = item;
            }
            else
            {
                item.ModuleName = spec.ModuleName;
                item.DisplayName = spec.DisplayName;
                item.Category = spec.Category;
                item.IsMetered = spec.IsMetered;
                item.MeterUnit = spec.MeterUnit;
                item.SortOrder = spec.SortOrder;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        // 2. Seed baseline SaaS plans mapped strictly to the 18 service.* keys
        var planSpecs = new (string Code, string Name, string Description, decimal Monthly, decimal Annual, int TrialDays, int MaxBranches, int MaxStudents, int MaxEmployees, int MaxStorageMb, (string Key, long? Limit)[] Features)[]
        {
            ("STARTER", "Starter Coaching", "Core platform, attendance, basic fees, and communications for small centres.", 1499.00m, 14990.00m, 14, 1, 250, 15, 2048,
            [
                (EntitlementKeys.Core, 250),
                (EntitlementKeys.AttendanceCore, null),
                (EntitlementKeys.FinanceFees, null),
                (EntitlementKeys.CommsPortals, 1000)
            ]),
            ("PROFESSIONAL", "Professional Coaching", "CRM, coaching batches, timetable, exams, LMS, fees, and analytics for growing institutes.", 3999.00m, 39990.00m, 14, 3, 1500, 75, 10240,
            [
                (EntitlementKeys.Core, 1500),
                (EntitlementKeys.Admissions, null),
                (EntitlementKeys.AcademicCoaching, null),
                (EntitlementKeys.AcademicTimetable, null),
                (EntitlementKeys.AttendanceCore, null),
                (EntitlementKeys.ExamCore, null),
                (EntitlementKeys.ExamOmr, null),
                (EntitlementKeys.LearningLms, null),
                (EntitlementKeys.FinanceFees, null),
                (EntitlementKeys.FinanceOnlinePayments, null),
                (EntitlementKeys.CommsPortals, 10000),
                (EntitlementKeys.AnalyticsIntelligence, 50000)
            ]),
            ("SCHOOL", "School Campus", "Complete school & campus ERP including academics, HR/payroll, accounting, exams, portals, and campus operations.", 4999.00m, 49990.00m, 14, 2, 2000, 120, 20480,
            [
                (EntitlementKeys.Core, 2000),
                (EntitlementKeys.Admissions, null),
                (EntitlementKeys.AcademicSchool, null),
                (EntitlementKeys.AcademicCoaching, null),
                (EntitlementKeys.AcademicTimetable, null),
                (EntitlementKeys.AttendanceCore, null),
                (EntitlementKeys.AttendanceDevices, null),
                (EntitlementKeys.ExamCore, null),
                (EntitlementKeys.ExamOmr, null),
                (EntitlementKeys.LearningLms, null),
                (EntitlementKeys.FinanceFees, null),
                (EntitlementKeys.FinanceOnlinePayments, null),
                (EntitlementKeys.FinanceAccounting, null),
                (EntitlementKeys.HrPayroll, null),
                (EntitlementKeys.CampusLibrary, null),
                (EntitlementKeys.CampusOperations, null),
                (EntitlementKeys.CommsPortals, 25000),
                (EntitlementKeys.AnalyticsIntelligence, 100000)
            ]),
            ("ENTERPRISE", "Group / Enterprise", "Multi-campus groups with all 18 modules, high quotas, custom integrations, and priority SLAs.", 12999.00m, 129990.00m, 30, 50, 50000, 2000, 204800,
            [
                (EntitlementKeys.Core, 50000),
                (EntitlementKeys.Admissions, null),
                (EntitlementKeys.AcademicSchool, null),
                (EntitlementKeys.AcademicCoaching, null),
                (EntitlementKeys.AcademicTimetable, null),
                (EntitlementKeys.AttendanceCore, null),
                (EntitlementKeys.AttendanceDevices, null),
                (EntitlementKeys.ExamCore, null),
                (EntitlementKeys.ExamOmr, null),
                (EntitlementKeys.LearningLms, null),
                (EntitlementKeys.FinanceFees, null),
                (EntitlementKeys.FinanceOnlinePayments, null),
                (EntitlementKeys.FinanceAccounting, null),
                (EntitlementKeys.HrPayroll, null),
                (EntitlementKeys.CampusLibrary, null),
                (EntitlementKeys.CampusOperations, null),
                (EntitlementKeys.CommsPortals, 250000),
                (EntitlementKeys.AnalyticsIntelligence, 1000000)
            ])
        };

        foreach (var spec in planSpecs)
        {
            var plan = await db.SubscriptionPlans
                .Include(p => p.Features)
                .FirstOrDefaultAsync(p => p.Code == spec.Code, cancellationToken);

            if (plan is null)
            {
                plan = new SubscriptionPlan
                {
                    Code = spec.Code,
                    Name = spec.Name,
                    Description = spec.Description,
                    BillingInterval = "monthly",
                    PriceAmount = spec.Monthly,
                    MonthlyPrice = spec.Monthly,
                    AnnualPrice = spec.Annual,
                    Currency = "INR",
                    TrialDays = spec.TrialDays,
                    MaxBranches = spec.MaxBranches,
                    MaxStudents = spec.MaxStudents,
                    MaxEmployees = spec.MaxEmployees,
                    MaxStorageMb = spec.MaxStorageMb,
                    IsActive = true,
                    IsPublic = true,
                    CreatedAtUtc = now,
                    UpdatedAtUtc = now
                };
                db.SubscriptionPlans.Add(plan);
                await db.SaveChangesAsync(cancellationToken);
            }
            else if (plan.MonthlyPrice == 0m && plan.PriceAmount > 0m)
            {
                plan.MonthlyPrice = plan.PriceAmount;
                plan.AnnualPrice = plan.AnnualPrice == 0m ? plan.PriceAmount * 10m : plan.AnnualPrice;
            }

            var existingByKey = plan.Features.ToDictionary(f => f.FeatureKey, StringComparer.Ordinal);
            foreach (var (key, limit) in spec.Features)
            {
                if (!existingByKey.TryGetValue(key, out var pf))
                {
                    db.PlanFeatures.Add(new PlanFeature
                    {
                        PlanId = plan.Id,
                        FeatureKey = key,
                        IsEnabled = true,
                        LimitValue = limit
                    });
                }
                else
                {
                    pf.IsEnabled = true;
                    pf.LimitValue ??= limit;
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
