using Lib.Net.Http.WebPush;
using Microsoft.EntityFrameworkCore;
using NotificationsDemo.Models;

namespace NotificationsDemo.Services;

public class ReminderService(
    IServiceScopeFactory scopeFactory,
    ILogger<ReminderService> logger) : BackgroundService
{
    private const int ReminderTtlSeconds = 600;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await SendDueRemindersAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Відправка нагадувань не вдалася");
            }
        }
    }

    private async Task SendDueRemindersAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var sender = scope.ServiceProvider.GetRequiredService<WebPushSender>();

        var now = DateTimeOffset.UtcNow;

        var due = await db.Reminders
            .Where(r => r.DueAt <= now && r.SentAt == null && r.DoneAt == null)
            .OrderBy(r => r.DueAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        foreach (var reminder in due)
        {
            var payload = new
            {
                reminderId = reminder.Id,
                body = reminder.Text
            };

            await sender.SendAsync(
                reminder.UserId,
                payload,
                timeToLive: ReminderTtlSeconds,
                urgency: PushMessageUrgency.High,
                cancellationToken);

            reminder.SentAt = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}