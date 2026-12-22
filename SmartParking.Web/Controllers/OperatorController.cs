using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Models.ViewModels;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Operator},{AppRoles.Manager},{AppRoles.SuperAdmin}")]
public class OperatorController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IParkingSessionService _sessionService;
    private readonly IReservationService _reservationService;
    private readonly IBillingService _billingService;

    public OperatorController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IParkingSessionService sessionService,
        IReservationService reservationService,
        IBillingService billingService)
    {
        _context = context;
        _userManager = userManager;
        _sessionService = sessionService;
        _reservationService = reservationService;
        _billingService = billingService;
    }

    public async Task<IActionResult> Index(string? query = null)
    {
        var vm = new OperatorDashboardViewModel { SearchQuery = query };

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToUpperInvariant();
            vm.VerifiedReservations = await _context.Reservations
                .AsNoTracking()
                .Include(r => r.Customer)
                .Include(r => r.Vehicle)
                .Include(r => r.Space).ThenInclude(s => s!.Zone).ThenInclude(z => z!.Facility)
                .Include(r => r.ParkingSession)
                .Where(r => r.BookingReference.ToUpper().Contains(term) ||
                            (r.Vehicle != null && r.Vehicle.RegistrationNumber.ToUpper().Contains(term)))
                .OrderByDescending(r => r.CreatedAt)
                .Take(20)
                .ToListAsync();
        }

        vm.TodayConfirmedReservations = await _context.Reservations
            .AsNoTracking()
            .Include(r => r.Customer)
            .Include(r => r.Vehicle)
            .Include(r => r.Space).ThenInclude(s => s!.Zone).ThenInclude(z => z!.Facility)
            .Where(r => r.Status == ReservationStatus.Confirmed)
            .OrderBy(r => r.StartTime)
            .Take(25)
            .ToListAsync();

        vm.ActiveSessions = await _context.ParkingSessions
            .AsNoTracking()
            .Include(s => s.Reservation).ThenInclude(r => r!.Customer)
            .Include(s => s.Vehicle)
            .Include(s => s.Space).ThenInclude(sp => sp!.Zone).ThenInclude(z => z!.Facility)
            .Where(s => s.SessionStatus == SessionStatus.Active)
            .OrderBy(s => s.EntryTime)
            .ToListAsync();

        vm.RecentCompletedSessions = await _context.ParkingSessions
            .AsNoTracking()
            .Include(s => s.Reservation)
            .Include(s => s.Vehicle)
            .Include(s => s.Space)
            .Include(s => s.Payments).ThenInclude(p => p.Invoice)
            .Where(s => s.SessionStatus == SessionStatus.Completed)
            .OrderByDescending(s => s.ExitTime)
            .Take(10)
            .ToListAsync();

        ViewBag.Facilities = await _context.ParkingFacilities.AsNoTracking().Where(f => f.IsActive).OrderBy(f => f.Name).ToListAsync();
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> WalkInCheckIn(int facilityId, string registrationNumber, VehicleType vehicleType)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var session = await _sessionService.WalkInCheckInAsync(facilityId, registrationNumber, vehicleType, user.Id, user.FullName);
            TempData["Success"] = $"Walk-in vehicle {registrationNumber.Trim().ToUpperInvariant()} checked in (Session #{session.SessionId}).";
        }
        catch (ParkingDomainException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(int reservationId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var session = await _sessionService.CheckInAsync(reservationId, user.Id, user.FullName);
            TempData["Success"] = $"Vehicle checked in successfully! Active Session #{session.SessionId} started.";
        }
        catch (Exception ex) when (ex is ParkingDomainException or InvalidOperationException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> CheckOut(int sessionId, string? discountCode = null)
    {
        var session = await _context.ParkingSessions
            .AsNoTracking()
            .Include(s => s.Reservation).ThenInclude(r => r!.Customer)
            .Include(s => s.Vehicle)
            .Include(s => s.Space).ThenInclude(sp => sp!.Zone).ThenInclude(z => z!.Facility)
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

        if (session == null || session.SessionStatus == SessionStatus.Completed)
        {
            TempData["Error"] = "Active parking session not found.";
            return RedirectToAction(nameof(Index));
        }

        var now = DateTime.Now;
        if (now <= session.EntryTime) now = session.EntryTime.AddMinutes(1);

        var appliedCode = !string.IsNullOrWhiteSpace(discountCode) ? discountCode : session.Reservation?.DiscountCode;
        var calc = await _billingService.CalculateFeeAsync(
            session.Space!.Zone!.FacilityId,
            session.Vehicle!.VehicleType,
            session.EntryTime,
            now,
            appliedCode);

        decimal alreadyPaid = 0m;
        if (session.ReservationId.HasValue)
        {
            alreadyPaid = await _context.Payments
                .AsNoTracking()
                .Where(p => p.ReservationId == session.ReservationId.Value && p.PaymentStatus == PaymentStatus.Paid)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
        }
        decimal balanceDue = Math.Max(0m, Math.Round(calc.TotalAmount - alreadyPaid, 2, MidpointRounding.AwayFromZero));

        var vm = new CheckOutViewModel
        {
            SessionId = session.SessionId,
            BookingReference = session.Reservation?.BookingReference ?? "Walk-In",
            CustomerName = session.Reservation?.Customer?.FullName ?? "Walk-In Driver",
            VehiclePlate = session.Vehicle.RegistrationNumber,
            VehicleType = session.Vehicle.VehicleType,
            SpaceCode = session.Space.SpaceCode,
            FacilityName = session.Space.Zone.Facility?.Name ?? string.Empty,
            EntryTime = session.EntryTime,
            ProposedExitTime = now,
            BillableHours = calc.BillableHours,
            Subtotal = calc.Subtotal,
            DiscountAmount = calc.DiscountAmount,
            TaxAmount = calc.TaxAmount,
            TotalAmount = calc.TotalAmount,
            AlreadyPaidAmount = alreadyPaid,
            BalanceDue = balanceDue,
            BreakdownSummary = calc.BreakdownSummary,
            DiscountCode = appliedCode
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmCheckOut(CheckOutViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var (_, _, invoice) = await _sessionService.CheckOutAsync(
                model.SessionId,
                user.Id,
                user.FullName,
                model.PaymentMethod,
                model.DiscountCode,
                model.SimulateFailure);

            TempData["Success"] = $"Check-out completed! Payment recorded and Invoice {invoice.InvoiceNumber} generated.";
            return RedirectToAction("Details", "Invoices", new { id = invoice.InvoiceId });
        }
        catch (ParkingDomainException ex)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(CheckOut), new { sessionId = model.SessionId, discountCode = model.DiscountCode });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExpireOverdue()
    {
        var count = await _reservationService.ExpireOverdueReservationsAsync(30);
        TempData["Success"] = count > 0
            ? $"Marked {count} overdue reservation(s) as Expired and released their slots."
            : "No overdue reservations found.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Heatmap(int? facilityId = null)
    {
        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Name)
            .ToListAsync();

        var selectedId = facilityId ?? facilities.FirstOrDefault()?.FacilityId ?? 0;

        var facility = await _context.ParkingFacilities
            .AsNoTracking()
            .Include(f => f.Zones)
                .ThenInclude(z => z.Spaces)
                    .ThenInclude(s => s.MaintenanceRecords)
            .FirstOrDefaultAsync(f => f.FacilityId == selectedId);

        var now = DateTime.Now;
        var activeSessions = await _context.ParkingSessions
            .AsNoTracking()
            .Include(s => s.Vehicle)
            .Include(s => s.Reservation)
            .Where(s => s.SessionStatus == SessionStatus.Active)
            .ToDictionaryAsync(s => s.SpaceId, s => s);

        var upcomingReservations = await _context.Reservations
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Customer)
            .Where(r => r.Status == ReservationStatus.Confirmed && r.StartTime <= now.AddHours(1) && r.EndTime > now)
            .GroupBy(r => r.SpaceId)
            .Select(g => g.OrderBy(r => r.StartTime).First())
            .ToDictionaryAsync(r => r.SpaceId, r => r);

        ViewBag.Facilities = facilities;
        ViewBag.SelectedFacilityId = selectedId;
        ViewBag.ActiveSessions = activeSessions;
        ViewBag.UpcomingReservations = upcomingReservations;

        return View(facility);
    }
}
