using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Venue.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "venue");

            migrationBuilder.CreateTable(
                name: "BookingIdempotencyRecords",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OperationName = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    Key = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    IsSuccess = table.Column<bool>(type: "bit", nullable: false),
                    ValueJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ValueTypeName = table.Column<string>(
                        type: "nvarchar(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    ErrorCode = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    ErrorMessage = table.Column<string>(
                        type: "nvarchar(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    ErrorType = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingIdempotencyRecords", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "InboxMessages",
                schema: "venue",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HandlerName = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InboxMessages", x => new { x.EventId, x.HandlerName });
                }
            );

            migrationBuilder.CreateTable(
                name: "OutboxMessages",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Type = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    OccurredOn = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessedOn = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RetryCount = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(max)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OutboxMessages", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "SchedulableResources",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    FacilityResourceProfileId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ParentSchedulableResourceId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: true
                    ),
                    IsComposite = table.Column<bool>(type: "bit", nullable: false),
                    NamedUnitLabel = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    UnitCount = table.Column<int>(type: "int", nullable: false),
                    CapacityAllocationMode = table.Column<int>(type: "int", nullable: true),
                    CapacityMaxConcurrentUsage = table.Column<int>(type: "int", nullable: true),
                    CapacityOverbookingAllowed = table.Column<bool>(type: "bit", nullable: true),
                    SlotPolicySlotDurationMinutes = table.Column<int>(type: "int", nullable: true),
                    SlotPolicyStartIncrementMinutes = table.Column<int>(
                        type: "int",
                        nullable: true
                    ),
                    SlotPolicyTimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    SlotPolicyAllowMultiSlot = table.Column<bool>(type: "bit", nullable: true),
                    PublicationStatus = table.Column<int>(type: "int", nullable: false),
                    PublishedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ArchivedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SchedulableResources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SchedulableResources_SchedulableResources_ParentSchedulableResourceId",
                        column: x => x.ParentSchedulableResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "VenueProfiles",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    SiteId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    EnableGuestExperience = table.Column<bool>(type: "bit", nullable: false),
                    ExposeCancellationToGuests = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VenueProfiles", x => x.Id);
                }
            );

            migrationBuilder.CreateTable(
                name: "AvailabilityCalendars",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    EffectiveFrom = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EffectiveTo = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Status = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityCalendars", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AvailabilityCalendars_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AvailabilityExceptions",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    Mode = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Source = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityExceptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AvailabilityExceptions_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Blackouts",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    HardBlock = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blackouts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Blackouts_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MaintenanceBlocks",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    HardBlock = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    Reason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MaintenanceBlocks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MaintenanceBlocks_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Reservations",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservationNumber = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    RequestedStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestedEndUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false),
                    CustomerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PayerPartyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PriceSnapshotId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Reservations_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "ResourceCapacityBuckets",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BucketStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConsumedQuantity = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ResourceCapacityBuckets", x => x.Id);
                    table.CheckConstraint(
                        "CK_ResourceCapacityBuckets_ConsumedQuantity_NonNegative",
                        "[ConsumedQuantity] >= 0"
                    );
                    table.ForeignKey(
                        name: "FK_ResourceCapacityBuckets_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "Facilities",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    VenueProfileId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Facilities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Facilities_VenueProfiles_VenueProfileId",
                        column: x => x.VenueProfileId,
                        principalSchema: "venue",
                        principalTable: "VenueProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "AvailabilityWindows",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AvailabilityCalendarId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                    DayOfWeek = table.Column<int>(type: "int", nullable: false),
                    StartLocal = table.Column<TimeOnly>(type: "time", nullable: false),
                    EndLocal = table.Column<TimeOnly>(type: "time", nullable: false),
                    CapacityOverride = table.Column<int>(type: "int", nullable: true),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AvailabilityWindows", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AvailabilityWindows_AvailabilityCalendars_AvailabilityCalendarId",
                        column: x => x.AvailabilityCalendarId,
                        principalSchema: "venue",
                        principalTable: "AvailabilityCalendars",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_AvailabilityWindows_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BookingRequests",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingRequests_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "venue",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BookingStatusHistories",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FromStatus = table.Column<int>(type: "int", nullable: true),
                    ToStatus = table.Column<int>(type: "int", nullable: false),
                    TransitionCode = table.Column<string>(
                        type: "nvarchar(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    ActorId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ActorType = table.Column<string>(
                        type: "nvarchar(20)",
                        maxLength: 20,
                        nullable: true
                    ),
                    GuestAccessId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Reason = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    CorrelationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingStatusHistories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingStatusHistories_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "venue",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "GuestReservationAccesses",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TokenHash = table.Column<string>(
                        type: "nvarchar(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsRevoked = table.Column<bool>(type: "bit", nullable: false),
                    RevokedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedReason = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    AllowedActions = table.Column<string>(
                        type: "nvarchar(256)",
                        maxLength: 256,
                        nullable: false
                    ),
                    LastAccessedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AccessCount = table.Column<int>(type: "int", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuestReservationAccesses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuestReservationAccesses_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "venue",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FacilityResourceProfiles",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    FacilityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Name = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    Description = table.Column<string>(
                        type: "nvarchar(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ResourceKindCode = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    OperatingPolicyTimeZoneId = table.Column<string>(
                        type: "nvarchar(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    OperatingPolicyDays = table.Column<int>(type: "int", nullable: true),
                    OperatingPolicyOpensAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    OperatingPolicyClosesAt = table.Column<TimeOnly>(type: "time", nullable: true),
                    OperatingPolicySetupBufferMinutes = table.Column<int>(
                        type: "int",
                        nullable: true
                    ),
                    OperatingPolicyCleanupBufferMinutes = table.Column<int>(
                        type: "int",
                        nullable: true
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceProfiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FacilityResourceProfiles_Facilities_FacilityId",
                        column: x => x.FacilityId,
                        principalSchema: "venue",
                        principalTable: "Facilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "BookingHolds",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingRequestId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    IdempotencyKey = table.Column<string>(
                        type: "nvarchar(128)",
                        maxLength: 128,
                        nullable: false
                    ),
                    Status = table.Column<int>(type: "int", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingHolds", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingHolds_BookingRequests_BookingRequestId",
                        column: x => x.BookingRequestId,
                        principalSchema: "venue",
                        principalTable: "BookingRequests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_BookingHolds_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "venue",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "FacilityResourceUsageType",
                schema: "venue",
                columns: table => new
                {
                    Id = table
                        .Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Code = table.Column<string>(
                        type: "nvarchar(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    Label = table.Column<string>(
                        type: "nvarchar(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    FacilityResourceProfileId = table.Column<Guid>(
                        type: "uniqueidentifier",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FacilityResourceUsageType", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_FacilityResourceProfileId",
                        column: x => x.FacilityResourceProfileId,
                        principalSchema: "venue",
                        principalTable: "FacilityResourceProfiles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CapacityLedgerEntries",
                schema: "venue",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ResourceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReservationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BookingHoldId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BucketStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    DeltaQuantity = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    RowVersion = table.Column<byte[]>(
                        type: "rowversion",
                        rowVersion: true,
                        nullable: false
                    ),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(
                        type: "nvarchar(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CapacityLedgerEntries", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CapacityLedgerEntries_BookingHolds_BookingHoldId",
                        column: x => x.BookingHoldId,
                        principalSchema: "venue",
                        principalTable: "BookingHolds",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_CapacityLedgerEntries_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "venue",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_CapacityLedgerEntries_SchedulableResources_ResourceId",
                        column: x => x.ResourceId,
                        principalSchema: "venue",
                        principalTable: "SchedulableResources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityCalendars_ResourceId_EffectiveFrom_EffectiveTo_Status",
                schema: "venue",
                table: "AvailabilityCalendars",
                columns: new[] { "ResourceId", "EffectiveFrom", "EffectiveTo", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityCalendars_TenantId",
                schema: "venue",
                table: "AvailabilityCalendars",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityExceptions_ResourceId",
                schema: "venue",
                table: "AvailabilityExceptions",
                column: "ResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityExceptions_TenantId",
                schema: "venue",
                table: "AvailabilityExceptions",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityExceptions_TenantId_ResourceId_StartUtc_EndUtc",
                schema: "venue",
                table: "AvailabilityExceptions",
                columns: new[] { "TenantId", "ResourceId", "StartUtc", "EndUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityWindows_AvailabilityCalendarId",
                schema: "venue",
                table: "AvailabilityWindows",
                column: "AvailabilityCalendarId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityWindows_ResourceId",
                schema: "venue",
                table: "AvailabilityWindows",
                column: "ResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AvailabilityWindows_TenantId",
                schema: "venue",
                table: "AvailabilityWindows",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Blackouts_ResourceId",
                schema: "venue",
                table: "Blackouts",
                column: "ResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Blackouts_TenantId",
                schema: "venue",
                table: "Blackouts",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Blackouts_TenantId_ResourceId_StartUtc_EndUtc",
                schema: "venue",
                table: "Blackouts",
                columns: new[] { "TenantId", "ResourceId", "StartUtc", "EndUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingHolds_BookingRequestId",
                schema: "venue",
                table: "BookingHolds",
                column: "BookingRequestId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingHolds_ExpiresAtUtc_Status",
                schema: "venue",
                table: "BookingHolds",
                columns: new[] { "ExpiresAtUtc", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingHolds_ReservationId",
                schema: "venue",
                table: "BookingHolds",
                column: "ReservationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingHolds_TenantId",
                schema: "venue",
                table: "BookingHolds",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingHolds_TenantId_IdempotencyKey",
                schema: "venue",
                table: "BookingHolds",
                columns: new[] { "TenantId", "IdempotencyKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingIdempotencyRecords_TenantId",
                schema: "venue",
                table: "BookingIdempotencyRecords",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingIdempotencyRecords_TenantId_OperationName_Key",
                schema: "venue",
                table: "BookingIdempotencyRecords",
                columns: new[] { "TenantId", "OperationName", "Key" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingRequests_ReservationId",
                schema: "venue",
                table: "BookingRequests",
                column: "ReservationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingRequests_TenantId",
                schema: "venue",
                table: "BookingRequests",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistories_ReservationId_CreatedAt",
                schema: "venue",
                table: "BookingStatusHistories",
                columns: new[] { "ReservationId", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_BookingStatusHistories_TenantId",
                schema: "venue",
                table: "BookingStatusHistories",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CapacityLedgerEntries_BookingHoldId",
                schema: "venue",
                table: "CapacityLedgerEntries",
                column: "BookingHoldId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CapacityLedgerEntries_ReservationId",
                schema: "venue",
                table: "CapacityLedgerEntries",
                column: "ReservationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CapacityLedgerEntries_ResourceId_BucketStartUtc_CreatedAt",
                schema: "venue",
                table: "CapacityLedgerEntries",
                columns: new[] { "ResourceId", "BucketStartUtc", "CreatedAt" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CapacityLedgerEntries_TenantId",
                schema: "venue",
                table: "CapacityLedgerEntries",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_TenantId",
                schema: "venue",
                table: "Facilities",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_VenueProfileId_Code",
                schema: "venue",
                table: "Facilities",
                columns: new[] { "VenueProfileId", "Code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceProfiles_FacilityId_Code",
                schema: "venue",
                table: "FacilityResourceProfiles",
                columns: new[] { "FacilityId", "Code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceProfiles_TenantId",
                schema: "venue",
                table: "FacilityResourceProfiles",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_FacilityResourceUsageType_FacilityResourceProfileId_Code",
                schema: "venue",
                table: "FacilityResourceUsageType",
                columns: new[] { "FacilityResourceProfileId", "Code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_ExpiresAtUtc_IsRevoked",
                schema: "venue",
                table: "GuestReservationAccesses",
                columns: new[] { "ExpiresAtUtc", "IsRevoked" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_ReservationId",
                schema: "venue",
                table: "GuestReservationAccesses",
                column: "ReservationId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TenantId",
                schema: "venue",
                table: "GuestReservationAccesses",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TenantId_ReservationId",
                schema: "venue",
                table: "GuestReservationAccesses",
                columns: new[] { "TenantId", "ReservationId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_GuestReservationAccesses_TokenHash",
                schema: "venue",
                table: "GuestReservationAccesses",
                column: "TokenHash",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_venue_InboxMessages_ProcessedOn",
                schema: "venue",
                table: "InboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceBlocks_ResourceId",
                schema: "venue",
                table: "MaintenanceBlocks",
                column: "ResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceBlocks_TenantId",
                schema: "venue",
                table: "MaintenanceBlocks",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MaintenanceBlocks_TenantId_ResourceId_StartUtc_EndUtc",
                schema: "venue",
                table: "MaintenanceBlocks",
                columns: new[] { "TenantId", "ResourceId", "StartUtc", "EndUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_venue_OutboxMessages_ProcessedOn",
                schema: "venue",
                table: "OutboxMessages",
                column: "ProcessedOn"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_CustomerPartyId",
                schema: "venue",
                table: "Reservations",
                column: "CustomerPartyId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_ResourceId_Status_RequestedStartUtc_RequestedEndUtc",
                schema: "venue",
                table: "Reservations",
                columns: new[] { "ResourceId", "Status", "RequestedStartUtc", "RequestedEndUtc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_TenantId",
                schema: "venue",
                table: "Reservations",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_TenantId_ReservationNumber",
                schema: "venue",
                table: "Reservations",
                columns: new[] { "TenantId", "ReservationNumber" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_TenantId_Status",
                schema: "venue",
                table: "Reservations",
                columns: new[] { "TenantId", "Status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceCapacityBuckets_ResourceId",
                schema: "venue",
                table: "ResourceCapacityBuckets",
                column: "ResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceCapacityBuckets_TenantId",
                schema: "venue",
                table: "ResourceCapacityBuckets",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_ResourceCapacityBuckets_TenantId_ResourceId_BucketStartUtc",
                schema: "venue",
                table: "ResourceCapacityBuckets",
                columns: new[] { "TenantId", "ResourceId", "BucketStartUtc" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_FacilityResourceProfileId",
                schema: "venue",
                table: "SchedulableResources",
                column: "FacilityResourceProfileId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_ParentSchedulableResourceId",
                schema: "venue",
                table: "SchedulableResources",
                column: "ParentSchedulableResourceId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_SchedulableResources_TenantId",
                schema: "venue",
                table: "SchedulableResources",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_SiteId",
                schema: "venue",
                table: "VenueProfiles",
                column: "SiteId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TenantId",
                schema: "venue",
                table: "VenueProfiles",
                column: "TenantId"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TenantId_Code",
                schema: "venue",
                table: "VenueProfiles",
                columns: new[] { "TenantId", "Code" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TenantId_Name",
                schema: "venue",
                table: "VenueProfiles",
                columns: new[] { "TenantId", "Name" },
                unique: true,
                filter: "[TenantId] IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AvailabilityExceptions", schema: "venue");

            migrationBuilder.DropTable(name: "AvailabilityWindows", schema: "venue");

            migrationBuilder.DropTable(name: "Blackouts", schema: "venue");

            migrationBuilder.DropTable(name: "BookingIdempotencyRecords", schema: "venue");

            migrationBuilder.DropTable(name: "BookingStatusHistories", schema: "venue");

            migrationBuilder.DropTable(name: "CapacityLedgerEntries", schema: "venue");

            migrationBuilder.DropTable(name: "FacilityResourceUsageType", schema: "venue");

            migrationBuilder.DropTable(name: "GuestReservationAccesses", schema: "venue");

            migrationBuilder.DropTable(name: "InboxMessages", schema: "venue");

            migrationBuilder.DropTable(name: "MaintenanceBlocks", schema: "venue");

            migrationBuilder.DropTable(name: "OutboxMessages", schema: "venue");

            migrationBuilder.DropTable(name: "ResourceCapacityBuckets", schema: "venue");

            migrationBuilder.DropTable(name: "AvailabilityCalendars", schema: "venue");

            migrationBuilder.DropTable(name: "BookingHolds", schema: "venue");

            migrationBuilder.DropTable(name: "FacilityResourceProfiles", schema: "venue");

            migrationBuilder.DropTable(name: "BookingRequests", schema: "venue");

            migrationBuilder.DropTable(name: "Facilities", schema: "venue");

            migrationBuilder.DropTable(name: "Reservations", schema: "venue");

            migrationBuilder.DropTable(name: "VenueProfiles", schema: "venue");

            migrationBuilder.DropTable(name: "SchedulableResources", schema: "venue");
        }
    }
}
