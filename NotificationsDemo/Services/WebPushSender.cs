using System.Net;
using System.Text.Json;
using Lib.Net.Http.WebPush;
using Microsoft.EntityFrameworkCore;
using NotificationsDemo.Models;

namespace NotificationsDemo.Services;

// Надсилає push на всі пристрої вказаного користувача
public class WebPushSender(AppDbContext db, PushServiceClient client, ILogger<WebPushSender> logger)
{
    public Task SendAsync(Notification notification, CancellationToken cancellationToken)
    {
        var payload = new
        {
            id = notification.Id,
            title = notification.Type,
            body = notification.Message,
            url = notification.ActionUrl ?? "/"
        };

        return SendAsync(
            notification.UserId,
            payload,
            timeToLive: 24 * 60 * 60,
            urgency: PushMessageUrgency.Normal,
            cancellationToken);
    }

    public async Task SendAsync(
        int userId,
        object payload,
        int timeToLive = 24 * 60 * 60,
        PushMessageUrgency urgency = PushMessageUrgency.Normal,
        CancellationToken cancellationToken = default)
    {
        var subscriptions = await db.PushSubscriptions
            .Where(s => s.UserId == userId)
            .ToListAsync(cancellationToken);

        var json = JsonSerializer.Serialize(payload, JsonSerializerOptions.Web);

        var message = new PushMessage(json)
        {
            TimeToLive = timeToLive,
            Urgency = urgency
        };

        foreach (var stored in subscriptions)
        {
            var subscription = new PushSubscription { Endpoint = stored.Endpoint };
            subscription.SetKey(PushEncryptionKeyName.P256DH, stored.P256DH);
            subscription.SetKey(PushEncryptionKeyName.Auth, stored.Auth);

            try
            {
                await client.RequestPushMessageDeliveryAsync(subscription, message, cancellationToken);
                logger.LogInformation("Push прийнято для підписки {Subscription}", stored.Id);
            }
            catch (PushServiceClientException ex)
                when (ex.StatusCode is HttpStatusCode.Gone or HttpStatusCode.NotFound)
            {
                // Підписки більше не існує (SaveChangesAsync викликає caller)
                db.PushSubscriptions.Remove(stored);
                logger.LogInformation("Підписку {Subscription} видалено: {Status}", stored.Id, (int)ex.StatusCode);
            }
            catch (PushServiceClientException ex)
            {
                logger.LogWarning("Підписка {Subscription}: push service відповів {Status}",
                    stored.Id, (int)ex.StatusCode);
            }
        }
    }
}