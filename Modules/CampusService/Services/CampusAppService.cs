using Microsoft.AspNetCore.Http;

using EduCore.BuildingBlocks.Abstractions.Ports;

using EduCore.BuildingBlocks.Security;

using EduCore.BuildingBlocks.Domain.Abstractions;

using EduCore.BuildingBlocks.Domain.Exceptions;

using EduCore.Modules.Campus.Contracts;

using EduCore.Modules.Campus.Domain;

using EduCore.Modules.Campus.Persistence;

using EduCore.BuildingBlocks.Abstractions.Security;

using Microsoft.EntityFrameworkCore;

using EduCore.BuildingBlocks.Application.Results;

using EduCore.Modules.Campus.Models;



namespace EduCore.Modules.Campus.Services;



public sealed class CampusAppService(IAuthorizationPolicyContext authz, CampusDbContext db, IClock clock, IGpsTelemetryProvider gps, IAuditEventRecorder audit)

{


    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckAuthenticated(IAuthorizationPolicyContext ctx, bool allowDuringMfaSetup = false)
    {
        var session = ctx.CurrentSession;
        if (session is null) { return (null, ServiceOutcome.Fail(401, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue.")); }
        if (session.MfaSetupRequired && !allowDuringMfaSetup) { return (null, ServiceOutcome.Fail(403, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource.")); }
        return (session, null);
    }

    private static (AuthenticatedSessionSnapshot? Session, ServiceOutcome? Error) CheckPermission(IAuthorizationPolicyContext ctx, string permissionCode, bool requireTenantScope = false, bool requirePlatformScope = false)
    {
        var (session, err) = CheckAuthenticated(ctx);
        if (err is not null || session is null) { return (null, err); }
        if (requirePlatformScope && !session.IsPlatformMode) { return (null, ServiceOutcome.Fail(403, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action.")); }
        if (requireTenantScope && !session.ActiveTenantId.HasValue) { return (null, ServiceOutcome.Fail(403, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action.")); }
        if (!ctx.HasPermission(permissionCode)) { return (null, ServiceOutcome.Fail(403, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'.")); }
        return (session, null);
    }


    public async Task<ServiceOutcome> ListLibraryItemsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.LibraryItems.AsNoTracking().Include(i => i.Copies).OrderBy(i => i.Title).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateLibraryItemAsync(CreateLibraryItemRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusLibraryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var item = new LibraryItem { TenantId = tenantId, Isbn = req.Isbn?.Trim(), Title = req.Title.Trim(), Author = req.Author.Trim(), Category = req.Category.Trim(), DailyFineRate = Math.Max(0m, decimal.Round(req.DailyFineRate, 4)) };
        foreach (string bc in req.Barcodes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            item.Copies.Add(new LibraryCopy { TenantId = tenantId, LibraryItemId = item.Id, Barcode = bc.Trim().ToUpperInvariant(), Status = CopyStatus.Available });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LibraryItems.Add(item);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/campus/library/items/{item.Id}", item);
    }



    public async Task<ServiceOutcome> IssueLoanAsync(IssueLoanRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusLibraryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var copy = await db.LibraryCopies.FirstOrDefaultAsync(c => c.Id == req.LibraryCopyId, ct);
        if (copy is null) { return ServiceOutcome.Fail( 404, "COPY_NOT_FOUND", "Not found", "Book copy not found."); }
        if (copy.Status != CopyStatus.Available) { return ServiceOutcome.Fail( 409, "COPY_UNAVAILABLE", "Unavailable", "Only available copies may be issued."); }
        copy.Status = CopyStatus.Issued;
        DateTimeOffset now = clock.UtcNow;
        var loan = new LibraryLoan { TenantId = session.ActiveTenantId!.Value, LibraryCopyId = copy.Id, BorrowerUserId = req.BorrowerUserId, IssuedAtUtc = now, DueAtUtc = now.AddDays(Math.Clamp(req.LoanDays, 1, 90)) };
        db.LibraryLoans.Add(loan);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/campus/library/loans/{loan.Id}", loan);
    }



    public async Task<ServiceOutcome> RenewLoanAsync(Guid loanId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusLibraryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await db.LibraryLoans.FirstOrDefaultAsync(l => l.Id == loanId, ct);
        if (loan is null) { return ServiceOutcome.Fail( 404, "LOAN_NOT_FOUND", "Not found", "Loan not found."); }
        try { LibraryFineCalculator.EnsureCanRenew(loan.RenewalCount, loan.ReturnedAtUtc); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 409, ex.ErrorCode, "Cannot renew", ex.Message); }
        loan.RenewalCount++;
        loan.DueAtUtc = loan.DueAtUtc.AddDays(14);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(loan);
    }



    public async Task<ServiceOutcome> ReturnLoanAsync(Guid loanId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusLibraryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var loan = await db.LibraryLoans.FirstOrDefaultAsync(l => l.Id == loanId, ct);
        if (loan is null) { return ServiceOutcome.Fail( 404, "LOAN_NOT_FOUND", "Not found", "Loan not found."); }
        if (loan.ReturnedAtUtc.HasValue) { return ServiceOutcome.Fail( 409, "ALREADY_RETURNED", "Already returned", "Copy was already returned."); }
        var copy = await db.LibraryCopies.FirstAsync(c => c.Id == loan.LibraryCopyId, ct);
        var item = await db.LibraryItems.AsNoTracking().FirstAsync(i => i.Id == copy.LibraryItemId, ct);
        DateTimeOffset now = clock.UtcNow;
        loan.ReturnedAtUtc = now;
        loan.FineAmount = LibraryFineCalculator.CalculateOverdueFine(loan.DueAtUtc, now, item.DailyFineRate);
        loan.FineStatus = loan.FineAmount > 0m ? "Assessed" : "None";
        copy.Status = CopyStatus.Available;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(loan);
    }



    public async Task<ServiceOutcome> RecordLibraryAuditAsync(RecordLibraryAuditRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusLibraryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var audit = new LibraryInventoryAudit { TenantId = session.ActiveTenantId!.Value, AuditDate = req.AuditDate, TotalExpected = req.TotalExpected, TotalScanned = req.TotalScanned, MissingCount = Math.Max(0, req.TotalExpected - req.TotalScanned), ConductedByUserId = session.UserId, Notes = req.Notes?.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.LibraryInventoryAudits.Add(audit);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/library/audits", audit);
    }



    public async Task<ServiceOutcome> ListVehiclesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TransportVehicles.AsNoTracking().OrderBy(v => v.RegistrationNumber).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateVehicleAsync(CreateVehicleRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusTransportManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var v = new TransportVehicle { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, RegistrationNumber = req.RegistrationNumber.Trim().ToUpperInvariant(), Capacity = Math.Max(1, req.Capacity), DriverName = req.DriverName.Trim(), DriverPhone = req.DriverPhone.Trim(), GpsDeviceId = req.GpsDeviceId?.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TransportVehicles.Add(v);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/campus/transport/vehicles/{v.Id}", v);
    }



    public async Task<ServiceOutcome> GetVehicleLocationAsync(Guid vehicleId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.StudentsRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var v = await db.TransportVehicles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == vehicleId, ct);
        if (v is null || string.IsNullOrWhiteSpace(v.GpsDeviceId)) { return ServiceOutcome.Fail( 404, "GPS_DEVICE_NOT_FOUND", "Not found", "Vehicle or GPS device is not configured."); }
        await audit.RecordAsync(session.ActiveTenantId, v.BranchId, session.UserId, "user", "campus.gps_location_read", "transport_vehicle", vehicleId.ToString("D"), "succeeded", v.GpsDeviceId, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(await gps.GetLatestLocationAsync(v.GpsDeviceId, ct));
    }



    public async Task<ServiceOutcome> ListRoutesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.TransportRoutes.AsNoTracking().Include(r => r.Stops).OrderBy(r => r.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateRouteAsync(CreateRouteRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusTransportManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var route = new TransportRoute { TenantId = tenantId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), VehicleId = req.VehicleId, MonthlyFee = Math.Max(0m, decimal.Round(req.MonthlyFee, 4)) };
        foreach (var s in req.Stops) { route.Stops.Add(new TransportStop { TenantId = tenantId, TransportRouteId = route.Id, StopName = s.StopName.Trim(), SortOrder = s.SortOrder, PickupTime = s.PickupTime }); }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TransportRoutes.Add(route);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/campus/transport/routes/{route.Id}", route);
    }



    public async Task<ServiceOutcome> AssignTransportAsync(AssignTransportRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusTransportManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var a = new TransportAssignment { TenantId = session.ActiveTenantId!.Value, StudentId = req.StudentId, TransportRouteId = req.TransportRouteId, TransportStopId = req.TransportStopId, AssignedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.TransportAssignments.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/transport/assignments", a);
    }



    public async Task<ServiceOutcome> ListHostelsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckAuthenticated(authz, allowDuringMfaSetup: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.Hostels.AsNoTracking().Include(h => h.Rooms).ThenInclude(r => r.Beds).OrderBy(h => h.Code).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateHostelAsync(CreateHostelRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusHostelsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var h = new Hostel { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, Code = req.Code.Trim().ToUpperInvariant(), Name = req.Name.Trim(), GenderPolicy = req.GenderPolicy.Trim(), MonthlyFee = Math.Max(0m, decimal.Round(req.MonthlyFee, 4)) };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.Hostels.Add(h);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/campus/hostels/{h.Id}", h);
    }



    public async Task<ServiceOutcome> CreateHostelRoomAsync(Guid hostelId, CreateHostelRoomRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusHostelsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        Guid tenantId = session.ActiveTenantId!.Value;
        var room = new HostelRoom { TenantId = tenantId, HostelId = hostelId, RoomNumber = req.RoomNumber.Trim().ToUpperInvariant(), TotalBeds = req.BedLabels.Count };
        foreach (string label in req.BedLabels.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            room.Beds.Add(new HostelBed { TenantId = tenantId, HostelRoomId = room.Id, BedLabel = label.Trim().ToUpperInvariant(), Status = BedStatus.Available });
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.HostelRooms.Add(room);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/hostels/rooms", room);
    }



    public async Task<ServiceOutcome> AllocateBedAsync(AllocateHostelBedRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusHostelsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var bed = await db.HostelBeds.FirstOrDefaultAsync(b => b.Id == req.HostelBedId, ct);
        if (bed is null) { return ServiceOutcome.Fail( 404, "BED_NOT_FOUND", "Not found", "Hostel bed not found."); }
        if (bed.Status != BedStatus.Available) { return ServiceOutcome.Fail( 409, "BED_UNAVAILABLE", "Unavailable", "Only available hostel beds can be allocated."); }
        bed.Status = BedStatus.Occupied;
        var alloc = new HostelAllocation { TenantId = session.ActiveTenantId!.Value, StudentId = req.StudentId, HostelBedId = bed.Id, MessPlan = req.MessPlan.Trim(), MonthlyMessFee = Math.Max(0m, decimal.Round(req.MonthlyMessFee, 4)), AllocatedAtUtc = clock.UtcNow };
        db.HostelAllocations.Add(alloc);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/hostels/allocations", alloc);
    }



    public async Task<ServiceOutcome> VacateBedAsync(Guid allocationId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusHostelsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var alloc = await db.HostelAllocations.FirstOrDefaultAsync(a => a.Id == allocationId, ct);
        if (alloc is null) { return ServiceOutcome.Fail( 404, "ALLOCATION_NOT_FOUND", "Not found", "Hostel allocation not found."); }
        alloc.VacatedAtUtc = clock.UtcNow;
        var bed = await db.HostelBeds.FirstAsync(b => b.Id == alloc.HostelBedId, ct);
        bed.Status = BedStatus.Available;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(alloc);
    }



    public async Task<ServiceOutcome> ListAssetsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusInventoryRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.InventoryAssets.AsNoTracking().OrderBy(a => a.AssetCode).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateAssetAsync(CreateAssetRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusInventoryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var a = new InventoryAsset { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, AssetCode = req.AssetCode.Trim().ToUpperInvariant(), Name = req.Name.Trim(), Category = req.Category.Trim(), QuantityOnHand = Math.Max(0, req.QuantityOnHand), UnitCost = Math.Max(0m, decimal.Round(req.UnitCost, 4)), Location = req.Location?.Trim() };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.InventoryAssets.Add(a);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/assets", a);
    }



    public async Task<ServiceOutcome> ListMaintenanceAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusInventoryRead, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.MaintenanceTickets.AsNoTracking().OrderByDescending(m => m.CreatedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CreateMaintenanceAsync(CreateMaintenanceRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusInventoryManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        if (!session.ActiveTenantId.HasValue) { return ServiceOutcome.Fail( 403, "TENANT_SCOPE_REQUIRED", "Tenant required", "Select an active institution tenant."); }
        var t = new MaintenanceTicket { TenantId = session.ActiveTenantId.Value, InventoryAssetId = req.InventoryAssetId, FacilityName = req.FacilityName.Trim(), IssueSummary = req.IssueSummary.Trim(), Priority = req.Priority.Trim(), EstimatedCost = Math.Max(0m, decimal.Round(req.EstimatedCost, 4)), ReportedByUserId = session.UserId, CreatedAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.MaintenanceTickets.Add(t);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created("/api/v1/campus/maintenance", t);
    }



    public async Task<ServiceOutcome> ListVisitorsAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.VisitorLogs.AsNoTracking().OrderByDescending(v => v.CheckedInAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> CheckInVisitorAsync(CheckInVisitorRequest req, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        var v = new VisitorLog { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, VisitorName = req.VisitorName.Trim(), Phone = req.Phone.Trim(), Purpose = req.Purpose.Trim(), HostUserId = req.HostUserId, CheckedInAtUtc = clock.UtcNow };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.VisitorLogs.Add(v);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Created($"/api/v1/campus/visitors/{v.Id}", v);
    }



    public async Task<ServiceOutcome> CheckOutVisitorAsync(Guid visitorId, CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusVisitorsManage, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var v = await db.VisitorLogs.FirstOrDefaultAsync(x => x.Id == visitorId, ct);
        if (v is null) { return ServiceOutcome.Fail( 404, "VISITOR_NOT_FOUND", "Not found", "Visitor log not found."); }
        v.CheckedOutAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return ServiceOutcome.Ok(v);
    }



    public async Task<ServiceOutcome> ListGatePassesAsync(CancellationToken ct)

    {
        var (_, authErr) = CheckPermission(authz, PermissionCodes.CampusGatepassRequest, requireTenantScope: true, requirePlatformScope: false);
        if (authErr is not null)
        {
            var (_, apprErr) = CheckPermission(authz, PermissionCodes.CampusGatepassApprove, requireTenantScope: true, requirePlatformScope: false);
            if (apprErr is not null) { return apprErr; }
        }

        if (authErr is not null) { return authErr; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        return ServiceOutcome.Ok(await db.GatePasses.AsNoTracking().OrderByDescending(g => g.IssuedAtUtc).Take(100).ToListAsync(ct));
    }



    public async Task<ServiceOutcome> RequestGatePassAsync(RequestGatePassRequest req, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusGatepassRequest, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        DateTimeOffset now = clock.UtcNow;
        var pass = new GatePass { TenantId = session.ActiveTenantId!.Value, BranchId = req.BranchId, StudentId = req.StudentId, RequestedByUserId = session.UserId, AuthorizedPickupName = req.AuthorizedPickupName.Trim(), Reason = req.Reason.Trim(), PassCode = $"GP-{now:yyyyMMdd}-{Guid.CreateVersion7().ToString("N")[..6].ToUpperInvariant()}", Status = GatePassStatus.Pending, IssuedAtUtc = now };
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.GatePasses.Add(pass);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, req.BranchId, session.UserId, "user", "campus.gate_pass_requested", "gate_pass", pass.Id.ToString("D"), "succeeded", pass.PassCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Created($"/api/v1/campus/gate-passes/{pass.Id}", pass);
    }



    public async Task<ServiceOutcome> ApproveGatePassAsync(Guid passId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusGatepassApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pass = await db.GatePasses.FirstOrDefaultAsync(p => p.Id == passId, ct);
        if (pass is null) { return ServiceOutcome.Fail( 404, "GATE_PASS_NOT_FOUND", "Not found", "Gate pass not found."); }
        if (pass.Status != GatePassStatus.Pending) { return ServiceOutcome.Fail( 409, "INVALID_TRANSITION", "Invalid state", "Only pending gate passes can be approved."); }
        pass.Status = GatePassStatus.Approved;
        pass.ApprovedByUserId = session.UserId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, pass.BranchId, session.UserId, "user", "campus.gate_pass_approved", "gate_pass", pass.Id.ToString("D"), "succeeded", pass.PassCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(pass);
    }



    public async Task<ServiceOutcome> RedeemGatePassAsync(Guid passId, string correlationId, CancellationToken ct)

    {
        var (session, authErr) = CheckPermission(authz, PermissionCodes.CampusGatepassApprove, requireTenantScope: true, requirePlatformScope: false);

        if (authErr is not null || session is null) { return authErr!; }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var pass = await db.GatePasses.FirstOrDefaultAsync(p => p.Id == passId, ct);
        if (pass is null) { return ServiceOutcome.Fail( 404, "GATE_PASS_NOT_FOUND", "Not found", "Gate pass not found."); }
        try { CampusSafetyRules.EnsureGatePassCanBeUsed(pass.Status); }
        catch (DomainException ex) { return ServiceOutcome.Fail( 409, ex.ErrorCode, "Cannot redeem", ex.Message); }
        pass.Status = GatePassStatus.Used;
        pass.UsedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await audit.RecordAsync(session.ActiveTenantId, pass.BranchId, session.UserId, "user", "campus.gate_pass_redeemed", "gate_pass", pass.Id.ToString("D"), "succeeded", pass.PassCode, correlationId, null, cancellationToken: ct);
        return ServiceOutcome.Ok(pass);
    }



}

