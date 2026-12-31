using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Ports;
using EduCare.BuildingBlocks.Abstractions.Security;
using EduCare.BuildingBlocks.Application.Results;
using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Domain.Exceptions;
using EduCare.BuildingBlocks.Infrastructure.Context;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Campus.Contracts;
using EduCare.Modules.Campus.Domain;
using EduCare.Modules.Campus.Models;
using EduCare.Modules.Campus.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Campus.Services;

public sealed class CampusOperationsService(
    IAuthorizationPolicyContext authz,
    CampusDbContext db,
    IClock clock,
    IGpsTelemetryProvider gpsProvider,
    CampusGpsCacheService gpsCache,
    IAuditEventRecorder audit,
    IStudentDirectoryPort studentPort,
    IStudentEnrollmentPort enrollmentPort,
    IEmployeeDirectoryPort employeePort,
    IPlatformTenantPort platformPort,
    IEntitlementResolver entitlements,
    ScopedTenantContext tenantContext)
{
    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException?.GetType().GetProperty("SqlState")?.GetValue(ex.InnerException) as string == "23505";

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        if (!session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }

    private async Task<bool> CanUserTrackVehicleAsync(Guid tenantId, Guid userId, Guid vehicleId, CancellationToken ct)
    {
        if (authz.HasPermission(PermissionCodes.CampusTransportManage) || authz.HasPermission(PermissionCodes.StudentsRead))
        {
            return true;
        }

        var allowedStudentIds = new List<Guid>();
        if (authz.HasPermission(PermissionCodes.PortalChildRead))
        {
            allowedStudentIds.AddRange(await enrollmentPort.ListLinkedChildIdsAsync(tenantId, userId, ct));
        }
        if (authz.HasPermission(PermissionCodes.PortalSelfRead))
        {
            Guid? selfId = await enrollmentPort.FindLinkedStudentIdAsync(tenantId, userId, ct);
            if (selfId.HasValue) { allowedStudentIds.Add(selfId.Value); }
        }
        if (allowedStudentIds.Count == 0) { return false; }

        var routeIds = await db.TransportRoutes.AsNoTracking()
            .Where(r => r.VehicleId == vehicleId && r.IsActive)
            .Select(r => r.Id)
            .ToListAsync(ct);
        if (routeIds.Count == 0) { return false; }

        return await db.TransportAssignments.AsNoTracking()
            .AnyAsync(a => a.Status == "Active" && allowedStudentIds.Contains(a.StudentId) && routeIds.Contains(a.TransportRouteId), ct);
    }

    // ─── TRANSPORT & LIVE GPS ───────────────────────────────────────────────

    public async Task<ServiceOutcome> ListVehiclesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var vehicles = await db.TransportVehicles.AsNoTracking().OrderBy(v => v.RegistrationNumber).ToListAsync(ct);
        var routes = await db.TransportRoutes.AsNoTracking().Where(r => r.VehicleId != null).ToListAsync(ct);
        var routeIds = routes.Select(r => r.Id).ToList();
        var counts = await db.TransportAssignments.AsNoTracking()
            .Where(a => a.Status == "Active" && routeIds.Contains(a.TransportRouteId))
            .GroupBy(a => a.TransportRouteId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return ServiceOutcome.Ok(vehicles.Select(v =>
        {
            int assigned = routes.Where(r => r.VehicleId == v.Id).Sum(r => counts.GetValueOrDefault(r.Id));
            return new
            {
                v.Id, v.BranchId, v.RegistrationNumber, v.VehicleType, v.Capacity,
                assignedStudents = assigned,
                v.DriverEmployeeId, v.DriverName, v.DriverPhone, v.GpsDeviceId, v.IsActive
            };
        }));
    }

    public async Task<ServiceOutcome> CreateVehicleAsync(CreateVehicleRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusTransportManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        if (req.DriverEmployeeId.HasValue)
        {
            var emp = await employeePort.GetEmployeeByIdAsync(tenantId, req.DriverEmployeeId.Value, ct);
            if (emp is null) { return ServiceOutcome.Fail(404, "EMPLOYEE_NOT_FOUND", "Driver not found", "Referenced driver employee does not exist."); }
        }

        var v = new TransportVehicle
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            RegistrationNumber = req.RegistrationNumber.Trim().ToUpperInvariant(),
            VehicleType = string.IsNullOrWhiteSpace(req.VehicleType) ? "Bus" : req.VehicleType.Trim(),
            Capacity = Math.Clamp(req.Capacity, 1, 200),
            DriverEmployeeId = req.DriverEmployeeId,
            DriverName = req.DriverName.Trim(),
            DriverPhone = req.DriverPhone.Trim(),
            GpsDeviceId = req.GpsDeviceId?.Trim()
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.TransportVehicles.Add(v);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/transport/vehicles/{v.Id}", v);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_VEHICLE", "Duplicate registration", "A vehicle with that registration number already exists.");
        }
    }

    public async Task<ServiceOutcome> UpdateVehicleAsync(Guid vehicleId, UpdateVehicleRequest req, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusTransportManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var v = await db.TransportVehicles.FirstOrDefaultAsync(x => x.Id == vehicleId, ct);
        if (v is null) { return ServiceOutcome.Fail(404, "VEHICLE_NOT_FOUND", "Not found", "Vehicle not found."); }

        v.Capacity = Math.Clamp(req.Capacity, 1, 200);
        v.DriverName = req.DriverName.Trim();
        v.DriverPhone = req.DriverPhone.Trim();
        v.GpsDeviceId = req.GpsDeviceId?.Trim();
        v.VehicleType = string.IsNullOrWhiteSpace(req.VehicleType) ? "Bus" : req.VehicleType.Trim();
        v.DriverEmployeeId = req.DriverEmployeeId;
        v.IsActive = req.IsActive;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(v);
    }

    public async Task<ServiceOutcome> RegisterGpsDeviceAsync(Guid vehicleId, RegisterGpsDeviceRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusTransportManage);
        if (err is not null || session is null) { return err!; }
        if (string.IsNullOrWhiteSpace(req.DeviceId)) { return ServiceOutcome.Fail(400, "INVALID_DEVICE_ID", "Device ID required", "Provide a hardware GPS device identifier."); }

        Guid tenantId = session.ActiveTenantId!.Value;
        string deviceId = req.DeviceId.Trim();
        string rawKey = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
        string keyHash = CampusDomainRules.HashToken(rawKey);
        DateTimeOffset now = clock.UtcNow;

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var vehicle = await db.TransportVehicles.FirstOrDefaultAsync(v => v.Id == vehicleId, ct);
            if (vehicle is null) { return ServiceOutcome.Fail(404, "VEHICLE_NOT_FOUND", "Not found", "Vehicle not found."); }

            var existingActive = await db.GpsDeviceRegistrations.Where(d => d.VehicleId == vehicleId && d.IsActive).ToListAsync(ct);
            foreach (var old in existingActive) { old.IsActive = false; old.RevokedAtUtc = now; }

            var reg = new GpsDeviceRegistration
            {
                TenantId = tenantId,
                VehicleId = vehicleId,
                DeviceId = deviceId,
                DeviceKeyHash = keyHash,
                IsActive = true,
                CreatedAtUtc = now
            };
            db.GpsDeviceRegistrations.Add(reg);
            vehicle.GpsDeviceId = deviceId;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            await audit.RecordAsync(tenantId, vehicle.BranchId, session.UserId, "user", "campus.gps_device_registered", "gps_device", reg.Id.ToString("D"), "succeeded", deviceId, correlationId, null, cancellationToken: ct);
            return ServiceOutcome.Created($"/api/v1/transport/vehicles/{vehicleId}/gps-device", new
            {
                reg.Id,
                reg.VehicleId,
                reg.DeviceId,
                deviceKey = rawKey,
                warning = "Store this GPS device key securely; it will not be shown again."
            });
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_DEVICE_ID", "Device already registered", "That GPS device ID is already registered to another vehicle.");
        }
    }

    public async Task<ServiceOutcome> IngestGpsPingAsync(IngestGpsPingRequest req, string? tenantSlugHeader, string? deviceKeyHeader, CancellationToken ct)
    {
        string? slug = !string.IsNullOrWhiteSpace(tenantSlugHeader) ? tenantSlugHeader.Trim() : req.TenantSlug?.Trim();
        string? rawKey = !string.IsNullOrWhiteSpace(deviceKeyHeader) ? deviceKeyHeader.Trim() : req.DeviceKey?.Trim();
        if (string.IsNullOrWhiteSpace(slug) || string.IsNullOrWhiteSpace(rawKey) || string.IsNullOrWhiteSpace(req.DeviceId))
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_CREDENTIALS", "Unauthorized", "Tenant slug, device ID, and device key are required.");
        }
        if (!CampusDomainRules.IsValidCoordinate(req.Latitude, req.Longitude))
        {
            return ServiceOutcome.Fail(400, "INVALID_COORDINATES", "Invalid coordinates", "Latitude must be -90..90 and longitude -180..180.");
        }

        var tenant = await platformPort.ResolveTenantBySlugAsync(slug, ct);
        if (tenant is null) { return ServiceOutcome.Fail(401, "INVALID_DEVICE_CREDENTIALS", "Unauthorized", "Invalid device credentials."); }
        if (!await entitlements.IsEnabledAsync(tenant.Id, EntitlementKeys.CampusOperations, ct))
        {
            return ServiceOutcome.Fail(403, "ENTITLEMENT_REQUIRED", "Feature disabled", "Campus operations entitlement is not active for this tenant.");
        }

        tenantContext.SetVerifiedTenant(tenant.Id);
        string computedHash = CampusDomainRules.HashToken(rawKey);
        byte[] computedBytes = Encoding.UTF8.GetBytes(computedHash);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var reg = await db.GpsDeviceRegistrations.FirstOrDefaultAsync(d => d.DeviceId == req.DeviceId.Trim() && d.IsActive, ct);
        if (reg is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(reg.DeviceKeyHash), computedBytes))
        {
            return ServiceOutcome.Fail(401, "INVALID_DEVICE_CREDENTIALS", "Unauthorized", "Invalid GPS device key.");
        }

        DateTimeOffset now = clock.UtcNow;
        var existing = await gpsCache.TryGetLatestPingAsync(tenant.Id, reg.VehicleId, ct);
        if (!CampusDomainRules.ShouldAcceptGpsPing(existing?.RecordedAtUtc, req.RecordedAtUtc.ToUniversalTime(), now))
        {
            return ServiceOutcome.Ok(new { accepted = false, reason = "STALE_OR_OUT_OF_WINDOW" });
        }

        var ping = new CachedGpsPing(
            tenant.Id,
            reg.VehicleId,
            reg.DeviceId,
            decimal.Round(req.Latitude, 6),
            decimal.Round(req.Longitude, 6),
            Math.Max(0m, decimal.Round(req.SpeedKph, 2)),
            Math.Clamp(decimal.Round(req.HeadingDegrees, 2), 0m, 360m),
            Math.Max(0m, decimal.Round(req.AccuracyMeters, 2)),
            req.RecordedAtUtc.ToUniversalTime(),
            now);
        await gpsCache.TrySetLatestPingAsync(ping, ct);

        reg.LastPingAtUtc = now;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(new { accepted = true, vehicleId = reg.VehicleId, ping.RecordedAtUtc, freshness = "Live" });
    }

    public async Task<ServiceOutcome> GetVehicleLocationAsync(Guid vehicleId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        bool allowed = await CanUserTrackVehicleAsync(tenantId, session.UserId, vehicleId, ct);
        if (!allowed)
        {
            return ServiceOutcome.Fail(403, "GPS_ACCESS_DENIED", "Access denied", "You are not authorized to view live GPS location for this vehicle.");
        }

        var v = await db.TransportVehicles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == vehicleId, ct);
        if (v is null) { return ServiceOutcome.Fail(404, "VEHICLE_NOT_FOUND", "Not found", "Vehicle not found."); }

        DateTimeOffset now = clock.UtcNow;
        var cached = await gpsCache.TryGetLatestPingAsync(tenantId, vehicleId, ct);
        if (cached is not null)
        {
            await audit.RecordAsync(tenantId, v.BranchId, session.UserId, "user", "campus.gps_location_read", "transport_vehicle", vehicleId.ToString("D"), "succeeded", cached.DeviceId, correlationId, null, cancellationToken: ct);
            return ServiceOutcome.Ok(new
            {
                vehicleId = v.Id,
                v.RegistrationNumber,
                cached.DeviceId,
                cached.Latitude,
                cached.Longitude,
                cached.SpeedKph,
                cached.HeadingDegrees,
                cached.AccuracyMeters,
                cached.RecordedAtUtc,
                freshness = CampusDomainRules.ClassifyGpsFreshness(cached.RecordedAtUtc, now),
                source = "redis-gps-cache"
            });
        }

        if (string.IsNullOrWhiteSpace(v.GpsDeviceId))
        {
            return ServiceOutcome.Fail(404, "GPS_DEVICE_NOT_FOUND", "Not found", "Vehicle has no registered GPS device.");
        }

        await audit.RecordAsync(tenantId, v.BranchId, session.UserId, "user", "campus.gps_location_read", "transport_vehicle", vehicleId.ToString("D"), "succeeded", v.GpsDeviceId, correlationId, null, cancellationToken: ct);
        var live = await gpsProvider.GetLatestLocationAsync(v.GpsDeviceId, ct);
        return ServiceOutcome.Ok(new
        {
            vehicleId = v.Id,
            v.RegistrationNumber,
            deviceId = live.GpsDeviceId,
            live.Latitude,
            live.Longitude,
            live.SpeedKph,
            headingDegrees = 0m,
            accuracyMeters = 0m,
            live.RecordedAtUtc,
            freshness = CampusDomainRules.ClassifyGpsFreshness(live.RecordedAtUtc, now),
            source = live.ProviderName
        });
    }

    public async Task<ServiceOutcome> GetMyTrackBusAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;

        var studentIds = new List<Guid>();
        if (authz.HasPermission(PermissionCodes.PortalChildRead))
        {
            studentIds.AddRange(await enrollmentPort.ListLinkedChildIdsAsync(tenantId, session.UserId, ct));
        }
        if (authz.HasPermission(PermissionCodes.PortalSelfRead))
        {
            Guid? selfId = await enrollmentPort.FindLinkedStudentIdAsync(tenantId, session.UserId, ct);
            if (selfId.HasValue) { studentIds.Add(selfId.Value); }
        }
        studentIds = studentIds.Distinct().ToList();
        if (studentIds.Count == 0) { return ServiceOutcome.Ok(Array.Empty<object>()); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var assignments = await db.TransportAssignments.AsNoTracking()
            .Where(a => a.Status == "Active" && studentIds.Contains(a.StudentId))
            .ToListAsync(ct);
        var routeIds = assignments.Select(a => a.TransportRouteId).Distinct().ToList();
        var routes = await db.TransportRoutes.AsNoTracking().Include(r => r.Stops).Where(r => routeIds.Contains(r.Id)).ToDictionaryAsync(r => r.Id, ct);
        var vehicleIds = routes.Values.Where(r => r.VehicleId.HasValue).Select(r => r.VehicleId!.Value).Distinct().ToList();
        var vehicles = await db.TransportVehicles.AsNoTracking().Where(v => vehicleIds.Contains(v.Id)).ToDictionaryAsync(v => v.Id, ct);
        DateTimeOffset now = clock.UtcNow;

        var result = new List<object>();
        foreach (var a in assignments)
        {
            if (!routes.TryGetValue(a.TransportRouteId, out var route)) { continue; }
            var stop = route.Stops.FirstOrDefault(s => s.Id == a.TransportStopId);
            TransportVehicle? vehicle = route.VehicleId.HasValue && vehicles.TryGetValue(route.VehicleId.Value, out var v) ? v : null;
            CachedGpsPing? ping = vehicle is not null ? await gpsCache.TryGetLatestPingAsync(tenantId, vehicle.Id, ct) : null;
            var student = await studentPort.GetStudentByIdAsync(tenantId, a.StudentId, ct);

            result.Add(new
            {
                assignmentId = a.Id,
                studentId = a.StudentId,
                studentName = student?.FullName ?? "Student",
                routeCode = route.Code,
                routeName = route.Name,
                stopName = stop?.StopName,
                pickupTime = stop?.PickupTime,
                dropTime = stop?.DropTime,
                vehicleId = vehicle?.Id,
                vehicleRegistration = vehicle?.RegistrationNumber,
                driverName = vehicle?.DriverName,
                gpsFreshness = CampusDomainRules.ClassifyGpsFreshness(ping?.RecordedAtUtc, now),
                lastLocation = ping is null ? null : new { ping.Latitude, ping.Longitude, ping.SpeedKph, ping.RecordedAtUtc }
            });
        }
        return ServiceOutcome.Ok(result);
    }

    public async Task<ServiceOutcome> ListRoutesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var routes = await db.TransportRoutes.AsNoTracking().Include(r => r.Stops.OrderBy(s => s.SortOrder)).OrderBy(r => r.Code).ToListAsync(ct);
        return ServiceOutcome.Ok(routes);
    }

    public async Task<ServiceOutcome> CreateRouteAsync(CreateRouteRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusTransportManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var route = new TransportRoute
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            VehicleId = req.VehicleId,
            MonthlyFee = Math.Max(0m, decimal.Round(req.MonthlyFee, 4))
        };
        foreach (var s in req.Stops)
        {
            route.Stops.Add(new TransportStop
            {
                TenantId = tenantId,
                TransportRouteId = route.Id,
                StopName = s.StopName.Trim(),
                SortOrder = s.SortOrder,
                PickupTime = s.PickupTime,
                DropTime = s.DropTime,
                Latitude = s.Latitude,
                Longitude = s.Longitude
            });
        }
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.TransportRoutes.Add(route);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/transport/routes/{route.Id}", route);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_ROUTE", "Duplicate route code", "A transport route with that code already exists.");
        }
    }

    public async Task<ServiceOutcome> ListTransportAssignmentsAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusTransportManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var list = await db.TransportAssignments.AsNoTracking().OrderByDescending(a => a.AssignedAtUtc).Take(200).ToListAsync(ct);
        return ServiceOutcome.Ok(list);
    }

    public async Task<ServiceOutcome> AssignTransportAsync(AssignTransportRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusTransportManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var student = await studentPort.GetStudentByIdAsync(tenantId, req.StudentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Student not found", "Referenced student does not exist."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var route = await db.TransportRoutes.Include(r => r.Stops).FirstOrDefaultAsync(r => r.Id == req.TransportRouteId, ct);
        if (route is null) { return ServiceOutcome.Fail(404, "ROUTE_NOT_FOUND", "Route not found", "Transport route not found."); }
        if (!route.Stops.Any(s => s.Id == req.TransportStopId))
        {
            return ServiceOutcome.Fail(400, "INVALID_STOP", "Invalid stop", "Selected stop does not belong to the specified route.");
        }

        if (route.VehicleId.HasValue)
        {
            var vehicle = await db.TransportVehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == route.VehicleId.Value, ct);
            if (vehicle is not null)
            {
                var routeIdsForVehicle = await db.TransportRoutes.AsNoTracking().Where(r => r.VehicleId == vehicle.Id).Select(r => r.Id).ToListAsync(ct);
                int activeCount = await db.TransportAssignments.CountAsync(a => a.Status == "Active" && routeIdsForVehicle.Contains(a.TransportRouteId), ct);
                if (!CampusDomainRules.HasVehicleCapacity(activeCount, vehicle.Capacity))
                {
                    return ServiceOutcome.Fail(409, "VEHICLE_CAPACITY_FULL", "Vehicle full", $"Vehicle {vehicle.RegistrationNumber} has reached capacity ({vehicle.Capacity}).");
                }
            }
        }

        DateTimeOffset now = clock.UtcNow;
        var a = new TransportAssignment
        {
            TenantId = tenantId,
            StudentId = req.StudentId,
            TransportRouteId = req.TransportRouteId,
            TransportStopId = req.TransportStopId,
            EffectiveFrom = req.EffectiveFrom ?? DateOnly.FromDateTime(now.UtcDateTime),
            EffectiveTo = req.EffectiveTo,
            Status = "Active",
            AssignedAtUtc = now
        };
        db.TransportAssignments.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, route.BranchId, session.UserId, "user", "campus.transport_assigned", "transport_assignment", a.Id.ToString("D"), "succeeded", route.Code, correlationId, null,
            outboxEventType: "TransportAssigned",
            outboxPayloadJson: JsonSerializer.Serialize(new { eventId = Guid.CreateVersion7(), tenantId, assignmentId = a.Id, studentId = a.StudentId, routeId = route.Id, stopId = a.TransportStopId, monthlyFee = route.MonthlyFee, assignedAtUtc = now }),
            cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/transport/assignments", a);
    }

    // ─── HOSTELS, ROOMS, BEDS & MESS ────────────────────────────────────────

    public async Task<ServiceOutcome> ListHostelsAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Hostels.AsNoTracking().Include(h => h.Rooms).ThenInclude(r => r.Beds).OrderBy(h => h.Code).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateHostelAsync(CreateHostelRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var h = new Hostel
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            WardenEmployeeId = req.WardenEmployeeId,
            Code = req.Code.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            GenderPolicy = req.GenderPolicy.Trim(),
            MonthlyFee = Math.Max(0m, decimal.Round(req.MonthlyFee, 4))
        };
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.Hostels.Add(h);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/hostels/{h.Id}", h);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_HOSTEL", "Duplicate hostel code", "A hostel with that code already exists.");
        }
    }

    public async Task<ServiceOutcome> CreateHostelRoomAsync(Guid hostelId, CreateHostelRoomRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var room = new HostelRoom
        {
            TenantId = tenantId,
            HostelId = hostelId,
            RoomNumber = req.RoomNumber.Trim().ToUpperInvariant(),
            Floor = req.Floor,
            RoomType = string.IsNullOrWhiteSpace(req.RoomType) ? "Dormitory" : req.RoomType.Trim(),
            MonthlyFee = req.MonthlyFee.HasValue ? Math.Max(0m, decimal.Round(req.MonthlyFee.Value, 4)) : null,
            TotalBeds = req.BedLabels.Count
        };
        foreach (string label in req.BedLabels.Where(l => !string.IsNullOrWhiteSpace(l)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            room.Beds.Add(new HostelBed { TenantId = tenantId, HostelRoomId = room.Id, BedLabel = label.Trim().ToUpperInvariant(), Status = BedStatus.Available });
        }
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.HostelRooms.Add(room);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created($"/api/v1/hostels/{hostelId}/rooms", room);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_ROOM", "Duplicate room", "That room number already exists in this hostel.");
        }
    }

    public async Task<ServiceOutcome> ListHostelAllocationsAsync(bool activeOnly, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.HostelAllocations.AsNoTracking().AsQueryable();
        if (activeOnly) { query = query.Where(a => a.VacatedAtUtc == null); }
        return ServiceOutcome.Ok(await query.OrderByDescending(a => a.AllocatedAtUtc).Take(200).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> AllocateBedAsync(AllocateHostelBedRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var student = await studentPort.GetStudentByIdAsync(tenantId, req.StudentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Student not found", "Referenced student does not exist."); }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var bed = await db.HostelBeds.FirstOrDefaultAsync(b => b.Id == req.HostelBedId, ct);
        if (bed is null) { return ServiceOutcome.Fail(404, "BED_NOT_FOUND", "Not found", "Hostel bed not found."); }
        if (bed.Status != BedStatus.Available)
        {
            return ServiceOutcome.Fail(409, "BED_ALREADY_OCCUPIED", "Bed unavailable", "Only available hostel beds may be allocated.");
        }
        bool studentHasBed = await db.HostelAllocations.AnyAsync(a => a.StudentId == req.StudentId && a.VacatedAtUtc == null, ct);
        if (studentHasBed)
        {
            return ServiceOutcome.Fail(409, "STUDENT_ALREADY_ALLOCATED", "Already allocated", "Student already holds an active hostel bed allocation.");
        }

        DateTimeOffset now = clock.UtcNow;
        bed.Status = BedStatus.Occupied;
        var alloc = new HostelAllocation
        {
            TenantId = tenantId,
            StudentId = req.StudentId,
            HostelBedId = bed.Id,
            MessPlan = string.IsNullOrWhiteSpace(req.MessPlan) ? "Standard" : req.MessPlan.Trim(),
            MonthlyMessFee = Math.Max(0m, decimal.Round(req.MonthlyMessFee, 4)),
            CheckInDate = req.CheckInDate ?? DateOnly.FromDateTime(now.UtcDateTime),
            AllocatedAtUtc = now
        };
        db.HostelAllocations.Add(alloc);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, student.BranchId, session.UserId, "user", "campus.hostel_allocated", "hostel_allocation", alloc.Id.ToString("D"), "succeeded", bed.BedLabel, correlationId, null,
            outboxEventType: "HostelAllocated",
            outboxPayloadJson: JsonSerializer.Serialize(new { eventId = Guid.CreateVersion7(), tenantId, allocationId = alloc.Id, studentId = alloc.StudentId, bedId = bed.Id, alloc.MessPlan, alloc.MonthlyMessFee, allocatedAtUtc = now }),
            cancellationToken: ct);
        return ServiceOutcome.Created("/api/v1/hostels/allocations", alloc);
    }

    public async Task<ServiceOutcome> VacateBedAsync(Guid allocationId, VacateHostelBedRequest? req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var alloc = await db.HostelAllocations.FirstOrDefaultAsync(a => a.Id == allocationId, ct);
        if (alloc is null) { return ServiceOutcome.Fail(404, "ALLOCATION_NOT_FOUND", "Not found", "Hostel allocation not found."); }
        if (alloc.VacatedAtUtc.HasValue) { return ServiceOutcome.Fail(409, "ALREADY_VACATED", "Already vacated", "This bed allocation was already vacated."); }

        DateTimeOffset now = clock.UtcNow;
        alloc.VacatedAtUtc = now;
        alloc.CheckOutDate = req?.CheckOutDate ?? DateOnly.FromDateTime(now.UtcDateTime);
        alloc.VacateReason = req?.Reason?.Trim();
        var bed = await db.HostelBeds.FirstAsync(b => b.Id == alloc.HostelBedId, ct);
        bed.Status = BedStatus.Available;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(session.ActiveTenantId, null, session.UserId, "user", "campus.hostel_vacated", "hostel_allocation", alloc.Id.ToString("D"), "succeeded", bed.BedLabel, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(alloc);
    }

    public async Task<ServiceOutcome> ListMessFacilitiesAsync(CancellationToken ct)
    {
        var (_, err) = CheckAuthenticated(authz);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(new
        {
            facilities = await db.MessFacilities.AsNoTracking().OrderBy(f => f.Name).ToListAsync(ct),
            plans = await db.MessMealPlans.AsNoTracking().OrderBy(p => p.Name).ToListAsync(ct),
            subscriptions = await db.MessSubscriptions.AsNoTracking().OrderByDescending(s => s.CreatedAtUtc).Take(100).ToListAsync(ct)
        });
    }

    public async Task<ServiceOutcome> CreateMessFacilityAsync(CreateMessFacilityRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        var f = new MessFacility { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, Name = req.Name.Trim(), Capacity = Math.Clamp(req.Capacity, 1, 5000) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.MessFacilities.Add(f);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/mess/facilities", f);
    }

    public async Task<ServiceOutcome> CreateMessMealPlanAsync(CreateMessMealPlanRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        var p = new MessMealPlan
        {
            TenantId = session.ActiveTenantId!.Value,
            MessFacilityId = req.MessFacilityId,
            Name = req.Name.Trim(),
            IncludesBreakfast = req.IncludesBreakfast,
            IncludesLunch = req.IncludesLunch,
            IncludesDinner = req.IncludesDinner,
            MonthlyFee = Math.Max(0m, decimal.Round(req.MonthlyFee, 4))
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.MessMealPlans.Add(p);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/mess/plans", p);
    }

    public async Task<ServiceOutcome> CreateMessSubscriptionAsync(CreateMessSubscriptionRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var student = await studentPort.GetStudentByIdAsync(tenantId, req.StudentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Student not found", "Referenced student does not exist."); }

        var sub = new MessSubscription
        {
            TenantId = tenantId,
            StudentId = req.StudentId,
            MessMealPlanId = req.MessMealPlanId,
            StartDate = req.StartDate,
            EndDate = req.EndDate,
            Status = "Active",
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.MessSubscriptions.Add(sub);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/mess/subscriptions", sub);
    }

    public async Task<ServiceOutcome> RecordMessAttendanceAsync(RecordMessAttendanceRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusHostelsManage);
        if (err is not null || session is null) { return err!; }
        var row = new MessAttendance
        {
            TenantId = session.ActiveTenantId!.Value,
            MessSubscriptionId = req.MessSubscriptionId,
            MealDate = req.MealDate,
            MealType = req.MealType.Trim(),
            RecordedAtUtc = clock.UtcNow
        };
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.MessAttendances.Add(row);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return ServiceOutcome.Created("/api/v1/mess/attendance", row);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "MEAL_ALREADY_RECORDED", "Duplicate meal", "Meal attendance was already recorded for this subscription and date.");
        }
    }

    // ─── INVENTORY, ASSETS & MAINTENANCE ────────────────────────────────────

    public async Task<ServiceOutcome> ListAssetsAsync(bool lowStockOnly, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusInventoryRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.InventoryAssets.AsNoTracking().AsQueryable();
        if (lowStockOnly) { query = query.Where(a => a.QuantityOnHand <= a.ReorderLevel); }
        var rows = await query.OrderBy(a => a.AssetCode).ToListAsync(ct);
        return ServiceOutcome.Ok(rows.Select(a => new
        {
            a.Id, a.BranchId, a.AssetCode, a.Name, a.Category, a.Unit, a.QuantityOnHand,
            a.ReorderLevel, isLowStock = a.QuantityOnHand <= a.ReorderLevel,
            a.UnitCost, a.Location, a.IsFixedAsset, a.AssignedTo, a.Condition, a.MaintenanceStatus
        }));
    }

    public async Task<ServiceOutcome> CreateAssetAsync(CreateAssetRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusInventoryManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        int initialQty = Math.Max(0, req.QuantityOnHand);
        var a = new InventoryAsset
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            AssetCode = req.AssetCode.Trim().ToUpperInvariant(),
            Name = req.Name.Trim(),
            Category = req.Category.Trim(),
            Unit = string.IsNullOrWhiteSpace(req.Unit) ? "pcs" : req.Unit.Trim(),
            QuantityOnHand = initialQty,
            ReorderLevel = Math.Max(0, req.ReorderLevel),
            UnitCost = Math.Max(0m, decimal.Round(req.UnitCost, 4)),
            Location = req.Location?.Trim(),
            IsFixedAsset = req.IsFixedAsset,
            AssignedTo = req.AssignedTo?.Trim()
        };

        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            db.InventoryAssets.Add(a);
            if (initialQty > 0)
            {
                db.InventoryTransactions.Add(new InventoryTransaction
                {
                    TenantId = tenantId,
                    InventoryAssetId = a.Id,
                    TransactionType = "stock_in",
                    Quantity = initialQty,
                    BalanceAfter = initialQty,
                    ReferenceNote = "Opening stock balance",
                    PerformedByUserId = session.UserId,
                    OccurredAtUtc = clock.UtcNow
                });
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "campus.asset_created", "inventory_asset", a.Id.ToString("D"), "succeeded", a.AssetCode, correlationId, null, cancellationToken: ct);
            return ServiceOutcome.Created("/api/v1/inventory/items", a);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            return ServiceOutcome.Fail(409, "DUPLICATE_ASSET_CODE", "Duplicate code", "An inventory item with that code already exists.");
        }
    }

    public async Task<ServiceOutcome> ListInventoryTransactionsAsync(Guid assetId, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusInventoryRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.InventoryTransactions.AsNoTracking()
            .Where(t => t.InventoryAssetId == assetId)
            .OrderByDescending(t => t.OccurredAtUtc)
            .Take(200)
            .ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RecordInventoryTransactionAsync(Guid assetId, RecordInventoryTransactionRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusInventoryManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var asset = await db.InventoryAssets.FirstOrDefaultAsync(a => a.Id == assetId, ct);
        if (asset is null) { return ServiceOutcome.Fail(404, "ASSET_NOT_FOUND", "Not found", "Inventory item not found."); }

        var (allowed, newBalance, errorCode) = CampusDomainRules.EvaluateStockTransaction(asset.QuantityOnHand, req.TransactionType, req.Quantity);
        if (!allowed)
        {
            int status = errorCode == "INSUFFICIENT_STOCK" ? 409 : 400;
            return ServiceOutcome.Fail(status, errorCode ?? "INVALID_TRANSACTION", "Stock update rejected", $"Cannot apply '{req.TransactionType}' of {req.Quantity} on balance {asset.QuantityOnHand}.");
        }

        asset.QuantityOnHand = newBalance;
        var ledger = new InventoryTransaction
        {
            TenantId = tenantId,
            InventoryAssetId = asset.Id,
            TransactionType = req.TransactionType.Trim().ToLowerInvariant(),
            Quantity = req.Quantity,
            BalanceAfter = newBalance,
            ReferenceNote = string.IsNullOrWhiteSpace(req.ReferenceNote) ? req.TransactionType.Trim() : req.ReferenceNote.Trim(),
            PerformedByUserId = session.UserId,
            OccurredAtUtc = clock.UtcNow
        };
        db.InventoryTransactions.Add(ledger);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, asset.BranchId, session.UserId, "user", "campus.inventory_tx_recorded", "inventory_transaction", ledger.Id.ToString("D"), "succeeded", $"{ledger.TransactionType}:{ledger.Quantity}", correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/inventory/items/{assetId}/transactions", new
        {
            ledger,
            balance = newBalance,
            isLowStock = newBalance <= asset.ReorderLevel
        });
    }

    public async Task<ServiceOutcome> ListMaintenanceAsync(CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusInventoryRead);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.MaintenanceTickets.AsNoTracking().OrderByDescending(m => m.CreatedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> CreateMaintenanceAsync(CreateMaintenanceRequest req, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusInventoryManage);
        if (err is not null || session is null) { return err!; }
        var t = new MaintenanceTicket
        {
            TenantId = session.ActiveTenantId!.Value,
            InventoryAssetId = req.InventoryAssetId,
            FacilityName = req.FacilityName.Trim(),
            IssueSummary = req.IssueSummary.Trim(),
            Priority = req.Priority.Trim(),
            EstimatedCost = Math.Max(0m, decimal.Round(req.EstimatedCost, 4)),
            ReportedByUserId = session.UserId,
            CreatedAtUtc = clock.UtcNow
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.MaintenanceTickets.Add(t);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/maintenance", t);
    }

    public async Task<ServiceOutcome> UpdateMaintenanceStatusAsync(Guid ticketId, UpdateMaintenanceStatusRequest req, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusInventoryManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var ticket = await db.MaintenanceTickets.FirstOrDefaultAsync(t => t.Id == ticketId, ct);
        if (ticket is null) { return ServiceOutcome.Fail(404, "TICKET_NOT_FOUND", "Not found", "Maintenance ticket not found."); }
        ticket.Status = req.Status.Trim();
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(ticket);
    }

    // ─── VISITORS, QR GATE PASSES & SAFEGUARDED EXIT ────────────────────────

    public async Task<ServiceOutcome> ListVisitorsAsync(bool activeOnly, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage);
        if (err is not null) { return err; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.VisitorLogs.AsNoTracking().AsQueryable();
        if (activeOnly) { query = query.Where(v => v.CheckedOutAtUtc == null); }
        var rows = await query.OrderByDescending(v => v.CheckedInAtUtc).Take(100).ToListAsync(ct);
        return ServiceOutcome.Ok(rows.Select(v => new
        {
            v.Id, v.BranchId, v.PassNumber, v.VisitorName,
            phoneMasked = CampusDomainRules.MaskPhone(v.Phone),
            v.Purpose, v.IdProofType, v.HostUserId, v.HostEmployeeId,
            v.CheckedInAtUtc, v.CheckedOutAtUtc
        }));
    }

    public async Task<ServiceOutcome> CheckInVisitorAsync(CheckInVisitorRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        DateTimeOffset now = clock.UtcNow;
        var (opaqueToken, tokenHash) = CampusDomainRules.GenerateOpaqueGatePassToken();
        string passNumber = $"VIS-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}";

        var v = new VisitorLog
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            PassNumber = passNumber,
            VisitorName = req.VisitorName.Trim(),
            Phone = req.Phone.Trim(),
            Purpose = req.Purpose.Trim(),
            IdProofType = req.IdProofType?.Trim(),
            HostUserId = req.HostUserId,
            HostEmployeeId = req.HostEmployeeId,
            QrTokenHash = tokenHash,
            CheckedInAtUtc = now
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.VisitorLogs.Add(v);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "campus.visitor_checked_in", "visitor_log", v.Id.ToString("D"), "succeeded", passNumber, correlationId, null,
            outboxEventType: "GatePassIssued",
            outboxPayloadJson: JsonSerializer.Serialize(new { eventId = Guid.CreateVersion7(), tenantId, visitorId = v.Id, passNumber, hostEmployeeId = v.HostEmployeeId, hostUserId = v.HostUserId, checkedInAtUtc = now }),
            cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/visitors/{v.Id}", new
        {
            v.Id, v.BranchId, v.PassNumber, v.VisitorName,
            phoneMasked = CampusDomainRules.MaskPhone(v.Phone),
            v.Purpose, v.IdProofType, v.CheckedInAtUtc,
            qrPassToken = opaqueToken
        });
    }

    public async Task<ServiceOutcome> VerifyVisitorQrTokenAsync(VerifyVisitorQrRequest req, CancellationToken ct)
    {
        var (_, err) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage);
        if (err is not null) { return err; }
        if (string.IsNullOrWhiteSpace(req.Token)) { return ServiceOutcome.Fail(400, "INVALID_QR_TOKEN", "Invalid token", "QR pass token is required."); }
        string hash = CampusDomainRules.HashToken(req.Token);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var v = await db.VisitorLogs.AsNoTracking().FirstOrDefaultAsync(x => x.QrTokenHash == hash, ct);
        if (v is null) { return ServiceOutcome.Fail(404, "QR_PASS_NOT_FOUND", "Not found", "QR pass token not recognized."); }
        return ServiceOutcome.Ok(new
        {
            valid = v.CheckedOutAtUtc == null,
            v.Id, v.PassNumber, v.VisitorName,
            phoneMasked = CampusDomainRules.MaskPhone(v.Phone),
            v.Purpose, v.CheckedInAtUtc, v.CheckedOutAtUtc
        });
    }

    public async Task<ServiceOutcome> CheckOutVisitorAsync(Guid visitorId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var v = await db.VisitorLogs.FirstOrDefaultAsync(x => x.Id == visitorId, ct);
        if (v is null) { return ServiceOutcome.Fail(404, "VISITOR_NOT_FOUND", "Not found", "Visitor log not found."); }
        if (v.CheckedOutAtUtc.HasValue) { return ServiceOutcome.Fail(409, "ALREADY_CHECKED_OUT", "Already checked out", "Visitor has already checked out."); }
        v.CheckedOutAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, v.BranchId, session.UserId, "user", "campus.visitor_checked_out", "visitor_log", v.Id.ToString("D"), "succeeded", v.PassNumber, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(new { v.Id, v.PassNumber, v.CheckedOutAtUtc });
    }

    public async Task<ServiceOutcome> ListGatePassesAsync(CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        bool canReadAll = authz.HasPermission(PermissionCodes.CampusGatepassRequest) || authz.HasPermission(PermissionCodes.CampusGatepassApprove);
        if (!canReadAll && !authz.HasPermission(PermissionCodes.PortalChildRead))
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Missing gate pass permission.");
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var query = db.GatePasses.AsNoTracking().AsQueryable();
        if (!canReadAll)
        {
            var childIds = await enrollmentPort.ListLinkedChildIdsAsync(session.ActiveTenantId!.Value, session.UserId, ct);
            query = query.Where(g => childIds.Contains(g.StudentId));
        }
        return ServiceOutcome.Ok(await query.OrderByDescending(g => g.IssuedAtUtc).Take(100).ToListAsync(ct));
    }

    public async Task<ServiceOutcome> RequestGatePassAsync(RequestGatePassRequest req, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckAuthenticated(authz);
        if (err is not null || session is null) { return err!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        bool allowed = authz.HasPermission(PermissionCodes.CampusGatepassRequest)
            || await enrollmentPort.CanUserAccessStudentAsync(tenantId, session.UserId, req.StudentId, ct);
        if (!allowed)
        {
            return ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", "Not authorized to request a gate pass for this student.");
        }

        var student = await studentPort.GetStudentByIdAsync(tenantId, req.StudentId, ct);
        if (student is null) { return ServiceOutcome.Fail(404, "STUDENT_NOT_FOUND", "Student not found", "Referenced student does not exist."); }

        DateTimeOffset now = clock.UtcNow;
        var pass = new GatePass
        {
            TenantId = tenantId,
            BranchId = req.BranchId,
            StudentId = req.StudentId,
            RequestedByUserId = session.UserId,
            AuthorizedPickupName = req.AuthorizedPickupName.Trim(),
            Reason = req.Reason.Trim(),
            PassCode = $"GP-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}",
            Status = GatePassStatus.Pending,
            IssuedAtUtc = now
        };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.GatePasses.Add(pass);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(tenantId, req.BranchId, session.UserId, "user", "campus.gate_pass_requested", "gate_pass", pass.Id.ToString("D"), "succeeded", pass.PassCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/campus/gate-passes/{pass.Id}", pass);
    }

    public async Task<ServiceOutcome> ApproveGatePassAsync(Guid passId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusGatepassApprove);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pass = await db.GatePasses.FirstOrDefaultAsync(p => p.Id == passId, ct);
        if (pass is null) { return ServiceOutcome.Fail(404, "GATE_PASS_NOT_FOUND", "Not found", "Gate pass not found."); }
        if (pass.Status != GatePassStatus.Pending) { return ServiceOutcome.Fail(409, "INVALID_TRANSITION", "Invalid state", "Only pending gate passes can be approved."); }
        pass.Status = GatePassStatus.Approved;
        pass.ApprovedByUserId = session.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, pass.BranchId, session.UserId, "user", "campus.gate_pass_approved", "gate_pass", pass.Id.ToString("D"), "succeeded", pass.PassCode, correlationId, null,
            outboxEventType: "GatePassIssued",
            outboxPayloadJson: JsonSerializer.Serialize(new { eventId = Guid.CreateVersion7(), tenantId = session.ActiveTenantId, gatePassId = pass.Id, pass.StudentId, pass.PassCode, approvedAtUtc = clock.UtcNow }),
            cancellationToken: ct);
        return ServiceOutcome.Ok(pass);
    }

    public async Task<ServiceOutcome> RejectGatePassAsync(Guid passId, string? reason, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusGatepassApprove);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pass = await db.GatePasses.FirstOrDefaultAsync(p => p.Id == passId, ct);
        if (pass is null) { return ServiceOutcome.Fail(404, "GATE_PASS_NOT_FOUND", "Not found", "Gate pass not found."); }
        if (pass.Status != GatePassStatus.Pending) { return ServiceOutcome.Fail(409, "INVALID_TRANSITION", "Invalid state", "Only pending gate passes can be rejected."); }
        pass.Status = GatePassStatus.Rejected;
        pass.ApprovedByUserId = session.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, pass.BranchId, session.UserId, "user", "campus.gate_pass_rejected", "gate_pass", pass.Id.ToString("D"), "succeeded", reason ?? pass.PassCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(pass);
    }

    public async Task<ServiceOutcome> RedeemGatePassAsync(Guid passId, string correlationId, CancellationToken ct)
    {
        var (session, err) = CheckPermission(authz, PermissionCodes.CampusGatepassApprove);
        if (err is not null || session is null) { return err!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pass = await db.GatePasses.FirstOrDefaultAsync(p => p.Id == passId, ct);
        if (pass is null) { return ServiceOutcome.Fail(404, "GATE_PASS_NOT_FOUND", "Not found", "Gate pass not found."); }
        try { CampusSafetyRules.EnsureGatePassCanBeUsed(pass.Status); }
        catch (DomainException ex) { return ServiceOutcome.Fail(409, ex.ErrorCode, "Cannot redeem", ex.Message); }
        pass.Status = GatePassStatus.Used;
        pass.UsedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, pass.BranchId, session.UserId, "user", "campus.gate_pass_redeemed", "gate_pass", pass.Id.ToString("D"), "succeeded", pass.PassCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(pass);
    }
}
