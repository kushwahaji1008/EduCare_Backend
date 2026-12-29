# EduCore — Architecture Audit

**Architecture Pattern:** Strict **Modular Monolith with Host Composition** + **Standalone Runnable Modules**.
**Solution Location:** [`backend/EduCore.sln`](EduCore.sln) (.NET 10 LTS, EF Core 10, PostgreSQL 17, Redis 7, React 19 + TypeScript + Vite, ASP.NET Core 10 Blazor Server in `platform-admin/`).

## Key Findings & Controls
1. **Strict Module Isolation (15 Modules / 27 Solution Projects):**
   - `PlatformService`, `IdentityService`, `AdmissionsService`, `StudentService`, `HrService`, `AcademicService`, `AttendanceService`, `ExamService`, `LearningService`, `FinanceService`, `PayrollService`, `CampusService`, `NotificationService`, `AnalyticsService`, `StorageService`.
   - Zero module-to-module `.csproj` references; verified automatically by `backend/Tests/ArchitectureTests/ModularMonolithArchitectureTests.cs` (5/5 tests passing).
   - Runtime feature gating via `[RequireEntitlement("service.*")]` across all 15 modules (`BuildingBlocks/Security/RequireEntitlementAttribute.cs`), keeping modules free of hardcoded plan names.
2. **Independent Future Microservice Hosting:**
   - Every module uses `Microsoft.NET.Sdk.Web` with its own `Program.cs`, `Properties/launchSettings.json` (unique ports `5101`–`5115`), `<Name>Service.http`, `appsettings.json`, `/health/live`, `/health/ready`, and dedicated EF Core `DbContext` + migration history table.
   - Modules can run **embedded** inside `backend/EduCore.Api` via `backend/Host/EduCore.HostComposition` OR **standalone** via `dotnet run --project backend/Modules/<Name>Service/<Name>Service.csproj`.
3. **Host Composition & API Middleware:**
   - `HostModuleRegistrationExtensions.cs` is the single wiring point for DI, cross-module `Adapters/`, outbox integration handlers (`DomainIntegrationEventHandlers/`), background workers (`Workers/`), HTTP endpoints, and SignalR hubs.
   - `EduCore.Api/Middleware/IdempotencyMiddleware.cs` provides Redis-backed `X-Idempotency-Key` duplicate-submission protection without adding Redis dependencies to `BuildingBlocks.Security`.
4. **Separate SaaS Control Plane Portal:**
   - `platform-admin/EduCore.PlatformAdmin` (ASP.NET Core 10 Blazor Server, port `5200`, included in `backend/docker/docker-compose.yml`) communicates with `EduCore.Api` via circuit-isolated `HttpOnly` cookie jars.
4. **Dedicated Worker Host:**
   - `backend/Workers/EduCore.Worker` runs `OutboxProcessor<FoundationDbContext>` and `ScheduledJobsWorker` decoupled from HTTP request threads.
5. **Known Follow-Ups:**
   - `FR-IAM-007` (OIDC/SAML SSO) and `SEC-IAM-004` (native mobile PKCE) remain intentionally `PENDING` until identity provider / mobile tracks begin.
   - `OutboxProcessor` tenant-scoped dispatch under `educore_app` currently uses `app.platform_scope='true'` for global envelopes; add active-tenant iteration or `SECURITY DEFINER` claim function before multi-tenant async volume ramps.
