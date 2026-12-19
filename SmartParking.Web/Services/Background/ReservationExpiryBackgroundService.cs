using SmartParking.Web.Services.Interfaces;

namespace SmartParking.Web.Services.Background;

/// <summary>
/// Hosted background worker that periodically expires overdue reservations
/// whose arrival grace window has elapsed without check-in.
/// Demonstrates IHostedService / BackgroundService & async scheduling.
/// </summary>
public class ReservationExpiryBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ReservationExpiryBackgroundService> _logger;
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    public ReservationExpiryBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<ReservationExpiryBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Short initial delay so startup migrations complete cleanly
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var reservationService = scope.ServiceProvider.GetRequiredService<IReservationService>();
                var expiredCount = await reservationService.ExpireOverdueReservationsAsync(graceMinutes: 30);
                if (expiredCount > 0)
                {
                    _logger.LogInformation("Background worker expired {Count} overdue reservation(s).", expiredCount);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogError(ex, "Error in ReservationExpiryBackgroundService.");
            }

            await Task.Delay(Interval, stoppingToken);
        }
    }
}
