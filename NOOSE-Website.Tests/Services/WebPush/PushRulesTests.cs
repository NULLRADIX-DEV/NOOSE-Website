using System.Buffers.Text;
using System.Runtime.CompilerServices;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;
using NOOSE_Website.Services.WebPush;

namespace NOOSE_Website.Tests.Services.WebPush;

/// <summary>Who may hold a push device, which push services count, and what a push may say.</summary>
public class PushRulesTests
{
    [Theory]
    [InlineData(AgentStatus.Active, false, true)]
    [InlineData(AgentStatus.Active, true, false)]
    [InlineData(AgentStatus.Applicant, false, true)]
    [InlineData(AgentStatus.Blocked, false, false)]
    [InlineData(AgentStatus.Terminated, false, false)]
    [InlineData(AgentStatus.Civilian, false, false)]
    [InlineData(AgentStatus.Pending, false, false)]
    public void Only_active_agents_and_applicants_hold_a_device(AgentStatus status, bool teamLead, bool expected)
        => Assert.Equal(expected, PushRules.MayHold("a1", status, teamLead));

    [Fact]
    public void A_partner_is_held_like_any_active_agent_until_blocked()
    {
        var partner = Seed.Agent("p1", configure: a => a.PartnerAgency = PartnerAgency.LSPD);
        Assert.True(PushRules.MayHold(partner));
        partner.Status = AgentStatus.Blocked;
        Assert.False(PushRules.MayHold(partner));
    }

    [Fact]
    public void The_demo_account_never_holds_a_device()
        => Assert.False(PushRules.MayHold(DemoIdentity.AgentId, AgentStatus.Active, false));

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc", true)]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc", true)]
    [InlineData("https://web.push.apple.com/QGx", true)]
    [InlineData("https://wns2-db5p.notify.windows.com/w/?token=abc", true)]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc", false)]
    [InlineData("https://fcm.googleapis.com:8443/fcm/send/abc", false)]
    [InlineData("https://localhost/push", false)]
    [InlineData("https://127.0.0.1/push", false)]
    [InlineData("https://[::1]/push", false)]
    [InlineData("https://push.apple.com.evil.example/x", false)]
    [InlineData("https://evilpush.apple.com/x", false)]
    [InlineData("https://.push.apple.com/x", false)]
    [InlineData("https://user@fcm.googleapis.com/x", false)]
    [InlineData("https://example.com/push", false)]
    [InlineData("", false)]
    public void Only_known_push_services_on_https_are_accepted(string endpoint, bool expected)
        => Assert.Equal(expected, PushRules.IsAllowedEndpoint(endpoint));

    [Fact]
    public void An_overlong_endpoint_is_refused()
        => Assert.False(PushRules.IsAllowedEndpoint("https://fcm.googleapis.com/" + new string('a', PushRules.MaxEndpointChars)));

    [Fact]
    public void Keys_must_have_the_exact_length()
    {
        var p256dh = Base64Url.EncodeToString(new byte[65]);
        var auth = Base64Url.EncodeToString(new byte[16]);
        Assert.True(PushRules.IsValidKey(p256dh, 65));
        Assert.True(PushRules.IsValidKey(auth, 16));
        Assert.False(PushRules.IsValidKey(auth, 65));
        Assert.False(PushRules.IsValidKey("nicht*base64", 16));
        Assert.False(PushRules.IsValidKey(null, 16));
    }

    [Fact]
    public void The_hash_is_lower_case_hex_like_push_js()
    {
        var hash = PushRules.Hash("https://fcm.googleapis.com/fcm/send/abc");
        Assert.True(PushRules.IsHash(hash));
        Assert.False(PushRules.IsHash(hash.ToUpperInvariant()));
        Assert.False(PushRules.IsHash("abc"));
    }

    [Theory]
    [InlineData("/personen/1", "/personen/1")]
    [InlineData("//evil.example/x", null)]
    [InlineData("https://evil.example/x", null)]
    [InlineData("/\\evil.example", null)]
    [InlineData("javascript:alert(1)", null)]
    [InlineData(null, null)]
    public void A_link_is_a_path_on_this_site_or_nothing(string? href, string? expected)
        => Assert.Equal(expected, PushRules.Link(href));

    [Fact]
    public void Long_text_is_cut()
    {
        var body = PushRules.Body(new string('x', 500));
        Assert.Equal(PushRules.MaxBodyChars, body.Length);
        Assert.EndsWith("…", body);
    }

    [Fact]
    public void The_title_names_the_category_only()
        => Assert.Equal($"FIB · {NotificationTypeDisplay.Name(NotificationType.Mention)}", PushRules.Title(NotificationType.Mention));

    [Fact]
    public void The_personnel_push_names_the_kind_never_the_reason()
    {
        var job = PushRules.ForBell("a1", NotificationType.PersonnelEntry, PushRules.PersonnelEntryText("Belobigung"), "/personal/a1");
        Assert.Equal("Neuer Eintrag in deiner Personalakte: Belobigung.", job.Body);
    }

    [Theory]
    [InlineData(ApplicantDmEvent.Received)]
    [InlineData(ApplicantDmEvent.TestAssigned)]
    [InlineData(ApplicantDmEvent.TestExpired)]
    [InlineData(ApplicantDmEvent.NewMessage)]
    [InlineData(ApplicantDmEvent.StatusChanged)]
    public void An_applicant_push_carries_only_the_fixed_sentence(ApplicantDmEvent applicantEvent)
    {
        var (text, route) = ApplicantDmTexts.For(applicantEvent);
        var job = PushRules.ForApplicant("b1", applicantEvent);
        Assert.Equal(PushRules.ApplicantTitle, job.Title);
        Assert.Equal(text, job.Body);
        Assert.Equal(route, job.Href);
    }

    [Fact]
    public void The_alarm_lives_until_it_closes_and_never_past_the_longest_alarm()
    {
        var now = new DateTime(2026, 12, 7, 12, 0, 0, DateTimeKind.Utc);
        Assert.Equal(TimeSpan.FromMinutes(20), PushRules.AlarmTimeToLive(now.AddMinutes(20), now));
        Assert.Equal(TimeSpan.FromMinutes(EmergencyAlarmRules.MaxMinutes), PushRules.AlarmTimeToLive(now.AddHours(5), now));
        Assert.Equal(TimeSpan.FromMinutes(1), PushRules.AlarmTimeToLive(now.AddMinutes(-5), now));
        Assert.Equal(TimeSpan.FromMinutes(EmergencyAlarmRules.DefaultMinutes), PushRules.AlarmTimeToLive(null, now));
        var job = PushRules.ForAlarm("a1", "Einsatzalarm", "/einsatzalarme/x", TimeSpan.FromMinutes(20));
        Assert.Equal(WebPushUrgency.High, job.Urgency);
        Assert.True(job.Renotify);
    }

    [Fact]
    public void The_digest_push_is_low_and_short_lived()
    {
        var job = PushRules.ForDigest("a1", "2× Aufgabe", "/benachrichtigungen");
        Assert.Equal(WebPushUrgency.Low, job.Urgency);
        Assert.Equal(PushRules.DigestTimeToLive, job.TimeToLive);
        Assert.Equal("Tagesüberblick: 2× Aufgabe", job.Body);
    }

    [Theory]
    [InlineData("Mozilla/5.0 (Linux; Android 14) AppleWebKit/537.36 Chrome/131.0 Mobile Safari/537.36", "Android · Chrome")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 Version/18.1 Mobile/15E148 Safari/604.1", "iPhone · Safari")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/131.0 Safari/537.36 Edg/131.0", "Windows · Edge")]
    [InlineData(null, "Gerät · Browser")]
    public void The_device_name_comes_from_the_user_agent(string? userAgent, string expected)
        => Assert.Equal(expected, PushRules.DeviceName(userAgent));

    [Fact]
    public void A_fresh_vapid_pair_has_the_sizes_browsers_expect()
    {
        var (publicKey, privateKey) = VapidKeyTool.Create();
        Assert.True(PushRules.IsValidKey(publicKey, 65));
        Assert.True(PushRules.IsValidKey(privateKey, 32));
        Assert.Equal(0x04, Base64Url.DecodeFromChars(publicKey)[0]);
    }

    private static string WwwRoot([CallerFilePath] string here = "")
        => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "..", "NOOSE-Website", "wwwroot"));

    [Fact]
    public void The_service_worker_never_handles_fetches_and_opens_only_this_site()
    {
        var sw = File.ReadAllText(Path.Combine(WwwRoot(), "sw.js"));
        Assert.DoesNotContain("'fetch'", sw);
        Assert.DoesNotContain("\"fetch\"", sw);
        Assert.Contains("self.location.origin", sw);
        Assert.True(NOOSE_Website.Services.Public.PublicRoutes.IsPublic("/sw.js"));
    }
}
