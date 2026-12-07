using System.Net;
using Lib.Net.Http.WebPush;
using Lib.Net.Http.WebPush.Authentication;
using Microsoft.Extensions.Options;

namespace NOOSE_Website.Services.WebPush;

/// <summary>Where one push goes.</summary>
public sealed record WebPushTarget(string Endpoint, string P256dh, string Auth)
{
    // keys stay out
    public override string ToString() => "WebPushTarget";
}

/// <summary>What the push service answered; 201 is delivered.</summary>
public sealed record WebPushResult(int StatusCode, TimeSpan? RetryAfter = null)
{
    public bool Delivered => StatusCode is >= 200 and < 300;
}

/// <summary>Sends one encrypted push; a seam so the worker can be tested without a push service.</summary>
public interface IWebPushSender
{
    Task<WebPushResult> SendAsync(WebPushTarget target, string payload, WebPushUrgency urgency, TimeSpan timeToLive,
        CancellationToken cancellationToken);
}

/// <inheritdoc cref="IWebPushSender" />
public sealed class WebPushSender(IHttpClientFactory httpFactory, IOptions<WebPushOptions> options) : IWebPushSender
{
    public const string ClientName = "webpush";

    public async Task<WebPushResult> SendAsync(WebPushTarget target, string payload, WebPushUrgency urgency,
        TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var client = new PushServiceClient(httpFactory.CreateClient(ClientName))
        {
            DefaultAuthentication = new VapidAuthentication(settings.PublicKey, settings.PrivateKey)
            {
                Subject = settings.Subject,
            },
            // the worker retries once
            AutoRetryAfter = false,
        };
        var subscription = new PushSubscription { Endpoint = target.Endpoint };
        subscription.SetKey(PushEncryptionKeyName.P256DH, target.P256dh);
        subscription.SetKey(PushEncryptionKeyName.Auth, target.Auth);
        var message = new PushMessage(payload)
        {
            TimeToLive = (int)Math.Max(60, timeToLive.TotalSeconds),
            Urgency = urgency switch
            {
                WebPushUrgency.High => PushMessageUrgency.High,
                WebPushUrgency.Low => PushMessageUrgency.Low,
                _ => PushMessageUrgency.Normal,
            },
        };

        try
        {
            await client.RequestPushMessageDeliveryAsync(subscription, message, cancellationToken);
            return new WebPushResult((int)HttpStatusCode.Created);
        }
        catch (PushServiceClientException ex)
        {
            var retry = ex.Headers?.RetryAfter is { } after
                ? after.Delta ?? (after.Date is { } date ? date - DateTimeOffset.UtcNow : null)
                : null;
            return new WebPushResult((int)ex.StatusCode, retry);
        }
    }
}
