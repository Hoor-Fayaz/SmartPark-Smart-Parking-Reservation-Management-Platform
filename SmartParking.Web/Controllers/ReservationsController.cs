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

[Authorize]
public class ReservationsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAvailabilityService _availabilityService;
    private readonly IReservationService _reservationService;
    private readonly IBillingService _billingService;

    public ReservationsController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAvailabilityService availabilityService,
        IReservationService reservationService,
        IBillingService billingService)
    {
        _context = context;
        _userManager = userManager;
        _availabilityService = availabilityService;
        _reservationService = reservationService;
        _billingService = billingService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var isStaff = User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.SuperAdmin) || User.IsInRole(AppRoles.Operator);

        var query = _context.Reservations
            .AsNoTracking()
            .Include(r => r.Customer)
            .Include(r => r.Vehicle)
            .Include(r => r.Space)
                .ThenInclude(s => s!.Zone)
                    .ThenInclude(z => z!.Facility)
            .AsQueryable();

        if (!isStaff)
        {
            query = query.Where(r => r.CustomerId == userId);
        }

        var reservations = await query.OrderByDescending(r => r.CreatedAt).Take(100).ToListAsync();
        return View(reservations);
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    public async Task<IActionResult> Search(int? facilityId = null)
    {
        var model = new ReservationSearchViewModel();
        await PopulateSearchLookupsAsync(model);
        if (facilityId.HasValue && model.Facilities.Any(f => f.FacilityId == facilityId.Value))
            model.FacilityId = facilityId.Value;
        else if (model.Facilities.Count > 0)
            model.FacilityId = model.Facilities[0].FacilityId;
        if (model.UserVehicles.Count > 0) model.VehicleId = model.UserVehicles[0].VehicleId;
        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Search(ReservationSearchViewModel model)
    {
        await PopulateSearchLookupsAsync(model);

        if (model.UserVehicles.Count == 0)
        {
            ModelState.AddModelError(string.Empty, "Please register a vehicle before searching for parking.");
            return View(model);
        }

        var vehicle = model.UserVehicles.FirstOrDefault(v => v.VehicleId == model.VehicleId);
        if (vehicle == null)
        {
            ModelState.AddModelError(nameof(model.VehicleId), "Please select one of your registered vehicles.");
            return View(model);
        }

        try
        {
            var spaces = await _availabilityService.GetAvailableSpacesAsync(
                model.FacilityId, vehicle.VehicleType, model.StartTime, model.EndTime);

            model.AvailableSpaces = spaces.ToList();
            model.HasSearched = true;

            if (model.AvailableSpaces.Count > 0)
            {
                var estimate = await _billingService.CalculateFeeAsync(
                    model.FacilityId, vehicle.VehicleType, model.StartTime, model.EndTime, model.DiscountCode);
                model.EstimatedTotal = estimate.TotalAmount;
                model.PricingBreakdown = estimate.BreakdownSummary +
                    (estimate.DiscountAmount > 0 ? $" | Discount: -{estimate.DiscountAmount:N2}" : "") +
                    (estimate.TaxAmount > 0 ? $" | Tax: +{estimate.TaxAmount:N2}" : "");
            }
        }
        catch (ParkingDomainException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
        }

        return View(model);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(ReservationSearchViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var reservation = await _reservationService.CreateReservationAsync(
                user.Id,
                user.FullName,
                model.FacilityId,
                model.VehicleId,
                model.StartTime,
                model.EndTime,
                model.AllocationMode,
                model.PreferredSpaceId,
                model.DiscountCode);

            TempData["Success"] = $"Reservation confirmed! Booking Reference: {reservation.BookingReference}";
            return RedirectToAction(nameof(Details), new { id = reservation.ReservationId });
        }
        catch (ParkingDomainException ex)
        {
            TempData["Error"] = ex.Message;
            await PopulateSearchLookupsAsync(model);
            return View("Search", model);
        }
    }

    public async Task<IActionResult> Details(int id)
    {
        var reservation = await _context.Reservations
            .AsNoTracking()
            .Include(r => r.Customer)
            .Include(r => r.Vehicle)
            .Include(r => r.Space)
                .ThenInclude(s => s!.Zone)
                    .ThenInclude(z => z!.Facility)
            .Include(r => r.StatusHistory.OrderByDescending(h => h.ChangedAt))
            .Include(r => r.ParkingSession)
            .Include(r => r.Payments)
                .ThenInclude(p => p.Invoice)
            .FirstOrDefaultAsync(r => r.ReservationId == id);

        if (reservation == null) return NotFound();

        var userId = _userManager.GetUserId(User);
        var isStaff = User.IsInRole(AppRoles.Operator) || User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.SuperAdmin);
        if (!isStaff && reservation.CustomerId != userId)
            return Forbid();

        return View(reservation);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? reason)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isManagerOrAdmin = User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.SuperAdmin);
        try
        {
            await _reservationService.CancelReservationAsync(id, user.Id, user.FullName, isManagerOrAdmin, reason);
            TempData["Success"] = "Reservation cancelled successfully.";
        }
        catch (Exception ex) when (ex is ParkingDomainException or InvalidOperationException or UnauthorizedAccessException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(
        int id,
        PaymentMethod method,
        string? accountDetail,
        bool simulateFailure = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        try
        {
            var (_, invoice) = await _billingService.PayReservationByCustomerAsync(
                id, user.Id, user.FullName, method, accountDetail, simulateFailure);

            TempData["Success"] = $"Payment successful! Invoice {invoice.InvoiceNumber} (PKR {invoice.Total:N2}) has been issued.";
            return RedirectToAction("Details", "Invoices", new { id = invoice.InvoiceId });
        }
        catch (Exception ex) when (ex is ParkingDomainException or UnauthorizedAccessException)
        {
            TempData["Error"] = ex.Message;
            return RedirectToAction(nameof(Details), new { id });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Extend(int id, int extraHours)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var isManagerOrAdmin = User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.SuperAdmin);
        try
        {
            var updated = await _reservationService.ExtendReservationAsync(id, extraHours, user.Id, user.FullName, isManagerOrAdmin);
            TempData["Success"] = $"Reservation extended by +{extraHours} hr(s) until {updated.EndTime:g}.";
        }
        catch (Exception ex) when (ex is ParkingDomainException or UnauthorizedAccessException)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitReview(int reservationId, int rating, string? comment)
    {
        var userId = _userManager.GetUserId(User)!;
        var reservation = await _context.Reservations
            .Include(r => r.Space).ThenInclude(s => s!.Zone)
            .FirstOrDefaultAsync(r => r.ReservationId == reservationId && r.CustomerId == userId);

        if (reservation == null || reservation.Status != ReservationStatus.Completed)
        {
            TempData["Error"] = "You can only review a completed reservation.";
            return RedirectToAction(nameof(Details), new { id = reservationId });
        }

        if (await _context.FacilityReviews.AnyAsync(r => r.ReservationId == reservationId))
        {
            TempData["Error"] = "You have already submitted a review for this visit.";
            return RedirectToAction(nameof(Details), new { id = reservationId });
        }

        var facilityId = reservation.Space?.Zone?.FacilityId ?? 0;
        if (facilityId > 0)
        {
            _context.FacilityReviews.Add(new FacilityReview
            {
                FacilityId = facilityId,
                CustomerId = userId,
                ReservationId = reservationId,
                Rating = Math.Clamp(rating, 1, 5),
                Comment = comment?.Trim(),
                CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();
            TempData["Success"] = "Thank you for rating this parking facility!";
        }

        return RedirectToAction(nameof(Details), new { id = reservationId });
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> JoinWaitlist(int facilityId, int vehicleId, DateTime startTime, DateTime endTime)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicle = await _context.Vehicles.AsNoTracking()
            .FirstOrDefaultAsync(v => v.VehicleId == vehicleId && v.OwnerUserId == userId && v.IsActive);

        if (vehicle == null || endTime <= startTime)
        {
            TempData["Error"] = "Please select a valid vehicle and time slot to join the waitlist.";
            return RedirectToAction(nameof(Search), new { facilityId });
        }

        _context.WaitlistEntries.Add(new WaitlistEntry
        {
            UserId = userId,
            FacilityId = facilityId,
            VehicleType = vehicle.VehicleType,
            DesiredStart = startTime,
            DesiredEnd = endTime,
            IsNotified = false,
            CreatedAt = DateTime.Now
        });
        await _context.SaveChangesAsync();

        TempData["Success"] = "You're on the waitlist! We will notify you instantly if a compatible bay opens up for that slot.";
        return RedirectToAction("Index", "Profile");
    }

    private async Task PopulateSearchLookupsAsync(ReservationSearchViewModel model)
    {
        var userId = _userManager.GetUserId(User)!;
        model.Facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Name)
            .ToListAsync();

        model.UserVehicles = await _context.Vehicles
            .AsNoTracking()
            .Where(v => v.OwnerUserId == userId && v.IsActive)
            .OrderBy(v => v.RegistrationNumber)
            .ToListAsync();
    }
}
