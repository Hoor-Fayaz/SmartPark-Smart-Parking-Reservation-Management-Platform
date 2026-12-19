using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

public class AnprStudioViewModel
{
    public List<ParkingFacility> Facilities { get; set; } = new();
    public List<VehicleDetectionEvent> RecentDetections { get; set; } = new();
    public List<VehicleDetectionEvent> PendingReviews { get; set; } = new();
    public List<GateEvent> RecentGateEvents { get; set; } = new();
    public List<string> RegisteredPlates { get; set; } = new();
}

public class AnprFrameRequest
{
    public string CameraId { get; set; } = "CAM-ENTRY-01";
    public int FacilityId { get; set; }
    public string PlateText { get; set; } = string.Empty;
    public double ConfidenceScore { get; set; } = 0.92;
    public string? SnapshotDataUrl { get; set; }
    public bool AutoTriggerGate { get; set; } = true;
    public bool SimulateGateFailure { get; set; } = false;
}

[Authorize(Roles = $"{AppRoles.Operator},{AppRoles.Manager},{AppRoles.SuperAdmin}")]
public class AnprController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAnprService _anprService;
    private readonly IGateControlService _gateService;
    private readonly IWebHostEnvironment _env;

    public AnprController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAnprService anprService,
        IGateControlService gateService,
        IWebHostEnvironment env)
    {
        _context = context;
        _userManager = userManager;
        _anprService = anprService;
        _gateService = gateService;
        _env = env;
    }

    public async Task<IActionResult> Index()
    {
        var detections = await _anprService.GetRecentDetectionsAsync(30);
        var gateEvents = await _gateService.GetRecentGateEventsAsync(20);
        var facilities = await _context.ParkingFacilities.AsNoTracking().Where(f => f.IsActive).OrderBy(f => f.Name).ToListAsync();
        var plates = await _context.Vehicles.AsNoTracking().Where(v => v.IsActive).Select(v => v.RegistrationNumber).ToListAsync();

        var vm = new AnprStudioViewModel
        {
            Facilities = facilities,
            RecentDetections = detections.ToList(),
            PendingReviews = detections.Where(d => d.MatchStatus == PlateMatchStatus.NeedsReview && d.ReviewedAt == null).ToList(),
            RecentGateEvents = gateEvents.ToList(),
            RegisteredPlates = plates
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DetectFromFrame([FromBody] AnprFrameRequest req)
    {
        var user = await _userManager.GetUserAsync(User);
        string? imageRef = null;

        // Save captured video/image frame snapshot safely in controlled storage (Section 7.4.2)
        if (!string.IsNullOrWhiteSpace(req.SnapshotDataUrl) && req.SnapshotDataUrl.StartsWith("data:image/"))
        {
            try
            {
                var commaIdx = req.SnapshotDataUrl.IndexOf(',');
                if (commaIdx > 0)
                {
                    var base64 = req.SnapshotDataUrl[(commaIdx + 1)..];
                    var bytes = Convert.FromBase64String(base64);
                    if (bytes.Length <= 2_500_000) // 2.5 MB limit
                    {
                        var folder = Path.Combine(_env.WebRootPath, "uploads", "anpr");
                        Directory.CreateDirectory(folder);
                        var fileName = $"anpr_{DateTime.Now:yyyyMMdd_HHmmss}_{Random.Shared.Next(1000, 9999)}.jpg";
                        var fullPath = Path.Combine(folder, fileName);
                        await System.IO.File.WriteAllBytesAsync(fullPath, bytes);
                        imageRef = $"/uploads/anpr/{fileName}";
                    }
                }
            }
            catch
            {
                // Ignore malformed snapshot; proceed with OCR result
            }
        }

        var outcome = await _anprService.ProcessDetectionAsync(
            req.CameraId,
            req.PlateText,
            req.ConfidenceScore,
            imageRef,
            req.FacilityId > 0 ? req.FacilityId : null,
            req.AutoTriggerGate,
            req.SimulateGateFailure,
            user?.FullName ?? "Operator");

        int? activeSessionId = null;
        if (outcome.MatchedReservation != null)
        {
            activeSessionId = await _context.ParkingSessions
                .AsNoTracking()
                .Where(s => s.ReservationId == outcome.MatchedReservation.ReservationId && s.SessionStatus == SessionStatus.Active)
                .Select(s => (int?)s.SessionId)
                .FirstOrDefaultAsync();
        }

        return Json(new
        {
            detectionId = outcome.Detection.DetectionId,
            plate = outcome.Detection.DetectedPlateText,
            confidence = Math.Round(outcome.Detection.ConfidenceScore * 100, 1),
            matchStatus = outcome.Detection.MatchStatus.ToString(),
            summary = outcome.SummaryMessage,
            imageReference = outcome.Detection.ImageReference,
            reservationId = outcome.MatchedReservation?.ReservationId,
            bookingReference = outcome.MatchedReservation?.BookingReference,
            reservationStatus = outcome.MatchedReservation?.Status.ToString(),
            spaceCode = outcome.MatchedReservation?.Space?.SpaceCode,
            customerName = outcome.MatchedReservation?.Customer?.FullName,
            activeSessionId,
            gateResult = outcome.TriggeredGateEvent?.Result.ToString() ?? "None",
            gateId = outcome.TriggeredGateEvent?.GateId ?? "GATE-ENTRY-01"
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(int detectionId, string correctedPlateText, bool approveAndOpenGate, string? notes)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var outcome = await _anprService.ReviewAndOverrideAsync(
                detectionId, correctedPlateText, approveAndOpenGate, user.Id, user.FullName, notes);
            TempData["Success"] = outcome.SummaryMessage;
        }
        catch (ParkingDomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ManualGateOverride(int facilityId, string gateId, string reason, int? reservationId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var ev = await _gateService.ManualOverrideOpenAsync(facilityId, gateId, user.Id, user.FullName, reason, reservationId);
            TempData["Success"] = $"Manual gate override executed on {ev.GateId} (Result: {ev.Result}). Logged to audit trail.";
        }
        catch (ParkingDomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}
