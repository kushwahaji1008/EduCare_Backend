using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Campus.Models;
using EduCare.Modules.Campus.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Modules.Campus.Controllers.V1;

[ApiController]
[Route("")]
public sealed class CampusController(
    [FromServices] CampusAppService libraryService,
    [FromServices] CampusOperationsService opsService) : ControllerBase
{
    // ─── DASHBOARD ──────────────────────────────────────────────────────────
    [HttpGet("/api/v1/campus/dashboard")]
    public async Task<IResult> GetDashboardAsync(CancellationToken ct)
        => (await libraryService.GetDashboardAsync(ct)).ToHttpResult(HttpContext);

    // ─── LIBRARY (service.campus.library) ───────────────────────────────────
    [HttpGet("/api/v1/library/policy")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> GetLibraryPolicyAsync(CancellationToken ct)
        => (await libraryService.GetLibraryPolicyAsync(ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/library/policy")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> UpsertLibraryPolicyAsync([FromBody] LibraryPolicyRequest req, CancellationToken ct)
        => (await libraryService.UpsertLibraryPolicyAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/library/items")]
    [HttpGet("/api/v1/campus/library/items")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> ListLibraryItemsAsync([FromQuery] string? search, [FromQuery] string? category, [FromQuery] bool includeArchived = false, CancellationToken ct = default)
        => (await libraryService.ListLibraryItemsAsync(search, category, includeArchived, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/library/items")]
    [HttpPost("/api/v1/campus/library/items")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> CreateLibraryItemAsync([FromBody] CreateLibraryItemRequest req, CancellationToken ct)
        => (await libraryService.CreateLibraryItemAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/library/items/{itemId:guid}")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> UpdateLibraryItemAsync([FromRoute] Guid itemId, [FromBody] UpdateLibraryItemRequest req, CancellationToken ct)
        => (await libraryService.UpdateLibraryItemAsync(itemId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/library/items/{itemId:guid}/copies")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> AddLibraryCopiesAsync([FromRoute] Guid itemId, [FromBody] AddLibraryCopiesRequest req, CancellationToken ct)
        => (await libraryService.AddLibraryCopiesAsync(itemId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/library/loans")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> ListLibraryLoansAsync([FromQuery] string? status, [FromQuery] Guid? borrowerUserId, CancellationToken ct)
        => (await libraryService.ListLibraryLoansAsync(status, borrowerUserId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/library/loans")]
    [HttpPost("/api/v1/campus/library/loans")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> IssueLoanAsync([FromBody] IssueLoanRequest req, CancellationToken ct)
        => (await libraryService.IssueLoanAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/library/loans/{loanId:guid}/renew")]
    [HttpPost("/api/v1/campus/library/loans/{loanId:guid}/renew")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> RenewLoanAsync([FromRoute] Guid loanId, CancellationToken ct)
        => (await libraryService.RenewLoanAsync(loanId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/library/loans/{loanId:guid}/return")]
    [HttpPost("/api/v1/campus/library/loans/{loanId:guid}/return")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> ReturnLoanAsync([FromRoute] Guid loanId, CancellationToken ct)
        => (await libraryService.ReturnLoanAsync(loanId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/library/audits")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> ListLibraryAuditsAsync(CancellationToken ct)
        => (await libraryService.ListLibraryAuditsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/library/audits")]
    [HttpPost("/api/v1/campus/library/audits")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]
    public async Task<IResult> RecordLibraryAuditAsync([FromBody] RecordLibraryAuditRequest req, CancellationToken ct)
        => (await libraryService.RecordLibraryAuditAsync(req, ct)).ToHttpResult(HttpContext);

    // ─── TRANSPORT & LIVE GPS (service.campus.operations) ───────────────────
    [HttpGet("/api/v1/transport/vehicles")]
    [HttpGet("/api/v1/campus/transport/vehicles")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListVehiclesAsync(CancellationToken ct)
        => (await opsService.ListVehiclesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/transport/vehicles")]
    [HttpPost("/api/v1/campus/transport/vehicles")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateVehicleAsync([FromBody] CreateVehicleRequest req, CancellationToken ct)
        => (await opsService.CreateVehicleAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPut("/api/v1/transport/vehicles/{vehicleId:guid}")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> UpdateVehicleAsync([FromRoute] Guid vehicleId, [FromBody] UpdateVehicleRequest req, CancellationToken ct)
        => (await opsService.UpdateVehicleAsync(vehicleId, req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/transport/vehicles/{vehicleId:guid}/gps-device")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> RegisterGpsDeviceAsync([FromRoute] Guid vehicleId, [FromBody] RegisterGpsDeviceRequest req, CancellationToken ct)
        => (await opsService.RegisterGpsDeviceAsync(vehicleId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/transport/gps/ping")]
    [AllowAnonymous]
    [SkipEntitlement]
    public async Task<IResult> IngestGpsPingAsync(
        [FromBody] IngestGpsPingRequest req,
        [FromHeader(Name = "X-Tenant-Slug")] string? tenantSlugHeader,
        [FromHeader(Name = "X-Device-Key")] string? deviceKeyHeader,
        CancellationToken ct)
        => (await opsService.IngestGpsPingAsync(req, tenantSlugHeader, deviceKeyHeader, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/transport/vehicles/{vehicleId:guid}/location")]
    [HttpGet("/api/v1/campus/transport/vehicles/{vehicleId:guid}/location")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> GetVehicleLocationAsync([FromRoute] Guid vehicleId, CancellationToken ct)
        => (await opsService.GetVehicleLocationAsync(vehicleId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/transport/track-bus/me")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> GetMyTrackBusAsync(CancellationToken ct)
        => (await opsService.GetMyTrackBusAsync(ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/transport/routes")]
    [HttpGet("/api/v1/campus/transport/routes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListRoutesAsync(CancellationToken ct)
        => (await opsService.ListRoutesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/transport/routes")]
    [HttpPost("/api/v1/campus/transport/routes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateRouteAsync([FromBody] CreateRouteRequest req, CancellationToken ct)
        => (await opsService.CreateRouteAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/transport/assignments")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListTransportAssignmentsAsync(CancellationToken ct)
        => (await opsService.ListTransportAssignmentsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/transport/assignments")]
    [HttpPost("/api/v1/campus/transport/assignments")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> AssignTransportAsync([FromBody] AssignTransportRequest req, CancellationToken ct)
        => (await opsService.AssignTransportAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    // ─── HOSTELS & MESS (service.campus.operations) ─────────────────────────
    [HttpGet("/api/v1/hostels")]
    [HttpGet("/api/v1/campus/hostels")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListHostelsAsync(CancellationToken ct)
        => (await opsService.ListHostelsAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hostels")]
    [HttpPost("/api/v1/campus/hostels")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateHostelAsync([FromBody] CreateHostelRequest req, CancellationToken ct)
        => (await opsService.CreateHostelAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hostels/{hostelId:guid}/rooms")]
    [HttpPost("/api/v1/campus/hostels/{hostelId:guid}/rooms")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateHostelRoomAsync([FromRoute] Guid hostelId, [FromBody] CreateHostelRoomRequest req, CancellationToken ct)
        => (await opsService.CreateHostelRoomAsync(hostelId, req, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/hostels/allocations")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListHostelAllocationsAsync([FromQuery] bool activeOnly = true, CancellationToken ct = default)
        => (await opsService.ListHostelAllocationsAsync(activeOnly, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hostels/allocations")]
    [HttpPost("/api/v1/campus/hostels/allocations")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> AllocateBedAsync([FromBody] AllocateHostelBedRequest req, CancellationToken ct)
        => (await opsService.AllocateBedAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/hostels/allocations/{allocationId:guid}/vacate")]
    [HttpPost("/api/v1/campus/hostels/allocations/{allocationId:guid}/vacate")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> VacateBedAsync([FromRoute] Guid allocationId, [FromBody] VacateHostelBedRequest? req, CancellationToken ct)
        => (await opsService.VacateBedAsync(allocationId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/mess")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListMessFacilitiesAsync(CancellationToken ct)
        => (await opsService.ListMessFacilitiesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/mess/facilities")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateMessFacilityAsync([FromBody] CreateMessFacilityRequest req, CancellationToken ct)
        => (await opsService.CreateMessFacilityAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/mess/plans")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateMessMealPlanAsync([FromBody] CreateMessMealPlanRequest req, CancellationToken ct)
        => (await opsService.CreateMessMealPlanAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/mess/subscriptions")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateMessSubscriptionAsync([FromBody] CreateMessSubscriptionRequest req, CancellationToken ct)
        => (await opsService.CreateMessSubscriptionAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/mess/attendance")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> RecordMessAttendanceAsync([FromBody] RecordMessAttendanceRequest req, CancellationToken ct)
        => (await opsService.RecordMessAttendanceAsync(req, ct)).ToHttpResult(HttpContext);

    // ─── INVENTORY, ASSETS & MAINTENANCE (service.campus.operations) ────────
    [HttpGet("/api/v1/inventory/items")]
    [HttpGet("/api/v1/campus/assets")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListAssetsAsync([FromQuery] bool lowStockOnly = false, CancellationToken ct = default)
        => (await opsService.ListAssetsAsync(lowStockOnly, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/inventory/items")]
    [HttpPost("/api/v1/campus/assets")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateAssetAsync([FromBody] CreateAssetRequest req, CancellationToken ct)
        => (await opsService.CreateAssetAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/inventory/items/{assetId:guid}/transactions")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListInventoryTransactionsAsync([FromRoute] Guid assetId, CancellationToken ct)
        => (await opsService.ListInventoryTransactionsAsync(assetId, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/inventory/items/{assetId:guid}/transactions")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> RecordInventoryTransactionAsync([FromRoute] Guid assetId, [FromBody] RecordInventoryTransactionRequest req, CancellationToken ct)
        => (await opsService.RecordInventoryTransactionAsync(assetId, req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/campus/maintenance")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListMaintenanceAsync(CancellationToken ct)
        => (await opsService.ListMaintenanceAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/campus/maintenance")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CreateMaintenanceAsync([FromBody] CreateMaintenanceRequest req, CancellationToken ct)
        => (await opsService.CreateMaintenanceAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPatch("/api/v1/campus/maintenance/{ticketId:guid}/status")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> UpdateMaintenanceStatusAsync([FromRoute] Guid ticketId, [FromBody] UpdateMaintenanceStatusRequest req, CancellationToken ct)
        => (await opsService.UpdateMaintenanceStatusAsync(ticketId, req, ct)).ToHttpResult(HttpContext);

    // ─── VISITORS & SAFEGUARDED GATE PASSES (service.campus.operations) ────
    [HttpGet("/api/v1/visitors")]
    [HttpGet("/api/v1/campus/visitors")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListVisitorsAsync([FromQuery] bool activeOnly = false, CancellationToken ct = default)
        => (await opsService.ListVisitorsAsync(activeOnly, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/visitors/check-in")]
    [HttpPost("/api/v1/campus/visitors/check-in")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CheckInVisitorAsync([FromBody] CheckInVisitorRequest req, CancellationToken ct)
        => (await opsService.CheckInVisitorAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/visitors/verify-qr")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> VerifyVisitorQrTokenAsync([FromBody] VerifyVisitorQrRequest req, CancellationToken ct)
        => (await opsService.VerifyVisitorQrTokenAsync(req, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/visitors/{visitorId:guid}/check-out")]
    [HttpPost("/api/v1/campus/visitors/{visitorId:guid}/check-out")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> CheckOutVisitorAsync([FromRoute] Guid visitorId, CancellationToken ct)
        => (await opsService.CheckOutVisitorAsync(visitorId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpGet("/api/v1/campus/gate-passes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ListGatePassesAsync(CancellationToken ct)
        => (await opsService.ListGatePassesAsync(ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/campus/gate-passes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> RequestGatePassAsync([FromBody] RequestGatePassRequest req, CancellationToken ct)
        => (await opsService.RequestGatePassAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/campus/gate-passes/{passId:guid}/approve")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> ApproveGatePassAsync([FromRoute] Guid passId, CancellationToken ct)
        => (await opsService.ApproveGatePassAsync(passId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/campus/gate-passes/{passId:guid}/reject")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> RejectGatePassAsync([FromRoute] Guid passId, [FromBody] RejectGatePassRequest? req, CancellationToken ct)
        => (await opsService.RejectGatePassAsync(passId, req?.Reason, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);

    [HttpPost("/api/v1/campus/gate-passes/{passId:guid}/redeem")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]
    public async Task<IResult> RedeemGatePassAsync([FromRoute] Guid passId, CancellationToken ct)
        => (await opsService.RedeemGatePassAsync(passId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);
}
