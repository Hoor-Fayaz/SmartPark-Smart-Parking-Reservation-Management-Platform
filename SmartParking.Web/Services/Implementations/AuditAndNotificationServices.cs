using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Services.Implementations;

public class AuditService : IAuditService
{
    private readonly ApplicationDbContext _context;

    public AuditService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task LogAsync(string? userId, string? userName, string action, string entityName, string entityId, string? details = null)
    {
        _context.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            UserName = userName ?? "System",
            Action = action,
            EntityName = entityName,
            EntityId = entityId,
            Timestamp = DateTime.Now,
            Details = details
        });

        await _context.SaveChangesAsync();
    }
}

public class NotificationService : INotificationService
{
    private readonly ApplicationDbContext _context;

    public NotificationService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task NotifyAsync(string userId, string title, string message)
    {
        _context.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            CreatedAt = DateTime.Now,
            IsRead = false
        });
        await _context.SaveChangesAsync();
    }

    public async Task<IReadOnlyList<Notification>> GetUserNotificationsAsync(string userId, int take = 20)
    {
        return await _context.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .ToListAsync();
    }

    public async Task<int> GetUnreadCountAsync(string userId)
    {
        return await _context.Notifications
            .CountAsync(n => n.UserId == userId && !n.IsRead);
    }

    public async Task MarkAsReadAsync(int notificationId, string userId)
    {
        var item = await _context.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == notificationId && n.UserId == userId);
        if (item != null && !item.IsRead)
        {
            item.IsRead = true;
            await _context.SaveChangesAsync();
        }
    }

    public async Task MarkAllAsReadAsync(string userId)
    {
        var unread = await _context.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync();
        if (unread.Count > 0)
        {
            foreach (var n in unread) n.IsRead = true;
            await _context.SaveChangesAsync();
        }
    }
}
