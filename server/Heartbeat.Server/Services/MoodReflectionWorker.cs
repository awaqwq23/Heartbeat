using Microsoft.EntityFrameworkCore;

namespace Heartbeat.Server.Services;

public sealed class MoodReflectionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<MoodReflectionWorker> logger,
    TimeProvider timeProvider) : BackgroundService
{
    private readonly HashSet<string> _attemptedSlots = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1), timeProvider);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Mood reflection generation tick failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    internal async Task RunOnceAsync(CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<MoodReflectionService>();
        var due = service.CurrentDueSlot(timeProvider.GetUtcNow());
        if (due == null) return;

        var db = scope.ServiceProvider.GetRequiredService<Data.AppDbContext>();
        var devices = await db.Devices.AsNoTracking().Select(d => new { d.OwnerId, d.Id }).ToListAsync(ct);
        foreach (var device in devices)
        {
            var attemptKey = $"{device.OwnerId}:{device.Id}:{due.Value.Date}:{due.Value.Slot}";
            if (_attemptedSlots.Add(attemptKey))
                await service.GenerateAsync(device.OwnerId, device.Id, due.Value.Date, due.Value.Slot, ct);
        }

        if (_attemptedSlots.Count > 1000)
            _attemptedSlots.RemoveWhere(k => !k.Contains(due.Value.Date.ToString(), StringComparison.Ordinal));
    }
}
