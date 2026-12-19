using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Models.ViewModels;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly INotificationService _notificationService;
    private readonly IReportService _reportService;

    public DashboardController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        INotificationService notificationService,
        IReportService reportService)
    {
        _context = context;
        _userManager = userManager;
        _notificationService = notificationService;
        _reportService = reportService;
    }

    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(AppRoles.SuperAdmin) || User.IsInRole(AppRoles.Manager))
            return RedirectToAction(nameof(Manager));

        if (User.IsInRole(AppRoles.Operator))
            return RedirectToAction("Index", "Operator");

        return await Customer();
    }

    [Authorize(Roles = $"{AppRoles.Customer},{AppRoles.SuperAdmin}")]
    public async Task<IActionResult> Customer()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var vehiclesCount = await _context.Vehicles.CountAsync(v => v.OwnerUserId == user.Id && v.IsActive);
        var activeReservations = await _context.Reservations
            .AsNoTracking()
            .Include(r => r.Vehicle)
            .Include(r => r.Space).ThenInclude(s => s!.Zone).ThenInclude(z => z!.Facility)
            .Where(r => r.CustomerId == user.Id &&
                        (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn))
            .OrderBy(r => r.StartTime)
            .ToListAsync();

        var completedCount = await _context.Reservations
            .CountAsync(r => r.CustomerId == user.Id && r.Status == ReservationStatus.Completed);

        var invoices = await _context.Invoices
            .AsNoTracking()
            .Include(i => i.Payment).ThenInclude(p => p!.Reservation)
            .Where(i => i.Payment != null && i.Payment.Reservation != null && i.Payment.Reservation.CustomerId == user.Id)
            .OrderByDescending(i => i.IssuedAt)
            .Take(5)
            .ToListAsync();

        var notifications = await _notificationService.GetUserNotificationsAsync(user.Id, 10);
        var unreadCount = await _notificationService.GetUnreadCountAsync(user.Id);

        var vm = new CustomerDashboardViewModel
        {
            CustomerName = user.FullName,
            VehicleCount = vehiclesCount,
            ActiveReservationsCount = activeReservations.Count,
            CompletedBookingsCount = completedCount,
            UnreadNotificationsCount = unreadCount,
            UpcomingReservations = activeReservations,
            RecentInvoices = invoices,
            Notifications = notifications.ToList()
        };

        return View("Customer", vm);
    }

    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.SuperAdmin}")]
    public async Task<IActionResult> Manager()
    {
        var summary = await _reportService.GetManagerReportSummaryAsync();
        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Include(f => f.Zones).ThenInclude(z => z.Spaces)
            .OrderBy(f => f.Name)
            .ToListAsync();

        var maintenance = await _context.MaintenanceRecords
            .AsNoTracking()
            .Include(m => m.Space).ThenInclude(s => s!.Zone).ThenInclude(z => z!.Facility)
            .Where(m => m.Status == MaintenanceStatus.Scheduled || m.Status == MaintenanceStatus.InProgress)
            .OrderBy(m => m.StartTime)
            .Take(10)
            .ToListAsync();

        var vm = new ManagerDashboardViewModel
        {
            Summary = summary,
            Facilities = facilities,
            ActiveMaintenance = maintenance
        };

        return View("Manager", vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllNotificationsRead()
    {
        var userId = _userManager.GetUserId(User)!;
        await _notificationService.MarkAllAsReadAsync(userId);
        return RedirectToAction(nameof(Customer));
    }

    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.SuperAdmin}")]
    public async Task<IActionResult> ExportRevenueCsv()
    {
        var invoices = await _context.Invoices
            .AsNoTracking()
            .Include(i => i.Payment).ThenInclude(p => p!.Reservation).ThenInclude(r => r!.Customer)
            .Include(i => i.Payment).ThenInclude(p => p!.Session).ThenInclude(s => s!.Vehicle)
            .OrderByDescending(i => i.IssuedAt)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("InvoiceNumber,IssuedAt,Customer,VehiclePlate,PaymentMethod,Subtotal,Discount,Tax,Total");
        foreach (var inv in invoices)
        {
            var customer = (inv.Payment?.Reservation?.Customer?.FullName ?? "Walk-In").Replace(",", " ");
            var plate = inv.Payment?.Session?.Vehicle?.RegistrationNumber ?? "-";
            sb.AppendLine($"{inv.InvoiceNumber},{inv.IssuedAt:yyyy-MM-dd HH:mm},{customer},{plate},{inv.Payment?.Method},{inv.Subtotal:F2},{inv.Discount:F2},{inv.Tax:F2},{inv.Total:F2}");
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"SmartParking_Revenue_{DateTime.Now:yyyyMMdd}.csv");
    }

    [Authorize(Roles = $"{AppRoles.Manager},{AppRoles.SuperAdmin}")]
    public async Task<IActionResult> ExportBookingsCsv()
    {
        var reservations = await _context.Reservations
            .AsNoTracking()
            .Include(r => r.Customer)
            .Include(r => r.Vehicle)
            .Include(r => r.Space).ThenInclude(s => s!.Zone).ThenInclude(z => z!.Facility)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        var sb = new StringBuilder();
        sb.AppendLine("BookingReference,Customer,VehiclePlate,Facility,SpaceCode,StartTime,EndTime,Status,EstimatedAmount");
        foreach (var r in reservations)
        {
            var customer = (r.Customer?.FullName ?? "").Replace(",", " ");
            var facility = (r.Space?.Zone?.Facility?.Name ?? "").Replace(",", " ");
            sb.AppendLine($"{r.BookingReference},{customer},{r.Vehicle?.RegistrationNumber},{facility},{r.Space?.SpaceCode},{r.StartTime:yyyy-MM-dd HH:mm},{r.EndTime:yyyy-MM-dd HH:mm},{r.Status},{r.EstimatedAmount:F2}");
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"SmartParking_Bookings_{DateTime.Now:yyyyMMdd}.csv");
    }
}
