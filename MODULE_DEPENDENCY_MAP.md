# EduCare — Module Dependency Map

Strict **Modular Monolith with Host Composition** inside [`backend/`](backend/) where **every module is also a standalone runnable ASP.NET Core 10 service**.

## Dependency Rules (Enforced by `backend/Tests/ArchitectureTests`)
1. `BuildingBlocks.Abstractions` depends on **zero** projects or infrastructure packages.
2. `BuildingBlocks.Common` depends only on `Abstractions`.
3. `BuildingBlocks.Messaging`, `BuildingBlocks.Observability`, and `BuildingBlocks.Security` depend only on `Abstractions` + `Common`.
4. `BuildingBlocks.Persistence` depends only on `Abstractions` + `Common` + `Messaging`.
5. **All 15 Modules (`backend/Modules/*Service`)** depend **only** on `BuildingBlocks.*` (**zero** module-to-module `.csproj` references).
6. **`backend/Host/EduCare.HostComposition`** wires all 15 modules, cross-module `Adapters/`, `DomainIntegrationEventHandlers/`, `Workers/`, REST endpoints, and SignalR hubs.
7. **`backend/EduCare.Api`** (monolith HTTP host) and **`backend/Workers/EduCare.Worker`** (dedicated background worker) depend only on `HostComposition` + `Observability` + `Security`/`Persistence`.

## Standalone Runnable Module Ports (for future independent hosting)

| Service | Local Port | DbContext / History Table |
|---|---|---|
| `PlatformService` | `5101` | `PlatformDbContext` (`__ef_migrations_platform`) |
| `IdentityService` | `5102` | `IdentityDbContext` (`__ef_migrations_identity`) |
| `AdmissionsService` | `5103` | `CrmDbContext` (`__ef_migrations_crm`) |
| `StudentService` | `5104` | `StudentsDbContext` (`__ef_migrations_students`) |
| `HrService` | `5105` | `HrDbContext` (`__ef_migrations_hr`) |
| `AcademicService` | `5106` | `AcademicsDbContext` (`__ef_migrations_academics`) |
| `AttendanceService` | `5107` | `AttendanceDbContext` (`__ef_migrations_attendance`) |
| `ExamService` | `5108` | `ExamDbContext` (`__ef_migrations_exam`) |
| `LearningService` | `5109` | `LearningDbContext` (`__ef_migrations_learning`) |
| `FinanceService` | `5110` | `FinanceDbContext` (`__ef_migrations_finance`) |
| `PayrollService` | `5111` | `PayrollDbContext` (`__ef_migrations_payroll`) |
| `CampusService` | `5112` | `CampusDbContext` (`__ef_migrations_campus`) |
| `NotificationService` | `5113` | `CommunicationsDbContext` (`__ef_migrations_communications`) + SignalR `/hubs/notifications` |
| `AnalyticsService` | `5114` | `AutomationDbContext` (`__ef_migrations_automation`) |
| `StorageService` | `5115` | Stateless S3 + ClamAV + HMAC signed expiring tickets |
| *(Shared Foundation)* | — | `FoundationDbContext` (`__ef_migrations_foundation`): `audit_logs`, `outbox_messages`, `inbox_messages`, `dead_letter_messages` |

Run any single service independently:
```powershell
dotnet run --project backend/Modules/FinanceService/FinanceService.csproj
```

```mermaid
flowchart TB
  API["backend/EduCare.Api (Composed Host)"] --> HC["backend/Host/EduCare.HostComposition"]
  WRK["backend/Workers/EduCare.Worker"] --> HC
  HC --> M["15 Standalone Runnable Services (5101-5115, Zero cross-module refs)"]
  M --> BB["backend/BuildingBlocks (6 Core Projects)"]
```
