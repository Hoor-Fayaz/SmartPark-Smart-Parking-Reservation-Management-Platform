using SmartParking.Web.Models.Entities;
using SmartParking.Web.Models.Enums;
using SmartParking.Web.Services.Strategies;

namespace SmartParking.Web.Services.Interfaces;

public interface IAuditService
{
    Task LogAsync(string? userId, string? userName, string action, string entityName, string entityId, string? details = null);
}

public interface INotificationService
{
    Task NotifyAsync(string userId, string title, string message);
    Task<IReadOnlyList<Notification>> GetUserNotificationsAsync(string userId, int take = 20);
    Task<int> GetUnreadCountAsync(string userId);
    Task MarkAsReadAsync(int notificationId, string userId);
    Task MarkAllAsReadAsync(string userId);
}

public interface IAvailabilityService
{
    /// <summary>
    /// Half-open interval overlap rule: existingStart < requestedEnd && existingEnd > requestedStart.
    /// </summary>
    bool IntervalsOverlap(DateTime existingStart, DateTime existingEnd, DateTime requestedStart, DateTime requestedEnd);

    Task<IReadOnlyList<ParkingSpace>> GetAvailableSpacesAsync(
        int facilityId,
        VehicleType vehicleType,
        DateTime requestedStart,
        DateTime requestedEnd);

    Task<bool> IsSpaceAvailableAsync(
        int spaceId,
        DateTime requestedStart,
        DateTime requestedEnd,
        int? excludeReservationId = null);
}

public interface IBillingService
{
    Task<PricingRule> GetActivePricingRuleAsync(int facilityId, VehicleType vehicleType, DateTime atTime);
    Task<Discount?> ValidateDiscountCodeAsync(string? code, DateTime atTime);
    Task<BillingCalculationResult> CalculateFeeAsync(
        int facilityId,
        VehicleType vehicleType,
        DateTime startTime,
        DateTime endTime,
        string? discountCode = null);

    Task<(Payment Payment, Invoice Invoice)> ProcessSimulatedPaymentAsync(
        int? reservationId,
        int? sessionId,
        BillingCalculationResult calculation,
        PaymentMethod method,
        bool simulateFailure = false);

    Task<(Payment Payment, Invoice Invoice)> PayReservationByCustomerAsync(
        int reservationId,
        string customerId,
        string customerName,
        PaymentMethod method,
        string? paymentAccountInfo = null,
        bool simulateFailure = false);
}

public interface IReservationService
{
    Task<Reservation> CreateReservationAsync(
        string customerId,
        string customerName,
        int facilityId,
        int vehicleId,
        DateTime startTime,
        DateTime endTime,
        AllocationMode allocationMode,
        int? preferredSpaceId = null,
        string? discountCode = null);

    Task CancelReservationAsync(int reservationId, string actingUserId, string actingUserName, bool isAdminOrManager = false, string? reason = null);
    Task<Reservation> ExtendReservationAsync(int reservationId, int extraHours, string actingUserId, string actingUserName, bool isAdminOrManager = false);
    Task<int> ExpireOverdueReservationsAsync(int graceMinutes = 30);
    Task<Reservation?> GetByReferenceAsync(string bookingReference);
}

public interface IParkingSessionService
{
    Task<ParkingSession> CheckInAsync(int reservationId, string operatorUserId, string operatorUserName);
    Task<ParkingSession> WalkInCheckInAsync(int facilityId, string registrationNumber, VehicleType vehicleType, string operatorUserId, string operatorUserName);
    Task<(ParkingSession Session, Payment Payment, Invoice Invoice)> CheckOutAsync(
        int sessionId,
        string operatorUserId,
        string operatorUserName,
        PaymentMethod paymentMethod,
        string? discountCode = null,
        bool simulatePaymentFailure = false);
}

public sealed record FacilityOccupancyReport(
    int FacilityId,
    string FacilityName,
    int TotalSpaces,
    int ActiveSpaces,
    int MaintenanceSpaces,
    int CurrentlyOccupied,
    double OccupancyPercent);

public sealed record DailyRevenuePoint(string DateLabel, decimal Revenue, int Bookings);

public sealed record ManagerReportSummary(
    int TotalFacilities,
    int TotalSpaces,
    int ActiveSessions,
    int ConfirmedReservationsToday,
    decimal TotalRevenue,
    decimal TodayRevenue,
    IReadOnlyList<FacilityOccupancyReport> FacilityOccupancies,
    IReadOnlyList<DailyRevenuePoint> Last7DaysRevenue,
    Dictionary<string, int> ReservationsByStatus);

public interface IReportService
{
    Task<ManagerReportSummary> GetManagerReportSummaryAsync();
}
