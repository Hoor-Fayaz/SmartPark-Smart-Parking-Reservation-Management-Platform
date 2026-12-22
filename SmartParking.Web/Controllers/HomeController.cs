using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models;

namespace SmartParking.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _context;

    public HomeController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Include(f => f.Zones).ThenInclude(z => z.Spaces)
            .Include(f => f.PricingRules)
            .Include(f => f.Reviews)
            .Where(f => f.IsActive)
            .ToListAsync();

        return View(facilities);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
