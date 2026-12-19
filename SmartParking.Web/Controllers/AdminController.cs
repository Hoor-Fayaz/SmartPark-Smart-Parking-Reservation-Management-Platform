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

[Authorize(Roles = AppRoles.SuperAdmin)]
public class AdminController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;
    private readonly IAuditService _auditService;

    public AdminController(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context,
        IAuditService auditService)
    {
        _userManager = userManager;
        _context = context;
        _auditService = auditService;
    }

    public async Task<IActionResult> Users()
    {
        var users = await _userManager.Users.OrderByDescending(u => u.CreatedAt).ToListAsync();
        var list = new List<AdminUserViewModel>();

        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            list.Add(new AdminUserViewModel
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                Role = roles.FirstOrDefault() ?? "None",
                IsActive = u.IsActive,
                CreatedAt = u.CreatedAt
            });
        }

        return View(list);
    }

    [HttpGet]
    public IActionResult CreateUser() => View(new CreateUserByAdminViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUserByAdminViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        if (!AppRoles.All.Contains(model.Role))
        {
            ModelState.AddModelError(nameof(model.Role), "Invalid role selected.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            EmailConfirmed = true,
            IsActive = true
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, e.Description);
            return View(model);
        }

        await _userManager.AddToRoleAsync(user, model.Role);
        var admin = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(admin?.Id, admin?.Email, "AdminCreateUser", nameof(ApplicationUser), user.Id, $"Email={user.Email}, Role={model.Role}");

        TempData["Success"] = $"User '{user.Email}' created with role '{model.Role}'.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangeRole(string userId, string newRole)
    {
        if (!AppRoles.All.Contains(newRole)) return BadRequest();

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);
        await _userManager.AddToRoleAsync(user, newRole);

        var admin = await _userManager.GetUserAsync(User);
        await _auditService.LogAsync(admin?.Id, admin?.Email, "ChangeUserRole", nameof(ApplicationUser), user.Id, $"Email={user.Email}, NewRole={newRole}");
        TempData["Success"] = $"Role updated to {newRole} for {user.Email}.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleActive(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null) return NotFound();

        var admin = await _userManager.GetUserAsync(User);
        if (admin != null && admin.Id == user.Id)
        {
            TempData["Error"] = "You cannot deactivate your own SuperAdmin account.";
            return RedirectToAction(nameof(Users));
        }

        user.IsActive = !user.IsActive;
        await _userManager.UpdateAsync(user);

        await _auditService.LogAsync(admin?.Id, admin?.Email, "ToggleUserActive", nameof(ApplicationUser), user.Id, $"Email={user.Email}, IsActive={user.IsActive}");
        TempData["Success"] = $"User {user.Email} {(user.IsActive ? "activated" : "deactivated")}.";
        return RedirectToAction(nameof(Users));
    }

    public async Task<IActionResult> AuditLogs(string? search = null)
    {
        var query = _context.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(a =>
                a.Action.Contains(term) ||
                a.EntityName.Contains(term) ||
                (a.UserName != null && a.UserName.Contains(term)) ||
                (a.Details != null && a.Details.Contains(term)));
        }

        var logs = await query.OrderByDescending(a => a.Timestamp).Take(200).ToListAsync();
        ViewBag.Search = search;
        return View(logs);
    }
}
