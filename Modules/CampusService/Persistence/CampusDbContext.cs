using EduCore.BuildingBlocks.Domain.Abstractions;
using EduCore.BuildingBlocks.Infrastructure.Persistence;
using EduCore.Modules.Campus.Domain;
using Microsoft.EntityFrameworkCore;

namespace EduCore.Modules.Campus.Persistence;

public sealed class CampusDbContext(
    DbContextOptions<CampusDbContext> options,
    IClock clock,
    ICurrentActor currentActor) : EduCoreDbContextBase(options, clock, currentActor)
{
    public DbSet<LibraryItem> LibraryItems => Set<LibraryItem>();
    public DbSet<LibraryCopy> LibraryCopies => Set<LibraryCopy>();
    public DbSet<LibraryLoan> LibraryLoans => Set<LibraryLoan>();
    public DbSet<LibraryInventoryAudit> LibraryInventoryAudits => Set<LibraryInventoryAudit>();
    public DbSet<TransportVehicle> TransportVehicles => Set<TransportVehicle>();
    public DbSet<TransportRoute> TransportRoutes => Set<TransportRoute>();
    public DbSet<TransportStop> TransportStops => Set<TransportStop>();
    public DbSet<TransportAssignment> TransportAssignments => Set<TransportAssignment>();
    public DbSet<Hostel> Hostels => Set<Hostel>();
    public DbSet<HostelRoom> HostelRooms => Set<HostelRoom>();
    public DbSet<HostelBed> HostelBeds => Set<HostelBed>();
    public DbSet<HostelAllocation> HostelAllocations => Set<HostelAllocation>();
    public DbSet<InventoryAsset> InventoryAssets => Set<InventoryAsset>();
    public DbSet<MaintenanceTicket> MaintenanceTickets => Set<MaintenanceTicket>();
    public DbSet<VisitorLog> VisitorLogs => Set<VisitorLog>();
    public DbSet<GatePass> GatePasses => Set<GatePass>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LibraryItem>(b =>
        {
            b.ToTable("library_items"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_library_items_tenant_id");
            b.Property(x => x.Isbn).HasMaxLength(32);
            b.Property(x => x.Title).HasMaxLength(200).IsRequired();
            b.Property(x => x.Author).HasMaxLength(160).IsRequired();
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
            b.Property(x => x.DriverName).HasMaxLength(160).IsRequired();
            b.Property(x => x.DriverPhone).HasMaxLength(32).IsRequired();
            b.Property(x => x.GpsDeviceId).HasMaxLength(64);
            b.HasIndex(x => new { x.TenantId, x.RegistrationNumber }).IsUnique();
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
            b.HasOne<HostelBed>().WithMany().HasPrincipalKey(x => new { x.TenantId, x.Id }).HasForeignKey(x => new { x.TenantId, x.HostelBedId }).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InventoryAsset>(b =>
        {
            b.ToTable("inventory_assets"); b.HasKey(x => x.Id);
            b.HasAlternateKey(x => new { x.TenantId, x.Id }).HasName("ak_inventory_assets_tenant_id");
            b.Property(x => x.AssetCode).HasMaxLength(40).IsRequired();
            b.Property(x => x.Name).HasMaxLength(160).IsRequired();
            b.Property(x => x.Category).HasMaxLength(80).IsRequired();
            b.Property(x => x.Location).HasMaxLength(160);
            b.HasIndex(x => new { x.TenantId, x.AssetCode }).IsUnique();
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
            b.Property(x => x.VisitorName).HasMaxLength(160).IsRequired();
            b.Property(x => x.Phone).HasMaxLength(32).IsRequired();
            b.Property(x => x.Purpose).HasMaxLength(300).IsRequired();
            b.HasIndex(x => new { x.TenantId, x.CheckedInAtUtc });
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
