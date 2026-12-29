using EduCore.BuildingBlocks.Domain.Exceptions;
using EduCore.Modules.Campus.Contracts;

namespace EduCore.Modules.Campus.Domain;

// --- Library (FR-CAMP-001) ---
public sealed class LibraryItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string? Isbn { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public decimal DailyFineRate { get; set; } = 5m;
    public ICollection<LibraryCopy> Copies { get; init; } = [];
}

public sealed class LibraryCopy
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LibraryItemId { get; set; }
    public string Barcode { get; set; } = string.Empty;
    public CopyStatus Status { get; set; } = CopyStatus.Available;
}

public sealed class LibraryLoan
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid LibraryCopyId { get; set; }
    public Guid BorrowerUserId { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset DueAtUtc { get; set; }
    public DateTimeOffset? ReturnedAtUtc { get; set; }
    public int RenewalCount { get; set; }
    public decimal FineAmount { get; set; }
    public string FineStatus { get; set; } = "None"; // None, Assessed, Settled
}

public sealed class LibraryInventoryAudit
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public DateOnly AuditDate { get; set; }
    public int TotalExpected { get; set; }
    public int TotalScanned { get; set; }
    public int MissingCount { get; set; }
    public Guid ConductedByUserId { get; set; }
    public string? Notes { get; set; }
}

// --- Transport & GPS (FR-CAMP-002) ---
public sealed class TransportVehicle
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string RegistrationNumber { get; set; } = string.Empty;
    public int Capacity { get; set; } = 30;
    public string DriverName { get; set; } = string.Empty;
    public string DriverPhone { get; set; } = string.Empty;
    public string? GpsDeviceId { get; set; }
    public bool IsActive { get; set; } = true;
}

public sealed class TransportRoute
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? VehicleId { get; set; }
    public decimal MonthlyFee { get; set; }
    public ICollection<TransportStop> Stops { get; init; } = [];
}

public sealed class TransportStop
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid TransportRouteId { get; set; }
    public string StopName { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public TimeOnly PickupTime { get; set; }
}

public sealed class TransportAssignment
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public Guid TransportRouteId { get; set; }
    public Guid TransportStopId { get; set; }
    public string Status { get; set; } = "Active";
    public DateTimeOffset AssignedAtUtc { get; set; }
}

// --- Hostels, Rooms, Beds & Mess (FR-CAMP-003) ---
public sealed class Hostel
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string GenderPolicy { get; set; } = "CoEd"; // Boys, Girls, CoEd
    public decimal MonthlyFee { get; set; }
    public ICollection<HostelRoom> Rooms { get; init; } = [];
}

public sealed class HostelRoom
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid HostelId { get; set; }
    public string RoomNumber { get; set; } = string.Empty;
    public int TotalBeds { get; set; } = 4;
    public ICollection<HostelBed> Beds { get; init; } = [];
}

public sealed class HostelBed
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid HostelRoomId { get; set; }
    public string BedLabel { get; set; } = string.Empty;
    public BedStatus Status { get; set; } = BedStatus.Available;
}

public sealed class HostelAllocation
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid StudentId { get; set; }
    public Guid HostelBedId { get; set; }
    public string MessPlan { get; set; } = "Standard"; // None, Standard, Special
    public decimal MonthlyMessFee { get; set; }
    public DateTimeOffset AllocatedAtUtc { get; set; }
    public DateTimeOffset? VacatedAtUtc { get; set; }
}

// --- Inventory, Assets, Maintenance, Visitors & Gate Passes (FR-CAMP-004, SEC-CHILD-002) ---
public sealed class InventoryAsset
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string AssetCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = "General";
    public int QuantityOnHand { get; set; }
    public decimal UnitCost { get; set; }
    public string? Location { get; set; }
}

public sealed class MaintenanceTicket
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid? InventoryAssetId { get; set; }
    public string FacilityName { get; set; } = string.Empty;
    public string IssueSummary { get; set; } = string.Empty;
    public string Priority { get; set; } = "Medium";
    public string Status { get; set; } = "Open"; // Open, InProgress, Resolved
    public decimal EstimatedCost { get; set; }
    public Guid ReportedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class VisitorLog
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public string VisitorName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Purpose { get; set; } = string.Empty;
    public Guid? HostUserId { get; set; }
    public DateTimeOffset CheckedInAtUtc { get; set; }
    public DateTimeOffset? CheckedOutAtUtc { get; set; }
}

public sealed class GatePass
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid TenantId { get; set; }
    public Guid BranchId { get; set; }
    public Guid StudentId { get; set; }
    public Guid RequestedByUserId { get; set; }
    public string AuthorizedPickupName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string PassCode { get; set; } = string.Empty;
    public GatePassStatus Status { get; set; } = GatePassStatus.Pending;
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset IssuedAtUtc { get; set; }
    public DateTimeOffset? UsedAtUtc { get; set; }
}

// --- Pure Domain Engines (Zero IO, Unit-Tested) ---
public static class LibraryFineCalculator
{
    public const int MaxRenewals = 2;

    public static decimal CalculateOverdueFine(DateTimeOffset dueAtUtc, DateTimeOffset returnedAtUtc, decimal dailyFineRate)
    {
        if (dailyFineRate < 0m)
        {
            throw new DomainException("INVALID_FINE_RATE", "Daily fine rate cannot be negative.");
        }

        if (returnedAtUtc <= dueAtUtc)
        {
            return 0m;
        }

        int overdueDays = (int)Math.Ceiling((returnedAtUtc - dueAtUtc).TotalDays);
        return decimal.Round(overdueDays * dailyFineRate, 4);
    }

    public static void EnsureCanRenew(int currentRenewals, DateTimeOffset? returnedAtUtc)
    {
        if (returnedAtUtc.HasValue)
        {
            throw new DomainException("LOAN_CLOSED", "Cannot renew a book copy that has already been returned.");
        }

        if (currentRenewals >= MaxRenewals)
        {
            throw new DomainException("RENEWAL_LIMIT_REACHED", $"Maximum renewal limit of {MaxRenewals} reached.");
        }
    }
}

public static class CampusSafetyRules
{
    public static void EnsureGatePassCanBeUsed(GatePassStatus status)
    {
        if (status != GatePassStatus.Approved)
        {
            throw new DomainException("GATE_PASS_NOT_APPROVED", "Only an approved, unused gate pass may be redeemed for student exit (SEC-CHILD-002).");
        }
    }
}
