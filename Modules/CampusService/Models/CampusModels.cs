using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Campus.Contracts;
using EduCore.Modules.Campus.Domain;
using EduCore.Modules.Campus.Persistence;

namespace EduCore.Modules.Campus.Models;

public sealed record CreateLibraryItemRequest(string? Isbn, string Title, string Author, string Category, decimal DailyFineRate, IReadOnlyList<string> Barcodes);

public sealed record IssueLoanRequest(Guid LibraryCopyId, Guid BorrowerUserId, int LoanDays);

public sealed record RecordLibraryAuditRequest(DateOnly AuditDate, int TotalExpected, int TotalScanned, string? Notes);

public sealed record CreateVehicleRequest(Guid BranchId, string RegistrationNumber, int Capacity, string DriverName, string DriverPhone, string? GpsDeviceId);

public sealed record TransportStopInput(string StopName, int SortOrder, TimeOnly PickupTime);

public sealed record CreateRouteRequest(string Code, string Name, Guid? VehicleId, decimal MonthlyFee, IReadOnlyList<TransportStopInput> Stops);

public sealed record AssignTransportRequest(Guid StudentId, Guid TransportRouteId, Guid TransportStopId);

public sealed record CreateHostelRequest(Guid BranchId, string Code, string Name, string GenderPolicy, decimal MonthlyFee);

public sealed record CreateHostelRoomRequest(string RoomNumber, IReadOnlyList<string> BedLabels);

public sealed record AllocateHostelBedRequest(Guid StudentId, Guid HostelBedId, string MessPlan, decimal MonthlyMessFee);

public sealed record CreateAssetRequest(Guid BranchId, string AssetCode, string Name, string Category, int QuantityOnHand, decimal UnitCost, string? Location);

public sealed record CreateMaintenanceRequest(Guid? InventoryAssetId, string FacilityName, string IssueSummary, string Priority, decimal EstimatedCost);

public sealed record CheckInVisitorRequest(Guid BranchId, string VisitorName, string Phone, string Purpose, Guid? HostUserId);

public sealed record RequestGatePassRequest(Guid BranchId, Guid StudentId, string AuthorizedPickupName, string Reason);
