using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Venue.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the InitialVenue type.
    /// </summary>
    public partial class InitialVenue : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "booking_idempotency_records",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operation_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    is_success = table.Column<bool>(type: "boolean", nullable: false),
                    value_json = table.Column<string>(type: "text", nullable: true),
                    value_type_name = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    error_code = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    error_message = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    error_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_idempotency_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "schedulable_resources",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    parent_schedulable_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_composite = table.Column<bool>(type: "boolean", nullable: false),
                    named_unit_label = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    unit_count = table.Column<int>(type: "integer", nullable: false),
                    Capacity_AllocationMode = table.Column<int>(type: "integer", nullable: true),
                    Capacity_MaxConcurrentUsage = table.Column<int>(type: "integer", nullable: true),
                    Capacity_OverbookingAllowed = table.Column<bool>(type: "boolean", nullable: true),
                    publication_status = table.Column<int>(type: "integer", nullable: false),
                    published_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    archived_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_schedulable_resources", x => x.id);
                    table.ForeignKey(
                        name: "FK_schedulable_resources_schedulable_resources_parent_schedula~",
                        column: x => x.parent_schedulable_resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "venue_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    site_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_venue_profiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "availability_calendars",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    effective_from = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    effective_to = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_availability_calendars", x => x.id);
                    table.ForeignKey(
                        name: "FK_availability_calendars_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "availability_exceptions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    mode = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    source = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_availability_exceptions", x => x.id);
                    table.ForeignKey(
                        name: "FK_availability_exceptions_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "blackouts",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    hard_block = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blackouts", x => x.id);
                    table.ForeignKey(
                        name: "FK_blackouts_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "maintenance_blocks",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    time_zone_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    hard_block = table.Column<bool>(type: "boolean", nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_maintenance_blocks", x => x.id);
                    table.ForeignKey(
                        name: "FK_maintenance_blocks_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "reservations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reservation_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    requested_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    requested_end_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    customer_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    booker_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_snapshot_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reservations", x => x.id);
                    table.ForeignKey(
                        name: "FK_reservations_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "resource_capacity_buckets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bucket_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    consumed_quantity = table.Column<int>(type: "integer", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resource_capacity_buckets", x => x.id);
                    table.CheckConstraint("CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative", "\"consumed_quantity\" >= 0");
                    table.ForeignKey(
                        name: "FK_resource_capacity_buckets_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "facilities",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    venue_profile_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facilities", x => x.id);
                    table.ForeignKey(
                        name: "FK_facilities_venue_profiles_venue_profile_id",
                        column: x => x.venue_profile_id,
                        principalTable: "venue_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "availability_windows",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    availability_calendar_id = table.Column<Guid>(type: "uuid", nullable: false),
                    day_of_week = table.Column<int>(type: "integer", nullable: false),
                    start_local = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    end_local = table.Column<TimeOnly>(type: "time without time zone", nullable: false),
                    capacity_override = table.Column<int>(type: "integer", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_availability_windows", x => x.id);
                    table.ForeignKey(
                        name: "FK_availability_windows_availability_calendars_availability_ca~",
                        column: x => x.availability_calendar_id,
                        principalTable: "availability_calendars",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_availability_windows_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_requests",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_requests", x => x.id);
                    table.ForeignKey(
                        name: "FK_booking_requests_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_status_histories",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    from_status = table.Column<int>(type: "integer", nullable: true),
                    to_status = table.Column<int>(type: "integer", nullable: false),
                    transition_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_status_histories", x => x.id);
                    table.ForeignKey(
                        name: "FK_booking_status_histories_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "facility_resource_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    facility_id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    resource_kind_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    OperatingPolicy_TimeZoneId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    OperatingPolicy_Days = table.Column<int>(type: "integer", nullable: true),
                    OperatingPolicy_OpensAt = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    OperatingPolicy_ClosesAt = table.Column<TimeOnly>(type: "time without time zone", nullable: true),
                    OperatingPolicy_SetupBufferMinutes = table.Column<int>(type: "integer", nullable: true),
                    OperatingPolicy_CleanupBufferMinutes = table.Column<int>(type: "integer", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_resource_profiles", x => x.id);
                    table.ForeignKey(
                        name: "FK_facility_resource_profiles_facilities_facility_id",
                        column: x => x.facility_id,
                        principalTable: "facilities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "booking_holds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    booking_request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    idempotency_key = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_holds", x => x.id);
                    table.ForeignKey(
                        name: "FK_booking_holds_booking_requests_booking_request_id",
                        column: x => x.booking_request_id,
                        principalTable: "booking_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_booking_holds_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "facility_resource_usage_type",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    label = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    facility_resource_profile_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_facility_resource_usage_type", x => x.id);
                    table.ForeignKey(
                        name: "FK_facility_resource_usage_type_facility_resource_profiles_fac~",
                        column: x => x.facility_resource_profile_id,
                        principalTable: "facility_resource_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "capacity_ledger_entries",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    booking_hold_id = table.Column<Guid>(type: "uuid", nullable: true),
                    bucket_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    delta_quantity = table.Column<int>(type: "integer", nullable: false),
                    reason = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_capacity_ledger_entries", x => x.id);
                    table.ForeignKey(
                        name: "FK_capacity_ledger_entries_booking_holds_booking_hold_id",
                        column: x => x.booking_hold_id,
                        principalTable: "booking_holds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_capacity_ledger_entries_reservations_reservation_id",
                        column: x => x.reservation_id,
                        principalTable: "reservations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_capacity_ledger_entries_schedulable_resources_resource_id",
                        column: x => x.resource_id,
                        principalTable: "schedulable_resources",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_availability_calendars_resource_id_effective_from_effective~",
                table: "availability_calendars",
                columns: new[] { "resource_id", "effective_from", "effective_to", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_availability_calendars_tenant_id",
                table: "availability_calendars",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_availability_exceptions_resource_id",
                table: "availability_exceptions",
                column: "resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_availability_exceptions_tenant_id",
                table: "availability_exceptions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_availability_exceptions_tenant_id_resource_id_start_utc_end~",
                table: "availability_exceptions",
                columns: new[] { "tenant_id", "resource_id", "start_utc", "end_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_availability_windows_availability_calendar_id",
                table: "availability_windows",
                column: "availability_calendar_id");

            migrationBuilder.CreateIndex(
                name: "IX_availability_windows_resource_id",
                table: "availability_windows",
                column: "resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_availability_windows_tenant_id",
                table: "availability_windows",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_blackouts_resource_id",
                table: "blackouts",
                column: "resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_blackouts_tenant_id",
                table: "blackouts",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_blackouts_tenant_id_resource_id_start_utc_end_utc",
                table: "blackouts",
                columns: new[] { "tenant_id", "resource_id", "start_utc", "end_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_booking_holds_booking_request_id",
                table: "booking_holds",
                column: "booking_request_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_holds_expires_at_utc_status",
                table: "booking_holds",
                columns: new[] { "expires_at_utc", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_booking_holds_reservation_id",
                table: "booking_holds",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_holds_tenant_id",
                table: "booking_holds",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_holds_tenant_id_idempotency_key",
                table: "booking_holds",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_booking_idempotency_records_tenant_id",
                table: "booking_idempotency_records",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_idempotency_records_tenant_id_operation_name_key",
                table: "booking_idempotency_records",
                columns: new[] { "tenant_id", "operation_name", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_booking_requests_reservation_id",
                table: "booking_requests",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_requests_tenant_id",
                table: "booking_requests",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_status_histories_reservation_id_created_at",
                table: "booking_status_histories",
                columns: new[] { "reservation_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_booking_status_histories_tenant_id",
                table: "booking_status_histories",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_capacity_ledger_entries_booking_hold_id",
                table: "capacity_ledger_entries",
                column: "booking_hold_id");

            migrationBuilder.CreateIndex(
                name: "IX_capacity_ledger_entries_reservation_id",
                table: "capacity_ledger_entries",
                column: "reservation_id");

            migrationBuilder.CreateIndex(
                name: "IX_capacity_ledger_entries_resource_id_bucket_start_utc_create~",
                table: "capacity_ledger_entries",
                columns: new[] { "resource_id", "bucket_start_utc", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_capacity_ledger_entries_tenant_id",
                table: "capacity_ledger_entries",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_facilities_tenant_id",
                table: "facilities",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_facilities_venue_profile_id_code",
                table: "facilities",
                columns: new[] { "venue_profile_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_facility_resource_profiles_facility_id_code",
                table: "facility_resource_profiles",
                columns: new[] { "facility_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_facility_resource_profiles_tenant_id",
                table: "facility_resource_profiles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_facility_resource_usage_type_facility_resource_profile_id_c~",
                table: "facility_resource_usage_type",
                columns: new[] { "facility_resource_profile_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_blocks_resource_id",
                table: "maintenance_blocks",
                column: "resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_blocks_tenant_id",
                table: "maintenance_blocks",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_blocks_tenant_id_resource_id_start_utc_end_utc",
                table: "maintenance_blocks",
                columns: new[] { "tenant_id", "resource_id", "start_utc", "end_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_reservations_customer_party_id",
                table: "reservations",
                column: "customer_party_id");

            migrationBuilder.CreateIndex(
                name: "IX_reservations_resource_id_status_requested_start_utc_request~",
                table: "reservations",
                columns: new[] { "resource_id", "status", "requested_start_utc", "requested_end_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_reservations_tenant_id",
                table: "reservations",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_reservations_tenant_id_reservation_number",
                table: "reservations",
                columns: new[] { "tenant_id", "reservation_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_reservations_tenant_id_status",
                table: "reservations",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_resource_capacity_buckets_resource_id",
                table: "resource_capacity_buckets",
                column: "resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_resource_capacity_buckets_tenant_id",
                table: "resource_capacity_buckets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_resource_capacity_buckets_tenant_id_resource_id_bucket_star~",
                table: "resource_capacity_buckets",
                columns: new[] { "tenant_id", "resource_id", "bucket_start_utc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_schedulable_resources_facility_resource_profile_id",
                table: "schedulable_resources",
                column: "facility_resource_profile_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedulable_resources_parent_schedulable_resource_id",
                table: "schedulable_resources",
                column: "parent_schedulable_resource_id");

            migrationBuilder.CreateIndex(
                name: "IX_schedulable_resources_tenant_id",
                table: "schedulable_resources",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_venue_profiles_site_id",
                table: "venue_profiles",
                column: "site_id");

            migrationBuilder.CreateIndex(
                name: "IX_venue_profiles_tenant_id",
                table: "venue_profiles",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_venue_profiles_tenant_id_code",
                table: "venue_profiles",
                columns: new[] { "tenant_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_venue_profiles_tenant_id_name",
                table: "venue_profiles",
                columns: new[] { "tenant_id", "name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "availability_exceptions");

            migrationBuilder.DropTable(
                name: "availability_windows");

            migrationBuilder.DropTable(
                name: "blackouts");

            migrationBuilder.DropTable(
                name: "booking_idempotency_records");

            migrationBuilder.DropTable(
                name: "booking_status_histories");

            migrationBuilder.DropTable(
                name: "capacity_ledger_entries");

            migrationBuilder.DropTable(
                name: "facility_resource_usage_type");

            migrationBuilder.DropTable(
                name: "maintenance_blocks");

            migrationBuilder.DropTable(
                name: "resource_capacity_buckets");

            migrationBuilder.DropTable(
                name: "availability_calendars");

            migrationBuilder.DropTable(
                name: "booking_holds");

            migrationBuilder.DropTable(
                name: "facility_resource_profiles");

            migrationBuilder.DropTable(
                name: "booking_requests");

            migrationBuilder.DropTable(
                name: "facilities");

            migrationBuilder.DropTable(
                name: "reservations");

            migrationBuilder.DropTable(
                name: "venue_profiles");

            migrationBuilder.DropTable(
                name: "schedulable_resources");
        }
    }
}
