using EduCare.BuildingBlocks.Domain.Abstractions;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using EduCare.Modules.Campus.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCare.Modules.Campus.Persistence;

public sealed class CampusDbContext(
    DbContextOptions<CampusDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCareDbContextBase(options, clock, currentActor)
{
    public DbSet<LibraryPolicy> LibraryPolicies => Set<LibraryPolicy>();
    public DbSet<LibraryItem> LibraryItems => Set<LibraryItem>();
    public DbSet<LibraryCopy> LibraryCopies => Set<LibraryCopy>();
    public DbSet<LibraryLoan> LibraryLoans => Set<LibraryLoan>();
    public DbSet<LibraryInventoryAudit> LibraryInventoryAudits => Set<LibraryInventoryAudit>();
    public DbSet<TransportVehicle> TransportVehicles => Set<TransportVehicle>();
    public DbSet<GpsDeviceRegistration> GpsDeviceRegistrations => Set<GpsDeviceRegistration>();
    public DbSet<TransportRoute> TransportRoutes => Set<TransportRoute>();
    public DbSet<TransportStop> TransportStops => Set<TransportStop>();
    public DbSet<TransportAssignment> TransportAssignments => Set<TransportAssignment>();
    public DbSet<Hostel> Hostels => Set<Hostel>();
    public DbSet<HostelRoom> HostelRooms => Set<HostelRoom>();
    public DbSet<HostelBed> HostelBeds => Set<HostelBed>();
    public DbSet<HostelAllocation> HostelAllocations => Set<HostelAllocation>();
    public DbSet<MessFacility> MessFacilities => Set<MessFacility>();
    public DbSet<MessMealPlan> MessMealPlans => Set<MessMealPlan>();
    public DbSet<MessSubscription> MessSubscriptions => Set<MessSubscription>();
    public DbSet<MessAttendance> MessAttendances => Set<MessAttendance>();
    public DbSet<InventoryAsset> InventoryAssets => Set<InventoryAsset>();
    public DbSet<InventoryTransaction> InventoryTransactions => Set<InventoryTransaction>();
    public DbSet<MaintenanceTicket> MaintenanceTickets => Set<MaintenanceTicket>();
    public DbSet<VisitorLog> VisitorLogs => Set<VisitorLog>();
    public DbSet<GatePass> GatePasses => Set<GatePass>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LibraryPolicy>(b =>
        {
            b.ToTable("library_policies");
            b.HasKey(x => x.TenantId);
        });

        modelBuilder.Entity<LibraryItem>(b =>
        {
            b.ToTable("library_items"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_library_items_tenant_id");
            b.Property(x => x.Isbn).HasMaxLength(32);
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Author).HasMaxLength(160).IsRequired();
            b.Property(x => x.Publisher).HasMaxLength(160);
            b.Property(x => x.Edition).HasMaxLength(64);
            b.Property(x => x.RackLocation).HasMaxLength(64);
            b.Property(x => x.Category).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<LibraryCopy>(b =>
        {
            b.ToTable("library_copies"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_library_copies_tenant_id");
            b.Property(x => x.Barcode).HasMaxLength(64).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Barcode }).IsUnique();
            b.HasOne<LibraryItem>().WithMany(x => x.Copies).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LibraryItemId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LibraryLoan>(b =>
        {
            b.ToTable("library_loans"); b.HasKey(x => x.Id);
            b.Property(x => x.BorrowerType).HasMaxLength(20).IsRequired();
            b.Property(x => x.FineStatus).HasMaxLength(20).IsRequired();
            b.HasOne<LibraryCopy>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.LibraryCopyId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<LibraryInventoryAudit>(b =>
        {
            b.ToTable("library_inventory_audits"); b.HasKey(x => x.Id);
            b.Property(x => x.Notes).HasMaxLength(1000);
        });

        modelBuilder.Entity<TransportVehicle>(b =>
        {
            b.ToTable("transport_vehicles"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_transport_vehicles_tenant_id");
            b.Property(x => x.RegistrationNumber).HasMaxLength(32).IsRequired();
            b.Property(x => x.VehicleType).HasMaxLength(16).IsRequired();
            b.Property(x => x.DriverName).HasMaxLength(160).IsRequired();
            b.Property(x => x.DriverPhone).HasMaxLength(32).IsRequired();
            b.Property(x => x.GpsDeviceId).HasMaxLength(64);
            b.HasIndex(x => new { x.TenantId, x.RegistrationNumber }).IsUnique();
        });

        modelBuilder.Entity<GpsDeviceRegistration>(b =>
        {
            b.ToTable("gps_device_registrations"); b.HasKey(x => x.Id);
            b.Property(x => x.DeviceId).HasMaxLength(64).IsRequired();
            b.Property(x => x.DeviceKeyHash).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.DeviceId }).IsUnique();
            b.HasIndex(x => new { x.TenantId, x.VehicleId });
        });

        modelBuilder.Entity<TransportRoute>(b =>
        {
            b.ToTable("transport_routes"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_transport_routes_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<TransportStop>(b =>
        {
            b.ToTable("transport_stops"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_transport_stops_tenant_id");
            b.Property(x => x.StopName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Latitude).HasPrecision(9, 6);
            b.Property(x => x.Longitude).HasPrecision(9, 6);
            b.HasOne<TransportRoute>().WithMany(x => x.Stops).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.TransportRouteId }).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TransportAssignment>(b =>
        {
            b.ToTable("transport_assignments"); b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasMaxLength(20).IsRequired();
            b.HasOne<TransportRoute>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.TransportRouteId }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<TransportStop>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.TransportStopId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Hostel>(b =>
        {
            b.ToTable("hostels"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_hostels_tenant_id");
            b.Property(x => x.Code).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.GenderPolicy).HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.Code }).IsUnique();
        });

        modelBuilder.Entity<HostelRoom>(b =>
        {
            b.ToTable("hostel_rooms"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_hostel_rooms_tenant_id");
            b.Property(x => x.RoomNumber).HasMaxLength(24).IsRequired();
            b.Property(x => x.RoomType).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.HostelId, x.RoomNumber }).IsUnique();
            b.HasOne<Hostel>().WithMany(x => x.Rooms).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.HostelId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HostelBed>(b =>
        {
            b.ToTable("hostel_beds"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_hostel_beds_tenant_id");
            b.Property(x => x.BedLabel).HasMaxLength(24).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.HostelRoomId, x.BedLabel }).IsUnique();
            b.HasOne<HostelRoom>().WithMany(x => x.Beds).HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.HostelRoomId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HostelAllocation>(b =>
        {
            b.ToTable("hostel_allocations"); b.HasKey(x => x.Id);
            b.Property(x => x.MessPlan).HasMaxLength(24).IsRequired();
            b.Property(x => x.VacateReason).HasMaxLength(400);
            b.HasOne<HostelBed>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.HostelBedId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MessFacility>(b =>
        {
            b.ToTable("mess_facilities"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_mess_facilities_tenant_id");
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
        });

        modelBuilder.Entity<MessMealPlan>(b =>
        {
            b.ToTable("mess_meal_plans"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_mess_meal_plans_tenant_id");
            b.Property(x => x.Name).HasMaxLength(120).IsRequired();
            b.HasOne<MessFacility>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.MessFacilityId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MessSubscription>(b =>
        {
            b.ToTable("mess_subscriptions"); b.HasKey(x => x.Id);
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
            b.HasOne<MessMealPlan>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.MessMealPlanId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MessAttendance>(b =>
        {
            b.ToTable("mess_attendance"); b.HasKey(x => x.Id);
            b.Property(x => x.MealType).HasMaxLength(24).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.MessSubscriptionId, x.MealDate, x.MealType }).IsUnique();
        });

        modelBuilder.Entity<InventoryAsset>(b =>
        {
            b.ToTable("inventory_assets", t => t.HasCheckConstraint("ck_inventory_assets_qty_non_negative", "quantity_on_hand >= 0"));
            b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_inventory_assets_tenant_id");
            b.Property(x => x.AssetCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Category).HasMaxLength(80).IsRequired();
            b.Property(x => x.Unit).HasMaxLength(24).IsRequired();
            b.Property(x => x.Location).HasMaxLength(160);
            b.Property(x => x.Condition).HasMaxLength(40);
            b.Property(x => x.AssignedTo).HasMaxLength(160);
            b.Property(x => x.MaintenanceStatus).HasMaxLength(40);
            b.HasIndex(x => new { x.TenantId, x.AssetCode }).IsUnique();
        });

        modelBuilder.Entity<InventoryTransaction>(b =>
        {
            b.ToTable("inventory_transactions"); b.HasKey(x => x.Id);
            b.Property(x => x.TransactionType).HasMaxLength(24).IsRequired();
            b.Property(x => x.ReferenceNote).HasMaxLength(400).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.InventoryAssetId, x.OccurredAtUtc });
            b.HasOne<InventoryAsset>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.InventoryAssetId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<MaintenanceTicket>(b =>
        {
            b.ToTable("maintenance_tickets"); b.HasKey(x => x.Id);
            b.Property(x => x.FacilityName).HasMaxLength(160).IsRequired();
            b.Property(x => x.IssueSummary).HasMaxLength(1000).IsRequired();
            b.Property(x => x.Priority).HasMaxLength(20).IsRequired();
            b.Property(x => x.Status).HasMaxLength(24).IsRequired();
        });

        modelBuilder.Entity<VisitorLog>(b =>
        {
            b.ToTable("visitor_logs"); b.HasKey(x => x.Id);
            b.Property(x => x.PassNumber).HasMaxLength(40);
            b.Property(x => x.VisitorName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            b.Property(x => x.Purpose).HasMaxLength(300).IsRequired();
            b.Property(x => x.IdProofType).HasMaxLength(40);
            b.Property(x => x.QrTokenHash).HasMaxLength(128);
            b.HasIndex(x => new { x.TenantId, x.CheckedInAtUtc });
            b.HasIndex(x => new { x.TenantId, x.QrTokenHash });
        });

        modelBuilder.Entity<GatePass>(b =>
        {
            b.ToTable("gate_passes"); b.HasKey(x => x.Id);
            b.Property(x => x.AuthorizedPickupName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            b.Property(x => x.PassCode).HasMaxLength(32).IsRequired();
            b.Property(x => x.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.PassCode }).IsUnique();
        });

        base.OnModelCreating(modelBuilder);
    }
}
