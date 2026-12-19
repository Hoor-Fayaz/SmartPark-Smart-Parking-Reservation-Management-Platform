using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;

namespace SmartParking.Web.Controllers;

[Authorize]
public class InvoicesController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public InvoicesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var userId = _userManager.GetUserId(User)!;
        var isStaff = User.IsInRole(AppRoles.Operator) || User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.SuperAdmin);

        var query = _context.Invoices
            .AsNoTracking()
            .Include(i => i.Payment)
                .ThenInclude(p => p!.Reservation)
                    .ThenInclude(r => r!.Customer)
            .Include(i => i.Payment)
                .ThenInclude(p => p!.Session)
                    .ThenInclude(s => s!.Vehicle)
            .AsQueryable();

        if (!isStaff)
        {
            query = query.Where(i => i.Payment != null && i.Payment.Reservation != null && i.Payment.Reservation.CustomerId == userId);
        }

        var invoices = await query.OrderByDescending(i => i.IssuedAt).Take(100).ToListAsync();
        return View(invoices);
    }

    public async Task<IActionResult> Details(int id)
    {
        var invoice = await _context.Invoices
            .AsNoTracking()
            .Include(i => i.Payment)
                .ThenInclude(p => p!.Reservation)
                    .ThenInclude(r => r!.Customer)
            .Include(i => i.Payment)
                .ThenInclude(p => p!.Session)
                    .ThenInclude(s => s!.Vehicle)
            .Include(i => i.Payment)
                .ThenInclude(p => p!.Session)
                    .ThenInclude(s => s!.Space)
                        .ThenInclude(sp => sp!.Zone)
                            .ThenInclude(z => z!.Facility)
            .FirstOrDefaultAsync(i => i.InvoiceId == id);

        if (invoice == null) return NotFound();

        var userId = _userManager.GetUserId(User)!;
        var isStaff = User.IsInRole(AppRoles.Operator) || User.IsInRole(AppRoles.Manager) || User.IsInRole(AppRoles.SuperAdmin);
        if (!isStaff && invoice.Payment?.Reservation?.CustomerId != userId)
            return Forbid();

        return View(invoice);
    }
}
