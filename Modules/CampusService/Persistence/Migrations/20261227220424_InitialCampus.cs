#pragma warning disable CA1861
using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduCare.Modules.Campus.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCampus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "gate_passes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    authorized_pickup_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    pass_code = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    approved_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    used_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gate_passes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "hostels",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    gender_policy = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monthly_fee = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hostels", x => x.id);
                    table.UniqueConstraint("ak_hostels_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "inventory_assets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asset_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    quantity_on_hand = table.Column<int>(type: "integer", nullable: false),
                    unit_cost = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    location = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inventory_assets", x => x.id);
                    table.UniqueConstraint("ak_inventory_assets_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "library_inventory_audits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    audit_date = table.Column<DateOnly>(type: "date", nullable: false),
                    total_expected = table.Column<int>(type: "integer", nullable: false),
                    total_scanned = table.Column<int>(type: "integer", nullable: false),
                    missing_count = table.Column<int>(type: "integer", nullable: false),
                    conducted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    notes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_library_inventory_audits", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "library_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    isbn = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    author = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    daily_fine_rate = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_library_items", x => x.id);
                    table.UniqueConstraint("ak_library_items_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "maintenance_tickets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inventory_asset_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    issue_summary = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    priority = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    estimated_cost = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    reported_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_maintenance_tickets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "transport_routes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: true),
                    monthly_fee = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transport_routes", x => x.id);
                    table.UniqueConstraint("ak_transport_routes_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "transport_vehicles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registration_number = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    driver_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    driver_phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    gps_device_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transport_vehicles", x => x.id);
                    table.UniqueConstraint("ak_transport_vehicles_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "visitor_logs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    visitor_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    phone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    purpose = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    host_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    checked_in_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    checked_out_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_visitor_logs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "hostel_rooms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hostel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    room_number = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    total_beds = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hostel_rooms", x => x.id);
                    table.UniqueConstraint("ak_hostel_rooms_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_hostel_rooms_hostels_tenant_id_hostel_id",
                        columns: x => new { x.tenant_id, x.hostel_id },
                        principalTable: "hostels",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "library_copies",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    library_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    barcode = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_library_copies", x => x.id);
                    table.UniqueConstraint("ak_library_copies_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_library_copies_library_items_tenant_id_library_item_id",
                        columns: x => new { x.tenant_id, x.library_item_id },
                        principalTable: "library_items",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transport_stops",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transport_route_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stop_name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    pickup_time = table.Column<TimeOnly>(type: "time without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transport_stops", x => x.id);
                    table.UniqueConstraint("ak_transport_stops_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_transport_stops_transport_routes_tenant_id_transport_route_",
                        columns: x => new { x.tenant_id, x.transport_route_id },
                        principalTable: "transport_routes",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "hostel_beds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hostel_room_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bed_label = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hostel_beds", x => x.id);
                    table.UniqueConstraint("ak_hostel_beds_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_hostel_beds_hostel_rooms_tenant_id_hostel_room_id",
                        columns: x => new { x.tenant_id, x.hostel_room_id },
                        principalTable: "hostel_rooms",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "library_loans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    library_copy_id = table.Column<Guid>(type: "uuid", nullable: false),
                    borrower_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    issued_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    due_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    returned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    renewal_count = table.Column<int>(type: "integer", nullable: false),
                    fine_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    fine_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_library_loans", x => x.id);
                    table.ForeignKey(
                        name: "fk_library_loans_library_copies_tenant_id_library_copy_id",
                        columns: x => new { x.tenant_id, x.library_copy_id },
                        principalTable: "library_copies",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transport_assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transport_route_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transport_stop_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    assigned_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_transport_assignments", x => x.id);
                    table.ForeignKey(
                        name: "fk_transport_assignments_transport_routes_tenant_id_transport_",
                        columns: x => new { x.tenant_id, x.transport_route_id },
                        principalTable: "transport_routes",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_transport_assignments_transport_stops_tenant_id_transport_s",
                        columns: x => new { x.tenant_id, x.transport_stop_id },
                        principalTable: "transport_stops",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "hostel_allocations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    hostel_bed_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mess_plan = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    monthly_mess_fee = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    allocated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    vacated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_hostel_allocations", x => x.id);
                    table.ForeignKey(
                        name: "fk_hostel_allocations_hostel_beds_tenant_id_hostel_bed_id",
                        columns: x => new { x.tenant_id, x.hostel_bed_id },
                        principalTable: "hostel_beds",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_gate_passes_tenant_id_pass_code",
                table: "gate_passes",
                columns: new[] { "tenant_id", "pass_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_hostel_allocations_tenant_id_hostel_bed_id",
                table: "hostel_allocations",
                columns: new[] { "tenant_id", "hostel_bed_id" });

            migrationBuilder.CreateIndex(
                name: "ix_hostel_beds_tenant_id_hostel_room_id_bed_label",
                table: "hostel_beds",
                columns: new[] { "tenant_id", "hostel_room_id", "bed_label" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_hostel_rooms_tenant_id_hostel_id_room_number",
                table: "hostel_rooms",
                columns: new[] { "tenant_id", "hostel_id", "room_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_hostels_tenant_id_code",
                table: "hostels",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_inventory_assets_tenant_id_asset_code",
                table: "inventory_assets",
                columns: new[] { "tenant_id", "asset_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_library_copies_tenant_id_barcode",
                table: "library_copies",
                columns: new[] { "tenant_id", "barcode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_library_copies_tenant_id_library_item_id",
                table: "library_copies",
                columns: new[] { "tenant_id", "library_item_id" });

            migrationBuilder.CreateIndex(
                name: "ix_library_loans_tenant_id_library_copy_id",
                table: "library_loans",
                columns: new[] { "tenant_id", "library_copy_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transport_assignments_tenant_id_transport_route_id",
                table: "transport_assignments",
                columns: new[] { "tenant_id", "transport_route_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transport_assignments_tenant_id_transport_stop_id",
                table: "transport_assignments",
                columns: new[] { "tenant_id", "transport_stop_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transport_routes_tenant_id_code",
                table: "transport_routes",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_transport_stops_tenant_id_transport_route_id",
                table: "transport_stops",
                columns: new[] { "tenant_id", "transport_route_id" });

            migrationBuilder.CreateIndex(
                name: "ix_transport_vehicles_tenant_id_registration_number",
                table: "transport_vehicles",
                columns: new[] { "tenant_id", "registration_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_visitor_logs_tenant_id_checked_in_at_utc",
                table: "visitor_logs",
                columns: new[] { "tenant_id", "checked_in_at_utc" });

            // SEC-TEN-002: Enable and FORCE PostgreSQL RLS on all 16 Campus tables
            string[] tenantTables =
            [
                "gate_passes",
                "hostels",
                "hostel_allocations",
                "hostel_beds",
                "hostel_rooms",
                "inventory_assets",
                "library_copies",
                "library_inventory_audits",
                "library_items",
                "library_loans",
                "maintenance_tickets",
                "transport_assignments",
                "transport_routes",
                "transport_stops",
                "transport_vehicles",
                "visitor_logs"
            ];

            foreach (string table in tenantTables)
            {
                migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls(table));
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            string[] allTables =
            [
                "gate_passes",
                "hostels",
                "hostel_allocations",
                "hostel_beds",
                "hostel_rooms",
                "inventory_assets",
                "library_copies",
                "library_inventory_audits",
                "library_items",
                "library_loans",
                "maintenance_tickets",
                "transport_assignments",
                "transport_routes",
                "transport_stops",
                "transport_vehicles",
                "visitor_logs"
            ];

            foreach (string table in allTables)
            {
                migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls(table));
            }

            migrationBuilder.DropTable(
                name: "gate_passes");

            migrationBuilder.DropTable(
                name: "hostel_allocations");

            migrationBuilder.DropTable(
                name: "inventory_assets");

            migrationBuilder.DropTable(
                name: "library_inventory_audits");

            migrationBuilder.DropTable(
                name: "library_loans");

            migrationBuilder.DropTable(
                name: "maintenance_tickets");

            migrationBuilder.DropTable(
                name: "transport_assignments");

            migrationBuilder.DropTable(
                name: "transport_vehicles");

            migrationBuilder.DropTable(
                name: "visitor_logs");

            migrationBuilder.DropTable(
                name: "hostel_beds");

            migrationBuilder.DropTable(
                name: "library_copies");

            migrationBuilder.DropTable(
                name: "transport_stops");

            migrationBuilder.DropTable(
                name: "hostel_rooms");

            migrationBuilder.DropTable(
                name: "library_items");

            migrationBuilder.DropTable(
                name: "transport_routes");

            migrationBuilder.DropTable(
                name: "hostels");
        }
    }
}
