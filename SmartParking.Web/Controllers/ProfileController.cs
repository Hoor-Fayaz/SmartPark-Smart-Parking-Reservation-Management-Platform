using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Controllers;

public class ProfileViewModel
{
    [Required, StringLength(120)]
    [Display(Name = "Full Name")]
    public string FullName { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    [Phone]
    [Display(Name = "Phone Number")]
    public string? PhoneNumber { get; set; }

    public string Role { get; set; } = string.Empty;
    public DateTime MemberSince { get; set; }

    public List<FavoriteFacility> Favorites { get; set; } = new();
    public List<WaitlistEntry> WaitlistEntries { get; set; } = new();
    public List<ParkingFacility> AllFacilities { get; set; } = new();
}

[Authorize]
public class ProfileController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IAuditService _auditService;

    public ProfileController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IAuditService auditService)
    {
        _context = context;
        _userManager = userManager;
        _signInManager = signInManager;
        _auditService = auditService;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        var roles = await _userManager.GetRolesAsync(user);
        var favorites = await _context.FavoriteFacilities
            .AsNoTracking()
            .Include(f => f.Facility)
            .Where(f => f.UserId == user.Id)
            .OrderByDescending(f => f.CreatedAt)
            .ToListAsync();

        var waitlist = await _context.WaitlistEntries
            .AsNoTracking()
            .Include(w => w.Facility)
            .Where(w => w.UserId == user.Id)
            .OrderByDescending(w => w.CreatedAt)
            .Take(15)
            .ToListAsync();

        var allFacilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Where(f => f.IsActive)
            .OrderBy(f => f.Name)
            .ToListAsync();

        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber,
            Role = roles.FirstOrDefault() ?? "Customer",
            MemberSince = user.CreatedAt,
            Favorites = favorites,
            WaitlistEntries = waitlist,
            AllFacilities = allFacilities
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateProfile(string fullName, string? phoneNumber)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (string.IsNullOrWhiteSpace(fullName))
        {
            TempData["Error"] = "Full name is required.";
            return RedirectToAction(nameof(Index));
        }

        user.FullName = fullName.Trim();
        user.PhoneNumber = phoneNumber?.Trim();
        await _userManager.UpdateAsync(user);

        await _auditService.LogAsync(user.Id, user.Email, "UpdateProfile", nameof(ApplicationUser), user.Id, "Profile details updated.");
        TempData["Success"] = "Profile updated successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(string currentPassword, string newPassword, string confirmPassword)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (string.IsNullOrWhiteSpace(newPassword) || newPassword != confirmPassword)
        {
            TempData["Error"] = "New password and confirmation do not match.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            TempData["Error"] = string.Join(" ", result.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Index));
        }

        await _signInManager.RefreshSignInAsync(user);
        await _auditService.LogAsync(user.Id, user.Email, "ChangePassword", nameof(ApplicationUser), user.Id, "User changed password.");
        TempData["Success"] = "Password changed successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleFavorite(int facilityId, string? returnUrl = null)
    {
        var userId = _userManager.GetUserId(User)!;
        var existing = await _context.FavoriteFacilities
            .FirstOrDefaultAsync(f => f.UserId == userId && f.FacilityId == facilityId);

        if (existing != null)
        {
            _context.FavoriteFacilities.Remove(existing);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Removed from your favorite facilities.";
        }
        else
        {
            _context.FavoriteFacilities.Add(new FavoriteFacility
            {
                UserId = userId,
                FacilityId = facilityId,
                CreatedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();
            TempData["Success"] = "Added to your favorite facilities!";
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveWaitlist(int id)
    {
        var userId = _userManager.GetUserId(User)!;
        var entry = await _context.WaitlistEntries.FirstOrDefaultAsync(w => w.WaitlistId == id && w.UserId == userId);
        if (entry != null)
        {
            _context.WaitlistEntries.Remove(entry);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Waitlist entry removed.";
        }
        return RedirectToAction(nameof(Index));
    }
}
