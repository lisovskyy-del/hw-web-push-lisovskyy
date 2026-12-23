using Microsoft.EntityFrameworkCore;
using NotificationsDemo.Models;

namespace NotificationsDemo.Endpoints;

public static class ReminderEndpoints
{
    public static void MapReminderEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/reminders");

        group.MapPost("/", CreateReminder);
        group.MapGet("/", GetReminders);
        group.MapPost("/{id:int}/snooze", SnoozeReminder);
        group.MapPost("/{id:int}/done", MarkDone);
    }

    // POST /reminders
    private static async Task<IResult> CreateReminder(CreateReminderRequest request, AppDbContext db)
    {
        var text = request.Text?.Trim() ?? string.Empty;
        if (text.Length is < 1 or > 200)
            return Results.BadRequest(new { message = "Текст має містити від 1 до 200 символів." });

        if (request.InSeconds is < 5 or > 86400)
            return Results.BadRequest(new { message = "inSeconds має бути від 5 до 86400." });

        var reminder = new Reminder
        {
            UserId = request.UserId,
            Text = text,
            DueAt = DateTimeOffset.UtcNow.AddSeconds(request.InSeconds)
        };

        db.Reminders.Add(reminder);
        await db.SaveChangesAsync();

        return Results.Created($"/reminders/{reminder.Id}",
            new CreateReminderResponse(reminder.Id, reminder.DueAt));
    }

    // GET /reminders?userId=1
    private static async Task<IResult> GetReminders(int userId, AppDbContext db)
    {
        var reminders = await db.Reminders
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderBy(r => r.DueAt)
            .Select(r => new ReminderResponse(
                r.Id,
                r.UserId,
                r.Text,
                r.DueAt,
                r.SentAt,
                r.DoneAt,
                r.DoneAt != null ? "Done" : r.SentAt != null ? "Sent" : "Pending"))
            .ToListAsync();

        return Results.Ok(reminders);
    }

    // POST /reminders/{id}/snooze
    private static async Task<IResult> SnoozeReminder(
        int id,
        AppDbContext db,
        IConfiguration configuration)
    {
        var reminder = await db.Reminders.FindAsync(id);
        if (reminder is null)
            return Results.NotFound(new { message = $"Нагадування з Id={id} не знайдено." });

        var snoozeSeconds = configuration.GetValue("Reminders:SnoozeSeconds", 300);
        reminder.DueAt = DateTimeOffset.UtcNow.AddSeconds(snoozeSeconds);
        reminder.SentAt = null;

        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    // POST /reminders/{id}/done
    private static async Task<IResult> MarkDone(int id, AppDbContext db)
    {
        var reminder = await db.Reminders.FindAsync(id);
        if (reminder is null)
            return Results.NotFound(new { message = $"Нагадування з Id={id} не знайдено." });

        reminder.DoneAt = DateTimeOffset.UtcNow;

        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}