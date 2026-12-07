using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Services.WebPush;

/// <summary>How urgently the push service should wake the phone.</summary>
public enum WebPushUrgency
{
    Low,
    Normal,
    High,
}

/// <summary>One push to every device of one account; the text is already final.</summary>
public sealed record WebPushJob(
    string AgentId, string Title, string Body, string? Href, string Tag, WebPushUrgency Urgency, TimeSpan TimeToLive,
    bool Renotify = false)
{
    // keeps text out
    public override string ToString() => $"WebPushJob {{ AgentId = {AgentId} }}";
}

/// <summary>Who may hold a push device, which push services count, and what a push says.</summary>
public static class PushRules
{
    /// <summary>Devices per account; the oldest goes when another one signs up.</summary>
    public const int MaxDevices = 10;

    /// <summary>Characters of the visible text.</summary>
    public const int MaxBodyChars = 300;

    public const int MaxEndpointChars = 1024;

    public static readonly TimeSpan DefaultTimeToLive = TimeSpan.FromHours(12);

    public static readonly TimeSpan DigestTimeToLive = TimeSpan.FromHours(6);

    /// <summary>Title of every applicant push; a category would already be a word outside the fixed texts.</summary>
    public const string ApplicantTitle = "FIB";

    // browser push services
    private static readonly string[] ExactHosts = ["fcm.googleapis.com", "updates.push.services.mozilla.com"];
    private static readonly string[] HostSuffixes = [".push.apple.com", ".notify.windows.com"];

    /// <summary>Active agents and partners without supervision, and applicants; never the demo account.</summary>
    public static bool MayHold(string agentId, AgentStatus status, bool isTeamLead)
        => agentId != DemoIdentity.AgentId
           && ((status == AgentStatus.Active && !isTeamLead) || status == AgentStatus.Applicant);

    public static bool MayHold(Agent agent) => MayHold(agent.Id, agent.Status, agent.IsTeamLead);

    /// <summary>Https on the default port to a known push service; anything else could aim the server inwards.</summary>
    public static bool IsAllowedEndpoint(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint) || endpoint.Length > MaxEndpointChars
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || !uri.IsDefaultPort || uri.UserInfo.Length > 0
            || uri.HostNameType != UriHostNameType.Dns)
        {
            return false;
        }
        var host = uri.IdnHost.ToLowerInvariant();
        return ExactHosts.Contains(host) || HostSuffixes.Any(s => host.EndsWith(s, StringComparison.Ordinal) && host.Length > s.Length);
    }

    /// <summary>A base64url key of exactly this many bytes.</summary>
    public static bool IsValidKey(string? value, int bytes)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 120)
        {
            return false;
        }
        var trimmed = value.TrimEnd('=');
        if (!Base64Url.IsValid(trimmed, out var length))
        {
            return false;
        }
        return length == bytes;
    }

    /// <summary>Lower-case hex SHA-256 of the endpoint; push.js computes the same.</summary>
    public static string Hash(string endpoint)
        => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(endpoint)));

    /// <summary>A hash as stored: 64 lower-case hex digits.</summary>
    public static bool IsHash(string? value)
        => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    /// <summary>"Android · Chrome" and the like, from the user agent; display only.</summary>
    public static string DeviceName(string? userAgent)
    {
        var ua = userAgent ?? string.Empty;
        var system = ua.Contains("iPhone", StringComparison.Ordinal) ? "iPhone"
            : ua.Contains("iPad", StringComparison.Ordinal) ? "iPad"
            : ua.Contains("Android", StringComparison.Ordinal) ? "Android"
            : ua.Contains("Windows", StringComparison.Ordinal) ? "Windows"
            : ua.Contains("Mac OS", StringComparison.Ordinal) ? "Mac"
            : ua.Contains("Linux", StringComparison.Ordinal) ? "Linux"
            : "Gerät";
        // Edge says Chrome
        var browser = ua.Contains("Edg", StringComparison.Ordinal) ? "Edge"
            : ua.Contains("OPR", StringComparison.Ordinal) ? "Opera"
            : ua.Contains("SamsungBrowser", StringComparison.Ordinal) ? "Samsung Internet"
            : ua.Contains("Firefox", StringComparison.Ordinal) || ua.Contains("FxiOS", StringComparison.Ordinal) ? "Firefox"
            : ua.Contains("Chrome", StringComparison.Ordinal) || ua.Contains("CriOS", StringComparison.Ordinal) ? "Chrome"
            : ua.Contains("Safari", StringComparison.Ordinal) ? "Safari"
            : "Browser";
        return $"{system} · {browser}";
    }

    /// <summary>"FIB · Erwähnung": the category, never the record.</summary>
    public static string Title(NotificationType type) => $"FIB · {NotificationTypeDisplay.Name(type)}";

    /// <summary>The text as shown, cut at <see cref="MaxBodyChars"/>.</summary>
    public static string Body(string? text)
    {
        var plain = (text ?? string.Empty).Trim();
        return plain.Length <= MaxBodyChars ? plain : plain[..(MaxBodyChars - 1)].TrimEnd() + "…";
    }

    /// <summary>A path on this site or null; the service worker opens nothing else.</summary>
    public static string? Link(string? href)
    {
        var path = href?.Trim();
        return path is { Length: > 0 and <= 512 } && path[0] == '/'
               && !path.StartsWith("//", StringComparison.Ordinal) && !path.Contains('\\')
            ? path
            : null;
    }

    /// <summary>Category and target: a newer push for the same thing replaces the older one on the phone.</summary>
    public static string Tag(NotificationType type, string? href) => $"{type}:{Link(href) ?? "-"}";

    /// <summary>The personnel file push names the kind of entry, never its reason.</summary>
    public static string PersonnelEntryText(string kindLabel) => $"Neuer Eintrag in deiner Personalakte: {kindLabel.Trim()}.";

    /// <summary>Until the alarm closes, never past the longest alarm.</summary>
    public static TimeSpan AlarmTimeToLive(DateTime? expiryUtc, DateTime nowUtc)
    {
        var left = expiryUtc is { } expiry ? expiry - nowUtc : TimeSpan.FromMinutes(EmergencyAlarmRules.DefaultMinutes);
        var max = TimeSpan.FromMinutes(EmergencyAlarmRules.MaxMinutes);
        return left < TimeSpan.FromMinutes(1) ? TimeSpan.FromMinutes(1) : left > max ? max : left;
    }

    /// <summary>The usual push for a bell row.</summary>
    public static WebPushJob ForBell(string agentId, NotificationType type, string title, string? href)
        => new(agentId, Title(type), Body(title), Link(href), Tag(type, href), WebPushUrgency.Normal, DefaultTimeToLive);

    /// <summary>The alarm wakes the phone and rings again on a re-ping of the same alarm.</summary>
    public static WebPushJob ForAlarm(string agentId, string title, string? href, TimeSpan timeToLive)
        => new(agentId, Title(NotificationType.EmergencyAlarm), Body(title), Link(href),
            Tag(NotificationType.EmergencyAlarm, href), WebPushUrgency.High, timeToLive, Renotify: true);

    /// <summary>The applicant's fixed sentence and portal route, nothing else.</summary>
    public static WebPushJob ForApplicant(string agentId, ApplicantDmEvent applicantEvent)
    {
        var (text, route) = ApplicantDmTexts.For(applicantEvent);
        return new(agentId, ApplicantTitle, text, Link(route), $"Bewerbung:{route}", WebPushUrgency.Normal, DefaultTimeToLive);
    }

    /// <summary>Counts only, like the Discord digest.</summary>
    public static WebPushJob ForDigest(string agentId, string counts, string href)
        => new(agentId, Title(NotificationType.PingDigest), Body($"Tagesüberblick: {counts}"), Link(href),
            Tag(NotificationType.PingDigest, href), WebPushUrgency.Low, DigestTimeToLive);
}
