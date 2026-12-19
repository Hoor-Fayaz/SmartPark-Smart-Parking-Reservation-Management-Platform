using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Services.Interfaces;

public sealed record AnprDetectionOutcome(
    VehicleDetectionEvent Detection,
    Vehicle? MatchedVehicle,
    Reservation? MatchedReservation,
    GateEvent? TriggeredGateEvent,
    string SummaryMessage);

public interface IAnprService
{
    string NormalizePlate(string rawText);

    Task<AnprDetectionOutcome> ProcessDetectionAsync(
        string cameraId,
        string rawPlateText,
        double confidenceScore,
        string? imageReference = null,
        int? facilityId = null,
        bool autoTriggerGate = true,
        bool simulateGateFailure = false,
        string? triggeredBy = null);

    Task<AnprDetectionOutcome> ReviewAndOverrideAsync(
        int detectionId,
        string correctedPlateText,
        bool approveAndOpenGate,
        string operatorUserId,
        string operatorName,
        string? notes = null);

    Task<IReadOnlyList<VehicleDetectionEvent>> GetRecentDetectionsAsync(int take = 25);
}

public interface IGateControlService
{
    Task<GateEvent> SendGateCommandAsync(
        int facilityId,
        string gateId,
        GateCommand command,
        int? vehicleId,
        int? reservationId,
        string triggeredBy,
        bool simulateFailure = false,
        string? notes = null);

    Task<GateEvent> ManualOverrideOpenAsync(
        int facilityId,
        string gateId,
        string operatorUserId,
        string operatorName,
        string reason,
        int? reservationId = null);

    Task<IReadOnlyList<GateEvent>> GetRecentGateEventsAsync(int take = 25);
}
