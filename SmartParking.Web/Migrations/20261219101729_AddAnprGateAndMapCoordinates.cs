using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartParking.Web.Migrations
{
    /// <inheritdoc />
    public partial class AddAnprGateAndMapCoordinates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<double>(
                name: "Latitude",
                table: "ParkingFacilities",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.AddColumn<double>(
                name: "Longitude",
                table: "ParkingFacilities",
                type: "float",
                nullable: false,
                defaultValue: 0.0);

            migrationBuilder.CreateTable(
                name: "GateEvents",
                columns: table => new
                {
                    GateEventId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FacilityId = table.Column<int>(type: "int", nullable: false),
                    GateId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    VehicleId = table.Column<int>(type: "int", nullable: true),
                    ReservationId = table.Column<int>(type: "int", nullable: true),
                    Command = table.Column<int>(type: "int", nullable: false),
                    Result = table.Column<int>(type: "int", nullable: false),
                    EventTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TriggeredBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GateEvents", x => x.GateEventId);
                    table.ForeignKey(
                        name: "FK_GateEvents_ParkingFacilities_FacilityId",
                        column: x => x.FacilityId,
                        principalTable: "ParkingFacilities",
                        principalColumn: "FacilityId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_GateEvents_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalTable: "Reservations",
                        principalColumn: "ReservationId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_GateEvents_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "VehicleId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "VehicleDetectionEvents",
                columns: table => new
                {
                    DetectionId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CameraId = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    CapturedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ImageReference = table.Column<string>(type: "nvarchar(260)", maxLength: 260, nullable: true),
                    DetectedPlateText = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    ConfidenceScore = table.Column<double>(type: "float", nullable: false),
                    MatchStatus = table.Column<int>(type: "int", nullable: false),
                    VehicleId = table.Column<int>(type: "int", nullable: true),
                    ReservationId = table.Column<int>(type: "int", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_VehicleDetectionEvents", x => x.DetectionId);
                    table.ForeignKey(
                        name: "FK_VehicleDetectionEvents_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalTable: "Reservations",
                        principalColumn: "ReservationId",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_VehicleDetectionEvents_Vehicles_VehicleId",
                        column: x => x.VehicleId,
                        principalTable: "Vehicles",
                        principalColumn: "VehicleId",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_GateEvents_EventTime",
                table: "GateEvents",
                column: "EventTime");

            migrationBuilder.CreateIndex(
                name: "IX_GateEvents_FacilityId",
                table: "GateEvents",
                column: "FacilityId");

            migrationBuilder.CreateIndex(
                name: "IX_GateEvents_ReservationId",
                table: "GateEvents",
                column: "ReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_GateEvents_VehicleId",
                table: "GateEvents",
                column: "VehicleId");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleDetectionEvents_CapturedAt",
                table: "VehicleDetectionEvents",
                column: "CapturedAt");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleDetectionEvents_ReservationId",
                table: "VehicleDetectionEvents",
                column: "ReservationId");

            migrationBuilder.CreateIndex(
                name: "IX_VehicleDetectionEvents_VehicleId",
                table: "VehicleDetectionEvents",
                column: "VehicleId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GateEvents");

            migrationBuilder.DropTable(
                name: "VehicleDetectionEvents");

            migrationBuilder.DropColumn(
                name: "Latitude",
                table: "ParkingFacilities");

            migrationBuilder.DropColumn(
                name: "Longitude",
                table: "ParkingFacilities");
        }
    }
}
