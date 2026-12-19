using System.Text.RegularExpressions;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Hubs;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Services.Implementations;

public class GateControlService : IGateControlService
{
    private readonly ApplicationDbContext _context;
    private readonly IAuditService _auditService;
    private readonly IHubContext<ParkingHub>? _hub;

    public GateControlService(
        ApplicationDbContext context,
        IAuditService auditService,
        IHubContext<ParkingHub>? hub = null)
    {
        _context = context;
        _auditService = auditService;
        _hub = hub;
    }

    public async Task<GateEvent> SendGateCommandAsync(
        int facilityId,
        string gateId,
        GateCommand command,
        int? vehicleId,
        int? reservationId,
        string triggeredBy,
        bool simulateFailure = false,
        string? notes = null)
    {
        var result = simulateFailure
            ? GateEventResult.Failed
            : (command == GateCommand.Open ? GateEventResult.Opened : GateEventResult.Requested);

        var gateEvent = new GateEvent
        {
            FacilityId = facilityId,
            GateId = string.IsNullOrWhiteSpace(gateId) ? "GATE-ENTRY-01" : gateId.Trim().ToUpperInvariant(),
            VehicleId = vehicleId,
            ReservationId = reservationId,
            Command = command,
            Result = result,
            EventTime = DateTime.Now,
            TriggeredBy = triggeredBy,
            Notes = simulateFailure
                ? $"Simulated gate controller failure. Manual operator override required. {notes}".Trim()
                : notes
        };

        _context.GateEvents.Add(gateEvent);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(
            null,
            triggeredBy,
            $"Gate{command}_{result}",
            nameof(GateEvent),
            gateEvent.GateEventId.ToString(),
            $"Facility={facilityId}, Gate={gateEvent.GateId}, ReservationId={reservationId}, Notes={gateEvent.Notes}");

        if (_hub != null)
        {
            await _hub.Clients.All.SendAsync("GateEventRecorded", new
            {
                gateEvent.GateEventId,
                gateEvent.GateId,
                Command = gateEvent.Command.ToString(),
                Result = gateEvent.Result.ToString(),
                Time = gateEvent.EventTime.ToString("HH:mm:ss"),
                gateEvent.Notes
            });
        }

        return gateEvent;
    }

    public async Task<GateEvent> ManualOverrideOpenAsync(
        int facilityId,
        string gateId,
        string operatorUserId,
        string operatorName,
        string reason,
        int? reservationId = null)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new ParkingDomainException("A reason is required for a manual gate override.");

        int? vehicleId = null;
        if (reservationId.HasValue)
        {
            var res = await _context.Reservations.AsNoTracking().FirstOrDefaultAsync(r => r.ReservationId == reservationId.Value);
            vehicleId = res?.VehicleId;
        }

        return await SendGateCommandAsync(
            facilityId,
            gateId,
            GateCommand.Open,
            vehicleId,
            reservationId,
            operatorName,
            simulateFailure: false,
            notes: $"MANUAL OVERRIDE: {reason.Trim()}");
    }

    public async Task<IReadOnlyList<GateEvent>> GetRecentGateEventsAsync(int take = 25)
    {
        return await _context.GateEvents
            .AsNoTracking()
            .Include(g => g.Facility)
            .Include(g => g.Vehicle)
            .Include(g => g.Reservation)
            .OrderByDescending(g => g.EventTime)
            .Take(take)
            .ToListAsync();
    }
}

public class AnprService : IAnprService
{
    private const double AutoApproveConfidenceThreshold = 0.80;

    private readonly ApplicationDbContext _context;
    private readonly IGateControlService _gateService;
    private readonly IAuditService _auditService;
    private readonly IHubContext<ParkingHub>? _hub;

    public AnprService(
        ApplicationDbContext context,
        IGateControlService gateService,
        IAuditService auditService,
        IHubContext<ParkingHub>? hub = null)
    {
        _context = context;
        _gateService = gateService;
        _auditService = auditService;
        _hub = hub;
    }

    public string NormalizePlate(string rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText)) return string.Empty;
        // Strip non-alphanumeric characters except hyphen, collapse whitespace, uppercase
        var cleaned = Regex.Replace(rawText.ToUpperInvariant(), @"[^A-Z0-9\-]", "");
        return cleaned.Trim('-');
    }

    private static string CompactKey(string plate) =>
        Regex.Replace(plate.ToUpperInvariant(), @"[^A-Z0-9]", "");

    public async Task<AnprDetectionOutcome> ProcessDetectionAsync(
        string cameraId,
        string rawPlateText,
        double confidenceScore,
        string? imageReference = null,
        int? facilityId = null,
        bool autoTriggerGate = true,
        bool simulateGateFailure = false,
        string? triggeredBy = null)
    {
        var normalized = NormalizePlate(rawPlateText);
        confidenceScore = Math.Clamp(confidenceScore, 0.0, 1.0);

        if (string.IsNullOrWhiteSpace(normalized))
        {
            // Unreadable plate -> log as NeedsReview for operator intervention (FR-14, FR-17)
            var unreadable = new VehicleDetectionEvent
            {
                CameraId = string.IsNullOrWhiteSpace(cameraId) ? "CAM-ENTRY-01" : cameraId.Trim(),
                CapturedAt = DateTime.Now,
                ImageReference = imageReference,
                DetectedPlateText = "UNREADABLE",
                ConfidenceScore = confidenceScore,
                MatchStatus = PlateMatchStatus.NeedsReview,
                Notes = "OCR could not extract a readable plate. Queued for manual operator review."
            };
            _context.VehicleDetectionEvents.Add(unreadable);
            await _context.SaveChangesAsync();
            await BroadcastAnprAsync(unreadable);
            return new AnprDetectionOutcome(unreadable, null, null, null, unreadable.Notes);
        }

        var compactDetected = CompactKey(normalized);

        var vehicles = await _context.Vehicles
            .AsNoTracking()
            .Where(v => v.IsActive)
            .ToListAsync();

        var exactVehicle = vehicles.FirstOrDefault(v => CompactKey(v.RegistrationNumber) == compactDetected);

        // Fuzzy match if exact failed (Levenshtein distance <= 1 for OCR typos like 0/O or I/1)
        Vehicle? fuzzyVehicle = null;
        if (exactVehicle == null)
        {
            fuzzyVehicle = vehicles.FirstOrDefault(v => LevenshteinDistance(CompactKey(v.RegistrationNumber), compactDetected) <= 1);
        }

        var matchedVehicle = exactVehicle ?? fuzzyVehicle;
        Reservation? matchedReservation = null;

        if (matchedVehicle != null)
        {
            matchedReservation = await _context.Reservations
                .Include(r => r.Space).ThenInclude(s => s!.Zone)
                .Include(r => r.Vehicle)
                .Include(r => r.Customer)
                .Where(r =>
                    r.VehicleId == matchedVehicle.VehicleId &&
                    (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn))
                .OrderBy(r => r.StartTime)
                .FirstOrDefaultAsync();
        }

        PlateMatchStatus matchStatus;
        string summary;

        if (exactVehicle != null && matchedReservation != null && confidenceScore >= AutoApproveConfidenceThreshold)
        {
            matchStatus = PlateMatchStatus.Matched;
            summary = $"Verified plate {exactVehicle.RegistrationNumber} matched reservation {matchedReservation.BookingReference} ({matchedReservation.Status}) at {confidenceScore:P0} confidence.";
        }
        else if (matchedVehicle != null && (fuzzyVehicle != null || confidenceScore < AutoApproveConfidenceThreshold))
        {
            matchStatus = PlateMatchStatus.NeedsReview;
            summary = $"Low-confidence ({confidenceScore:P0}) or fuzzy match for '{normalized}' (closest: {matchedVehicle.RegistrationNumber}). Sent for operator review.";
        }
        else if (exactVehicle != null && matchedReservation == null)
        {
            matchStatus = PlateMatchStatus.NeedsReview;
            summary = $"Registered vehicle {exactVehicle.RegistrationNumber} detected, but no active Confirmed/Checked-In reservation found. Operator review required.";
        }
        else
        {
            matchStatus = PlateMatchStatus.Unmatched;
            summary = $"Plate '{normalized}' is not registered in the system. Gate remains closed; operator verification required.";
        }

        var detection = new VehicleDetectionEvent
        {
            CameraId = string.IsNullOrWhiteSpace(cameraId) ? "CAM-ENTRY-01" : cameraId.Trim(),
            CapturedAt = DateTime.Now,
            ImageReference = imageReference,
            DetectedPlateText = normalized,
            ConfidenceScore = confidenceScore,
            MatchStatus = matchStatus,
            VehicleId = matchedVehicle?.VehicleId,
            ReservationId = matchedReservation?.ReservationId,
            Notes = summary
        };

        _context.VehicleDetectionEvents.Add(detection);
        await _context.SaveChangesAsync();

        await _auditService.LogAsync(
            null,
            triggeredBy ?? "ANPR-Engine",
            $"AnprDetection_{matchStatus}",
            nameof(VehicleDetectionEvent),
            detection.DetectionId.ToString(),
            $"Camera={detection.CameraId}, Plate={normalized}, Confidence={confidenceScore:P0}, ReservationId={matchedReservation?.ReservationId}");

        GateEvent? gateEvent = null;
        int resolvedFacilityId = facilityId
            ?? matchedReservation?.Space?.Zone?.FacilityId
            ?? (await _context.ParkingFacilities.Select(f => f.FacilityId).FirstOrDefaultAsync());

        if (autoTriggerGate && resolvedFacilityId > 0)
        {
            if (matchStatus == PlateMatchStatus.Matched)
            {
                gateEvent = await _gateService.SendGateCommandAsync(
                    resolvedFacilityId,
                    detection.CameraId.Replace("CAM", "GATE"),
                    GateCommand.Open,
                    matchedVehicle?.VehicleId,
                    matchedReservation?.ReservationId,
                    triggeredBy ?? "ANPR-AutoGate",
                    simulateGateFailure,
                    $"Auto-authorized via ANPR Detection #{detection.DetectionId}");
            }
            else
            {
                // Record Rejected gate attempt for auditability (FR-16)
                gateEvent = new GateEvent
                {
                    FacilityId = resolvedFacilityId,
                    GateId = detection.CameraId.Replace("CAM", "GATE"),
                    VehicleId = matchedVehicle?.VehicleId,
                    ReservationId = matchedReservation?.ReservationId,
                    Command = GateCommand.Open,
                    Result = GateEventResult.Rejected,
                    EventTime = DateTime.Now,
                    TriggeredBy = triggeredBy ?? "ANPR-AutoGate",
                    Notes = $"Gate kept closed: ANPR status is {matchStatus}."
                };
                _context.GateEvents.Add(gateEvent);
                await _context.SaveChangesAsync();
            }
        }

        await BroadcastAnprAsync(detection);
        return new AnprDetectionOutcome(detection, matchedVehicle, matchedReservation, gateEvent, summary);
    }

    public async Task<AnprDetectionOutcome> ReviewAndOverrideAsync(
        int detectionId,
        string correctedPlateText,
        bool approveAndOpenGate,
        string operatorUserId,
        string operatorName,
        string? notes = null)
    {
        var detection = await _context.VehicleDetectionEvents
            .FirstOrDefaultAsync(d => d.DetectionId == detectionId)
            ?? throw new ParkingDomainException("Detection event not found.");

        var normalized = NormalizePlate(correctedPlateText);
        if (!string.IsNullOrWhiteSpace(normalized))
        {
            detection.DetectedPlateText = normalized;
        }

        var compact = CompactKey(detection.DetectedPlateText);
        var vehicles = await _context.Vehicles.Where(v => v.IsActive).ToListAsync();
        var vehicle = vehicles.FirstOrDefault(v => CompactKey(v.RegistrationNumber) == compact);
        Reservation? reservation = null;

        if (vehicle != null)
        {
            reservation = await _context.Reservations
                .Include(r => r.Space).ThenInclude(s => s!.Zone)
                .Where(r => r.VehicleId == vehicle.VehicleId &&
                            (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn))
                .OrderBy(r => r.StartTime)
                .FirstOrDefaultAsync();
        }

        detection.VehicleId = vehicle?.VehicleId;
        detection.ReservationId = reservation?.ReservationId;
        detection.MatchStatus = approveAndOpenGate ? PlateMatchStatus.Matched : PlateMatchStatus.Unmatched;
        detection.ReviewedBy = operatorName;
        detection.ReviewedAt = DateTime.Now;
        detection.Notes = $"Operator Review ({operatorName}): {(approveAndOpenGate ? "Approved" : "Rejected")}. {notes}".Trim();

        await _context.SaveChangesAsync();

        GateEvent? gateEvent = null;
        if (approveAndOpenGate)
        {
            var facilityId = reservation?.Space?.Zone?.FacilityId
                ?? await _context.ParkingFacilities.Select(f => f.FacilityId).FirstOrDefaultAsync();

            if (facilityId > 0)
            {
                gateEvent = await _gateService.ManualOverrideOpenAsync(
                    facilityId,
                    "GATE-ENTRY-01",
                    operatorUserId,
                    operatorName,
                    $"Approved ANPR Detection #{detectionId} ({detection.DetectedPlateText}). {notes}".Trim(),
                    reservation?.ReservationId);
            }
        }

        await _auditService.LogAsync(
            operatorUserId,
            operatorName,
            "AnprOperatorReview",
            nameof(VehicleDetectionEvent),
            detection.DetectionId.ToString(),
            $"Plate={detection.DetectedPlateText}, Approved={approveAndOpenGate}");

        return new AnprDetectionOutcome(detection, vehicle, reservation, gateEvent, detection.Notes);
    }

    public async Task<IReadOnlyList<VehicleDetectionEvent>> GetRecentDetectionsAsync(int take = 25)
    {
        return await _context.VehicleDetectionEvents
            .AsNoTracking()
            .Include(d => d.Vehicle)
            .Include(d => d.Reservation)
            .OrderByDescending(d => d.CapturedAt)
            .Take(take)
            .ToListAsync();
    }

    private async Task BroadcastAnprAsync(VehicleDetectionEvent d)
    {
        if (_hub != null)
        {
            await _hub.Clients.All.SendAsync("AnprDetected", new
            {
                d.DetectionId,
                d.CameraId,
                d.DetectedPlateText,
                Confidence = Math.Round(d.ConfidenceScore * 100, 1),
                Status = d.MatchStatus.ToString(),
                Time = d.CapturedAt.ToString("HH:mm:ss"),
                d.Notes
            });
        }
    }

    private static int LevenshteinDistance(string a, string b)
    {
        if (string.IsNullOrEmpty(a)) return b.Length;
        if (string.IsNullOrEmpty(b)) return a.Length;

        var dp = new int[a.Length + 1, b.Length + 1];
        for (int i = 0; i <= a.Length; i++) dp[i, 0] = i;
        for (int j = 0; j <= b.Length; j++) dp[0, j] = j;

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                dp[i, j] = Math.Min(
                    Math.Min(dp[i - 1, j] + 1, dp[i, j - 1] + 1),
                    dp[i - 1, j - 1] + cost);
            }
        }
        return dp[a.Length, b.Length];
    }
}
