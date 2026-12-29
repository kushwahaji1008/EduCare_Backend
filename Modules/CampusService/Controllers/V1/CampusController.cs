using EduCore.BuildingBlocks.Abstractions.Entitlements;
using EduCore.BuildingBlocks.Security;

using EduCore.Modules.Campus.Models;

using EduCore.Modules.Campus.Services;

using Microsoft.AspNetCore.Http;

using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;



namespace EduCore.Modules.Campus.Controllers.V1;



[ApiController]

[Route("")]

public sealed class CampusController([FromServices] CampusAppService service) : ControllerBase

{

    [HttpGet("/api/v1/campus/library/items")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]

    public async Task<IResult> ListLibraryItemsAsync(CancellationToken ct)

        => (await service.ListLibraryItemsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/library/items")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]

    public async Task<IResult> CreateLibraryItemAsync([FromBody] CreateLibraryItemRequest req, CancellationToken ct)

        => (await service.CreateLibraryItemAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/library/loans")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]

    public async Task<IResult> IssueLoanAsync([FromBody] IssueLoanRequest req, CancellationToken ct)

        => (await service.IssueLoanAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/library/loans/{loanId:guid}/renew")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]

    public async Task<IResult> RenewLoanAsync([FromRoute] Guid loanId, CancellationToken ct)

        => (await service.RenewLoanAsync(loanId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/library/loans/{loanId:guid}/return")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]

    public async Task<IResult> ReturnLoanAsync([FromRoute] Guid loanId, CancellationToken ct)

        => (await service.ReturnLoanAsync(loanId, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/library/audits")]
    [RequireEntitlement(EntitlementKeys.CampusLibrary)]

    public async Task<IResult> RecordLibraryAuditAsync([FromBody] RecordLibraryAuditRequest req, CancellationToken ct)

        => (await service.RecordLibraryAuditAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/transport/vehicles")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListVehiclesAsync(CancellationToken ct)

        => (await service.ListVehiclesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/transport/vehicles")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CreateVehicleAsync([FromBody] CreateVehicleRequest req, CancellationToken ct)

        => (await service.CreateVehicleAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/transport/vehicles/{vehicleId:guid}/location")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> GetVehicleLocationAsync([FromRoute] Guid vehicleId, CancellationToken ct)

        => (await service.GetVehicleLocationAsync(vehicleId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/transport/routes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListRoutesAsync(CancellationToken ct)

        => (await service.ListRoutesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/transport/routes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CreateRouteAsync([FromBody] CreateRouteRequest req, CancellationToken ct)

        => (await service.CreateRouteAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/transport/assignments")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> AssignTransportAsync([FromBody] AssignTransportRequest req, CancellationToken ct)

        => (await service.AssignTransportAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/hostels")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListHostelsAsync(CancellationToken ct)

        => (await service.ListHostelsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/hostels")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CreateHostelAsync([FromBody] CreateHostelRequest req, CancellationToken ct)

        => (await service.CreateHostelAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/hostels/{hostelId:guid}/rooms")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CreateHostelRoomAsync([FromRoute] Guid hostelId, [FromBody] CreateHostelRoomRequest req, CancellationToken ct)

        => (await service.CreateHostelRoomAsync(hostelId, req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/hostels/allocations")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> AllocateBedAsync([FromBody] AllocateHostelBedRequest req, CancellationToken ct)

        => (await service.AllocateBedAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/hostels/allocations/{allocationId:guid}/vacate")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> VacateBedAsync([FromRoute] Guid allocationId, CancellationToken ct)

        => (await service.VacateBedAsync(allocationId, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/assets")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListAssetsAsync(CancellationToken ct)

        => (await service.ListAssetsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/assets")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CreateAssetAsync([FromBody] CreateAssetRequest req, CancellationToken ct)

        => (await service.CreateAssetAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/maintenance")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListMaintenanceAsync(CancellationToken ct)

        => (await service.ListMaintenanceAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/maintenance")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CreateMaintenanceAsync([FromBody] CreateMaintenanceRequest req, CancellationToken ct)

        => (await service.CreateMaintenanceAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/visitors")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListVisitorsAsync(CancellationToken ct)

        => (await service.ListVisitorsAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/visitors/check-in")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CheckInVisitorAsync([FromBody] CheckInVisitorRequest req, CancellationToken ct)

        => (await service.CheckInVisitorAsync(req, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/visitors/{visitorId:guid}/check-out")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> CheckOutVisitorAsync([FromRoute] Guid visitorId, CancellationToken ct)

        => (await service.CheckOutVisitorAsync(visitorId, ct)).ToHttpResult(HttpContext);



    [HttpGet("/api/v1/campus/gate-passes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ListGatePassesAsync(CancellationToken ct)

        => (await service.ListGatePassesAsync(ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/gate-passes")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> RequestGatePassAsync([FromBody] RequestGatePassRequest req, CancellationToken ct)

        => (await service.RequestGatePassAsync(req, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/gate-passes/{passId:guid}/approve")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> ApproveGatePassAsync([FromRoute] Guid passId, CancellationToken ct)

        => (await service.ApproveGatePassAsync(passId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



    [HttpPost("/api/v1/campus/gate-passes/{passId:guid}/redeem")]
    [RequireEntitlement(EntitlementKeys.CampusOperations)]

    public async Task<IResult> RedeemGatePassAsync([FromRoute] Guid passId, CancellationToken ct)

        => (await service.RedeemGatePassAsync(passId, HttpContext.TraceIdentifier, ct)).ToHttpResult(HttpContext);



}

