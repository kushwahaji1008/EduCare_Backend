using System;
using EduCare.BuildingBlocks.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
#pragma warning disable CA1861

namespace EduCare.Modules.Campus.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class CampusServiceEnhancements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "host_employee_id",
                table: "visitor_logs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "id_proof_type",
                table: "visitor_logs",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "pass_number",
                table: "visitor_logs",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "qr_token_hash",
                table: "visitor_logs",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "driver_employee_id",
                table: "transport_vehicles",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "vehicle_type",
                table: "transport_vehicles",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Bus");

            migrationBuilder.AddColumn<TimeOnly>(
                name: "drop_time",
                table: "transport_stops",
                type: "time without time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "latitude",
                table: "transport_stops",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "longitude",
                table: "transport_stops",
                type: "numeric(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "transport_routes",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "transport_routes",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "effective_from",
                table: "transport_assignments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "effective_to",
                table: "transport_assignments",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "borrower_entity_id",
                table: "library_loans",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "borrower_type",
                table: "library_loans",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Student");

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                table: "library_items",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "edition",
                table: "library_items",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_archived",
                table: "library_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "publisher",
                table: "library_items",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rack_location",
                table: "library_items",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "assigned_to",
                table: "inventory_assets",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "condition",
                table: "inventory_assets",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_fixed_asset",
                table: "inventory_assets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "maintenance_status",
                table: "inventory_assets",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "purchase_date",
                table: "inventory_assets",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "reorder_level",
                table: "inventory_assets",
                type: "integer",
                nullable: false,
                defaultValue: 5);

            migrationBuilder.AddColumn<string>(
                name: "unit",
                table: "inventory_assets",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "pcs");

            migrationBuilder.AddColumn<DateOnly>(
                name: "warranty_expires_on",
                table: "inventory_assets",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_active",
                table: "hostels",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "warden_employee_id",
                table: "hostels",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "floor",
                table: "hostel_rooms",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "monthly_fee",
                table: "hostel_rooms",
                type: "numeric(19,4)",
                precision: 19,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "room_type",
                table: "hostel_rooms",
                type: "character varying(24)",
                maxLength: 24,
                nullable: false,
                defaultValue: "Dormitory");

            migrationBuilder.AddColumn<DateOnly>(
                name: "check_in_date",
                table: "hostel_allocations",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "check_out_date",
                table: "hostel_allocations",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "vacate_reason",
                table: "hostel_allocations",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "gps_device_registrations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    device_key_hash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false),
                    revoked_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true),
                    last_ping_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gps_device_registrations", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "inventory_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    inventory_asset_id = table.Column<Guid>(type: "uuid", nullable: false),
                    transaction_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    balance_after = table.Column<int>(type: "integer", nullable: false),
                    reference_note = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    performed_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_inventory_transactions", x => x.id);
                    table.ForeignKey(
                        name: "fk_inventory_transactions_inventory_assets_tenant_id_inventory",
                        columns: x => new { x.tenant_id, x.inventory_asset_id },
                        principalTable: "inventory_assets",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "library_policies",
                columns: table => new
                {
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    standard_loan_days = table.Column<int>(type: "integer", nullable: false),
                    max_renewals = table.Column<int>(type: "integer", nullable: false),
                    max_books_per_student = table.Column<int>(type: "integer", nullable: false),
                    max_books_per_employee = table.Column<int>(type: "integer", nullable: false),
                    daily_fine_rate = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    max_fine_amount = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    grace_period_days = table.Column<int>(type: "integer", nullable: false),
                    updated_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_library_policies", x => x.tenant_id);
                });

            migrationBuilder.CreateTable(
                name: "mess_attendance",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mess_subscription_id = table.Column<Guid>(type: "uuid", nullable: false),
                    meal_date = table.Column<DateOnly>(type: "date", nullable: false),
                    meal_type = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    recorded_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mess_attendance", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mess_facilities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    branch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    capacity = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mess_facilities", x => x.id);
                    table.UniqueConstraint("ak_mess_facilities_tenant_id", x => new { x.tenant_id, x.id });
                });

            migrationBuilder.CreateTable(
                name: "mess_meal_plans",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mess_facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    includes_breakfast = table.Column<bool>(type: "boolean", nullable: false),
                    includes_lunch = table.Column<bool>(type: "boolean", nullable: false),
                    includes_dinner = table.Column<bool>(type: "boolean", nullable: false),
                    monthly_fee = table.Column<decimal>(type: "numeric(19,4)", precision: 19, scale: 4, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mess_meal_plans", x => x.id);
                    table.UniqueConstraint("ak_mess_meal_plans_tenant_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_mess_meal_plans_mess_facilities_tenant_id_mess_facility_id",
                        columns: x => new { x.tenant_id, x.mess_facility_id },
                        principalTable: "mess_facilities",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "mess_subscriptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    student_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mess_meal_plan_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_date = table.Column<DateOnly>(type: "date", nullable: false),
                    end_date = table.Column<DateOnly>(type: "date", nullable: true),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    created_at_utc = table.Column<DateTimeOffset>(type: "timestamptz", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mess_subscriptions", x => x.id);
                    table.ForeignKey(
                        name: "fk_mess_subscriptions_mess_meal_plans_tenant_id_mess_meal_plan",
                        columns: x => new { x.tenant_id, x.mess_meal_plan_id },
                        principalTable: "mess_meal_plans",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_visitor_logs_tenant_id_qr_token_hash",
                table: "visitor_logs",
                columns: new[] { "tenant_id", "qr_token_hash" });

            migrationBuilder.AddCheckConstraint(
                name: "ck_inventory_assets_qty_non_negative",
                table: "inventory_assets",
                sql: "quantity_on_hand >= 0");

            migrationBuilder.CreateIndex(
                name: "ix_gps_device_registrations_tenant_id_device_id",
                table: "gps_device_registrations",
                columns: new[] { "tenant_id", "device_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_gps_device_registrations_tenant_id_vehicle_id",
                table: "gps_device_registrations",
                columns: new[] { "tenant_id", "vehicle_id" });

            migrationBuilder.CreateIndex(
                name: "ix_inventory_transactions_tenant_id_inventory_asset_id_occurre",
                table: "inventory_transactions",
                columns: new[] { "tenant_id", "inventory_asset_id", "occurred_at_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_mess_attendance_tenant_id_mess_subscription_id_meal_date_me",
                table: "mess_attendance",
                columns: new[] { "tenant_id", "mess_subscription_id", "meal_date", "meal_type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mess_meal_plans_tenant_id_mess_facility_id",
                table: "mess_meal_plans",
                columns: new[] { "tenant_id", "mess_facility_id" });

            migrationBuilder.CreateIndex(
                name: "ix_mess_subscriptions_tenant_id_mess_meal_plan_id",
                table: "mess_subscriptions",
                columns: new[] { "tenant_id", "mess_meal_plan_id" });

            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("library_policies"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("gps_device_registrations"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("mess_facilities"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("mess_meal_plans"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("mess_subscriptions"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("mess_attendance"));
            migrationBuilder.Sql(RlsMigrationSql.EnableForceTenantRls("inventory_transactions"));
            migrationBuilder.Sql(RlsMigrationSql.EnforceAppendOnlyForAppRole("inventory_transactions"));
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM pg_roles WHERE rolname = 'educare_app') THEN
                        GRANT SELECT, INSERT, UPDATE, DELETE ON public.library_policies, public.gps_device_registrations, public.mess_facilities, public.mess_meal_plans, public.mess_subscriptions, public.mess_attendance TO educare_app;
                    END IF;
                END $$;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("inventory_transactions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("mess_attendance"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("mess_subscriptions"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("mess_meal_plans"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("mess_facilities"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("gps_device_registrations"));
            migrationBuilder.Sql(RlsMigrationSql.DisableTenantRls("library_policies"));

            migrationBuilder.DropTable(
                name: "gps_device_registrations");

            migrationBuilder.DropTable(
                name: "inventory_transactions");

            migrationBuilder.DropTable(
                name: "library_policies");

            migrationBuilder.DropTable(
                name: "mess_attendance");

            migrationBuilder.DropTable(
                name: "mess_subscriptions");

            migrationBuilder.DropTable(
                name: "mess_meal_plans");

            migrationBuilder.DropTable(
                name: "mess_facilities");

            migrationBuilder.DropIndex(
                name: "ix_visitor_logs_tenant_id_qr_token_hash",
                table: "visitor_logs");

            migrationBuilder.DropCheckConstraint(
                name: "ck_inventory_assets_qty_non_negative",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "host_employee_id",
                table: "visitor_logs");

            migrationBuilder.DropColumn(
                name: "id_proof_type",
                table: "visitor_logs");

            migrationBuilder.DropColumn(
                name: "pass_number",
                table: "visitor_logs");

            migrationBuilder.DropColumn(
                name: "qr_token_hash",
                table: "visitor_logs");

            migrationBuilder.DropColumn(
                name: "driver_employee_id",
                table: "transport_vehicles");

            migrationBuilder.DropColumn(
                name: "vehicle_type",
                table: "transport_vehicles");

            migrationBuilder.DropColumn(
                name: "drop_time",
                table: "transport_stops");

            migrationBuilder.DropColumn(
                name: "latitude",
                table: "transport_stops");

            migrationBuilder.DropColumn(
                name: "longitude",
                table: "transport_stops");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "transport_routes");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "transport_routes");

            migrationBuilder.DropColumn(
                name: "effective_from",
                table: "transport_assignments");

            migrationBuilder.DropColumn(
                name: "effective_to",
                table: "transport_assignments");

            migrationBuilder.DropColumn(
                name: "borrower_entity_id",
                table: "library_loans");

            migrationBuilder.DropColumn(
                name: "borrower_type",
                table: "library_loans");

            migrationBuilder.DropColumn(
                name: "branch_id",
                table: "library_items");

            migrationBuilder.DropColumn(
                name: "edition",
                table: "library_items");

            migrationBuilder.DropColumn(
                name: "is_archived",
                table: "library_items");

            migrationBuilder.DropColumn(
                name: "publisher",
                table: "library_items");

            migrationBuilder.DropColumn(
                name: "rack_location",
                table: "library_items");

            migrationBuilder.DropColumn(
                name: "assigned_to",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "condition",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "is_fixed_asset",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "maintenance_status",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "purchase_date",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "reorder_level",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "unit",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "warranty_expires_on",
                table: "inventory_assets");

            migrationBuilder.DropColumn(
                name: "is_active",
                table: "hostels");

            migrationBuilder.DropColumn(
                name: "warden_employee_id",
                table: "hostels");

            migrationBuilder.DropColumn(
                name: "floor",
                table: "hostel_rooms");

            migrationBuilder.DropColumn(
                name: "monthly_fee",
                table: "hostel_rooms");

            migrationBuilder.DropColumn(
                name: "room_type",
                table: "hostel_rooms");

            migrationBuilder.DropColumn(
                name: "check_in_date",
                table: "hostel_allocations");

            migrationBuilder.DropColumn(
                name: "check_out_date",
                table: "hostel_allocations");

            migrationBuilder.DropColumn(
                name: "vacate_reason",
                table: "hostel_allocations");
        }
    }
}
