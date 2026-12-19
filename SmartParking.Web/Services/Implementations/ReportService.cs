using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Services.Implementations;

public class ReportService : IReportService
{
    private readonly ApplicationDbContext _context;

    public ReportService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<ManagerReportSummary> GetManagerReportSummaryAsync()
    {
        var facilities = await _context.ParkingFacilities
            .AsNoTracking()
            .Include(f => f.Zones)
                .ThenInclude(z => z.Spaces)
            .Where(f => f.IsActive)
            .ToListAsync();

        var activeSessionSpaceIds = await _context.ParkingSessions
            .AsNoTracking()
            .Where(s => s.SessionStatus == SessionStatus.Active)
            .Select(s => s.SpaceId)
            .ToListAsync();

        var occupiedSet = activeSessionSpaceIds.ToHashSet();

        var facilityReports = facilities.Select(f =>
        {
            var spaces = f.Zones.SelectMany(z => z.Spaces).Where(s => s.IsActive).ToList();
            int total = spaces.Count;
            int active = spaces.Count(s => s.SpaceStatus == SpaceStatus.Active);
            int maintenance = spaces.Count(s => s.SpaceStatus == SpaceStatus.Maintenance);
            int occupied = spaces.Count(s => occupiedSet.Contains(s.SpaceId));
            double pct = active > 0 ? Math.Round((double)occupied / active * 100.0, 1) : 0.0;

            return new FacilityOccupancyReport(f.FacilityId, f.Name, total, active, maintenance, occupied, pct);
        }).ToList();

        var today = DateTime.Today;
        var tomorrow = today.AddDays(1);

        var confirmedToday = await _context.Reservations
            .CountAsync(r => r.StartTime >= today && r.StartTime < tomorrow &&
                             (r.Status == ReservationStatus.Confirmed || r.Status == ReservationStatus.CheckedIn));

        var paidPayments = await _context.Payments
            .AsNoTracking()
            .Where(p => p.PaymentStatus == PaymentStatus.Paid)
            .ToListAsync();

        decimal totalRevenue = paidPayments.Sum(p => p.Amount);
        decimal todayRevenue = paidPayments
            .Where(p => p.PaidAt >= today && p.PaidAt < tomorrow)
            .Sum(p => p.Amount);

        // Last 7 days revenue & bookings
        var start7 = today.AddDays(-6);
        var recentReservations = await _context.Reservations
            .AsNoTracking()
            .Where(r => r.CreatedAt >= start7)
            .Select(r => r.CreatedAt.Date)
            .ToListAsync();

        var last7Days = Enumerable.Range(0, 7)
            .Select(offset =>
            {
                var date = start7.AddDays(offset);
                var rev = paidPayments.Where(p => p.PaidAt.Date == date).Sum(p => p.Amount);
                var count = recentReservations.Count(d => d == date);
                return new DailyRevenuePoint(date.ToString("MMM dd"), rev, count);
            })
            .ToList();

        var statusCounts = await _context.Reservations
            .AsNoTracking()
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key.ToString(), Count = g.Count() })
            .ToDictionaryAsync(x => x.Status, x => x.Count);

        return new ManagerReportSummary(
            TotalFacilities: facilities.Count,
            TotalSpaces: facilityReports.Sum(f => f.TotalSpaces),
            ActiveSessions: activeSessionSpaceIds.Count,
            ConfirmedReservationsToday: confirmedToday,
            TotalRevenue: totalRevenue,
            TodayRevenue: todayRevenue,
            FacilityOccupancies: facilityReports,
            Last7DaysRevenue: last7Days,
            ReservationsByStatus: statusCounts);
    }
}
