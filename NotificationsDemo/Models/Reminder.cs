namespace NotificationsDemo.Models;

public class Reminder
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? SentAt { get; set; }
    public DateTimeOffset? DoneAt { get; set; }
}

public record CreateReminderRequest(int UserId, string? Text, int InSeconds);

public record CreateReminderResponse(int Id, DateTimeOffset DueAt);

public record ReminderResponse(
    int Id,
    int UserId,
    string Text,
    DateTimeOffset DueAt,
    DateTimeOffset? SentAt,
    DateTimeOffset? DoneAt,
    string Status
);