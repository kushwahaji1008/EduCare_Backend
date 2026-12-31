namespace EduCare.Modules.Campus.Models;

public sealed record LibraryPolicyRequest(int StandardLoanDays, int MaxRenewals, int MaxBooksPerStudent, int MaxBooksPerEmployee, decimal DailyFineRate, decimal MaxFineAmount, int GracePeriodDays);
public sealed record CreateLibraryItemRequest(string? Isbn, string Title, string Author, string Category, decimal DailyFineRate, IReadOnlyList<string> Barcodes, Guid? BranchId = null, string? Publisher = null, string? Edition = null, string? RackLocation = null);
public sealed record UpdateLibraryItemRequest(string? Isbn, string Title, string Author, string Category, decimal DailyFineRate, string? Publisher = null, string? Edition = null, string? RackLocation = null, bool IsArchived = false);
public sealed record AddLibraryCopiesRequest(IReadOnlyList<string> Barcodes);
public sealed record IssueLoanRequest(Guid LibraryCopyId, Guid BorrowerUserId, int? LoanDays = null, string BorrowerType = "Student", Guid? BorrowerEntityId = null);
public sealed record RecordLibraryAuditRequest(DateOnly AuditDate, int TotalExpected, int TotalScanned, string? Notes);

public sealed record CreateVehicleRequest(Guid BranchId, string RegistrationNumber, int Capacity, string DriverName, string DriverPhone, string? GpsDeviceId, string VehicleType = "Bus", Guid? DriverEmployeeId = null);
public sealed record UpdateVehicleRequest(int Capacity, string DriverName, string DriverPhone, string? GpsDeviceId, string VehicleType, Guid? DriverEmployeeId, bool IsActive);
public sealed record RegisterGpsDeviceRequest(string DeviceId);
public sealed record IngestGpsPingRequest(string DeviceId, string DeviceKey, decimal Latitude, decimal Longitude, decimal SpeedKph, decimal HeadingDegrees, decimal AccuracyMeters, DateTimeOffset RecordedAtUtc, string? TenantSlug = null);

public sealed record TransportStopInput(string StopName, int SortOrder, TimeOnly PickupTime, TimeOnly? DropTime = null, decimal? Latitude = null, decimal? Longitude = null);
public sealed record CreateRouteRequest(string Code, string Name, Guid? VehicleId, decimal MonthlyFee, IReadOnlyList<TransportStopInput> Stops, Guid? BranchId = null);
public sealed record UpdateRouteRequest(string Name, Guid? VehicleId, decimal MonthlyFee, bool IsActive);
public sealed record AssignTransportRequest(Guid StudentId, Guid TransportRouteId, Guid TransportStopId, DateOnly? EffectiveFrom = null, DateOnly? EffectiveTo = null);

public sealed record CreateHostelRequest(Guid BranchId, string Code, string Name, string GenderPolicy, decimal MonthlyFee, Guid? WardenEmployeeId = null);
public sealed record CreateHostelRoomRequest(string RoomNumber, IReadOnlyList<string> BedLabels, int Floor = 0, string RoomType = "Dormitory", decimal? MonthlyFee = null);
public sealed record AllocateHostelBedRequest(Guid StudentId, Guid HostelBedId, string MessPlan, decimal MonthlyMessFee, DateOnly? CheckInDate = null);
public sealed record VacateHostelBedRequest(string? Reason = null, DateOnly? CheckOutDate = null);

public sealed record CreateMessFacilityRequest(Guid BranchId, string Name, int Capacity = 100);
public sealed record CreateMessMealPlanRequest(Guid MessFacilityId, string Name, bool IncludesBreakfast, bool IncludesLunch, bool IncludesDinner, decimal MonthlyFee);
public sealed record CreateMessSubscriptionRequest(Guid StudentId, Guid MessMealPlanId, DateOnly StartDate, DateOnly? EndDate = null);
public sealed record RecordMessAttendanceRequest(Guid MessSubscriptionId, DateOnly MealDate, string MealType);

public sealed record CreateAssetRequest(Guid BranchId, string AssetCode, string Name, string Category, int QuantityOnHand, decimal UnitCost, string? Location, string Unit = "pcs", int ReorderLevel = 5, bool IsFixedAsset = false, string? AssignedTo = null);
public sealed record RecordInventoryTransactionRequest(string TransactionType, int Quantity, string ReferenceNote);
public sealed record CreateMaintenanceRequest(Guid? InventoryAssetId, string FacilityName, string IssueSummary, string Priority, decimal EstimatedCost);
public sealed record UpdateMaintenanceStatusRequest(string Status);

public sealed record CheckInVisitorRequest(Guid BranchId, string VisitorName, string Phone, string Purpose, Guid? HostUserId, string? IdProofType = null, Guid? HostEmployeeId = null);
public sealed record VerifyVisitorQrRequest(string Token);
public sealed record RequestGatePassRequest(Guid BranchId, Guid StudentId, string AuthorizedPickupName, string Reason);
public sealed record RejectGatePassRequest(string? Reason = null);
