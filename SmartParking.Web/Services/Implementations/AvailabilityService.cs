using Microsoft.EntityFrameworkCore;
using SmartParking.Web.Data;
using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Exceptions;
using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Services.Implementations;

public class AvailabilityService : IAvailabilityService
{
    private readonly ApplicationDbContext _context;

    private static readonly ReservationStatus[] BlockingReservationStatuses =
    [
        ReservationStatus.Pending,
        ReservationStatus.Confirmed,
        ReservationStatus.CheckedIn
    ];

    private static readonly MaintenanceStatus[] BlockingMaintenanceStatuses =
    [
        MaintenanceStatus.Scheduled,
        MaintenanceStatus.InProgress
    ];

    public AvailabilityService(ApplicationDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Half-open interval [Start, End): overlaps iff existingStart < requestedEnd && existingEnd > requestedStart.
    /// </summary>
    public bool IntervalsOverlap(DateTime existingStart, DateTime existingEnd, DateTime requestedStart, DateTime requestedEnd)
    {
        return existingStart < requestedEnd && existingEnd > requestedStart;
    }

    public async Task<IReadOnlyList<ParkingSpace>> GetAvailableSpacesAsync(
        int facilityId,
        VehicleType vehicleType,
        DateTime requestedStart,
        DateTime requestedEnd)
    {
        ValidateInterval(requestedStart, requestedEnd);

        var facility = await _context.ParkingFacilities
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.FacilityId == facilityId && f.IsActive);

        if (facility == null)
        {
            return Array.Empty<ParkingSpace>();
        }

        var turnaround = TimeSpan.FromMinutes(facility.TurnaroundMinutes);
        var bufferedStart = requestedStart - turnaround;
        var bufferedEnd = requestedEnd + turnaround;

        var candidateSpaces = await _context.ParkingSpaces
            .AsNoTracking()
            .Include(s => s.Zone)
            .Where(s =>
                s.IsActive &&
                s.SpaceStatus == SpaceStatus.Active &&
                s.VehicleType == vehicleType &&
                s.Zone != null &&
                s.Zone.IsActive &&
                s.Zone.FacilityId == facilityId)
            .OrderBy(s => s.Zone!.ZoneName)
            .ThenBy(s => s.SpaceCode)
            .ToListAsync();

        if (candidateSpaces.Count == 0)
        {
            return candidateSpaces;
        }

        var spaceIds = candidateSpaces.Select(s => s.SpaceId).ToList();

        // 1. Overlapping blocking reservations
        var blockedByReservation = await _context.Reservations
            .AsNoTracking()
            .Where(r =>
                spaceIds.Contains(r.SpaceId) &&
                BlockingReservationStatuses.Contains(r.Status) &&
                r.StartTime < bufferedEnd &&
                r.EndTime > bufferedStart)
            .Select(r => r.SpaceId)
            .Distinct()
            .ToListAsync();

        // 2. Overlapping maintenance windows
        var blockedByMaintenance = await _context.MaintenanceRecords
            .AsNoTracking()
            .Where(m =>
                spaceIds.Contains(m.SpaceId) &&
                BlockingMaintenanceStatuses.Contains(m.Status) &&
                m.StartTime < requestedEnd &&
                m.EndTime > requestedStart)
            .Select(m => m.SpaceId)
            .Distinct()
            .ToListAsync();

        // 3. Active parking sessions (if session has no exit yet, it blocks current/overlapping slots)
        var now = DateTime.Now;
        var blockedByActiveSession = await _context.ParkingSessions
            .AsNoTracking()
            .Where(ps =>
                spaceIds.Contains(ps.SpaceId) &&
                ps.SessionStatus == SessionStatus.Active &&
                ps.EntryTime < requestedEnd &&
                (ps.ExitTime ?? (now > requestedStart ? now.AddHours(1) : requestedStart.AddMinutes(1))) > requestedStart)
            .Select(ps => ps.SpaceId)
            .Distinct()
            .ToListAsync();

        var blockedSet = blockedByReservation
            .Concat(blockedByMaintenance)
            .Concat(blockedByActiveSession)
            .ToHashSet();

        return candidateSpaces.Where(s => !blockedSet.Contains(s.SpaceId)).ToList();
    }

    public async Task<bool> IsSpaceAvailableAsync(
        int spaceId,
        DateTime requestedStart,
        DateTime requestedEnd,
        int? excludeReservationId = null)
    {
        ValidateInterval(requestedStart, requestedEnd);

        var space = await _context.ParkingSpaces
            .AsNoTracking()
            .Include(s => s.Zone)
                .ThenInclude(z => z!.Facility)
            .FirstOrDefaultAsync(s => s.SpaceId == spaceId);

        if (space == null || !space.IsActive || space.SpaceStatus != SpaceStatus.Active ||
            space.Zone == null || !space.Zone.IsActive ||
            space.Zone.Facility == null || !space.Zone.Facility.IsActive)
        {
            return false;
        }

        var turnaround = TimeSpan.FromMinutes(space.Zone.Facility.TurnaroundMinutes);
        var bufferedStart = requestedStart - turnaround;
        var bufferedEnd = requestedEnd + turnaround;

        bool hasOverlappingReservation = await _context.Reservations
            .AsNoTracking()
            .AnyAsync(r =>
                r.SpaceId == spaceId &&
                (!excludeReservationId.HasValue || r.ReservationId != excludeReservationId.Value) &&
                BlockingReservationStatuses.Contains(r.Status) &&
                r.StartTime < bufferedEnd &&
                r.EndTime > bufferedStart);

        if (hasOverlappingReservation) return false;

        bool hasOverlappingMaintenance = await _context.MaintenanceRecords
            .AsNoTracking()
            .AnyAsync(m =>
                m.SpaceId == spaceId &&
                BlockingMaintenanceStatuses.Contains(m.Status) &&
                m.StartTime < requestedEnd &&
                m.EndTime > requestedStart);

        if (hasOverlappingMaintenance) return false;

        bool hasActiveSessionConflict = await _context.ParkingSessions
            .AsNoTracking()
            .AnyAsync(ps =>
                ps.SpaceId == spaceId &&
                ps.SessionStatus == SessionStatus.Active &&
                ps.EntryTime < requestedEnd);

        return !hasActiveSessionConflict;
    }

    private static void ValidateInterval(DateTime start, DateTime end)
    {
        if (end <= start)
        {
            throw new InvalidTimeRangeException("End time must be strictly later than start time.");
        }
    }
}
