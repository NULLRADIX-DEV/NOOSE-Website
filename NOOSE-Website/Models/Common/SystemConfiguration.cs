using NOOSE_Website.Models.Enums;

namespace NOOSE_Website.Models.Common;

/// <summary>Key constants for the system-settings table.</summary>
public static class SystemSettingKeys
{
    public const string MaintenanceModeActive = "WartungsmodusAktiv";
    public const string MaintenanceModeText = "WartungsmodusText";
    public const string BannerText = "BannerText";
    public const string BannerLevel = "BannerStufe";
    public const string ThemePrimary = "ThemePrimary";
    public const string ThemeSecondary = "ThemeSecondary";
    public const string ThemeTertiary = "ThemeTertiary";
    public const string LogoFileName = "LogoDateiname";
    public const string LogoContentType = "LogoContentType";
    public const string DemoModeActive = "DemoModusAktiv";

    /// <summary>When the open cases of applications decided earlier were closed; written once, never user-edited.</summary>
    public const string DecidedApplicationCasesClosed = "BewerbungsVorgaengeGeschlossen";

    /// <summary>Who sees in-place editing; mode name, missing means off.</summary>
    public const string InlineEditing = "InlineBearbeiten";

    /// <summary>Min hazard level for auto-listing a person on the wanted board; manual entries always show.</summary>
    public const string WantedBoardMinHazard = "FahndungMinGefahrenstufe";

    /// <summary>How many closed meetings the attendance anomaly check looks back over.</summary>
    public const string MeetingWindowSize = "BesprechungFensterGroesse";

    /// <summary>Unexcused absences within the window that turn an agent yellow.</summary>
    public const string MeetingAnomalyYellow = "BesprechungAnomalieGelb";

    /// <summary>Unexcused absences within the window that turn an agent red.</summary>
    public const string MeetingAnomalyRed = "BesprechungAnomalieRot";

    /// <summary>Default runtime of an emergency alarm in minutes; unset or invalid means 30.</summary>
    public const string EmergencyAlarmDurationMinutes = "EinsatzalarmDauerMinuten";

    // Discord outgoing webhooks (one channel per notification category)
    public const string DiscordEnabled = "DiscordAktiv";
    public const string SiteBaseUrl = "SeitenBasisUrl";

    /// <summary>Row key of a category's webhook URL: prefix + NotificationType name.</summary>
    public const string DiscordWebhookPrefix = "DiscordWebhook.";

    /// <summary>Row key of a category's Discord role mention: prefix + NotificationType name.</summary>
    public const string DiscordRolePrefix = "DiscordRolle.";

    /// <summary>Whether role-ping Discord posts include the record header/title (Announcement, Recruiting). Default on.</summary>
    public const string DiscordIncludeHeadline = "DiscordHeaderInhalt";

    /// <summary>Score a faction must exceed to appear on the Discord threat board.</summary>
    public const string DiscordThreatBoardThreshold = "DiscordGefahrenlageSchwelle";

    /// <summary>The threat board's Discord message as "messageId|webhookUrl"; worker state, not user-edited.</summary>
    public const string DiscordThreatBoardMessage = "DiscordGefahrenlageNachricht";

    /// <summary>Hash of the threat board content last delivered; worker state, not user-edited.</summary>
    public const string DiscordThreatBoardState = "DiscordGefahrenlageStand";

    /// <summary>Channels a record can be shared into, as JSON with their webhook URLs; written past the audit.</summary>
    public const string DiscordShareChannels = "DiscordTeilenKanaele";

    /// <summary>Switch of the Discord role sync, separate from the webhook switch; default off.</summary>
    public const string DiscordRoleSyncEnabled = "DiscordRollenAbgleichAktiv";

    /// <summary>Id of the Discord server the bot syncs roles on; not a secret.</summary>
    public const string DiscordGuildId = "DiscordServerId";

    /// <summary>Role mapping as one JSON value; the Discord role ids per rank, division and flag.</summary>
    public const string DiscordRoleMapping = "DiscordRollenZuordnung";

    /// <summary>Last time the whole-roster role sync ran through (round-trip UTC); worker state, not user-edited.</summary>
    public const string DiscordRoleSyncLastRun = "DiscordRollenAbgleichZuletzt";

    /// <summary>Switch for personal pings and the digest as direct messages; default off.</summary>
    public const string DiscordDmPersonal = "DiscordDmPersoenlich";

    /// <summary>Switch for the applicant notices as direct messages; default off.</summary>
    public const string DiscordDmApplicants = "DiscordDmBewerber";

    /// <summary>Switch for citizen DMs on tickets, tips and objections; default off.</summary>
    public const string DiscordDmCitizens = "DiscordDmBuerger";

    /// <summary>Switch for phone pushes; default on, so a missing row counts as on.</summary>
    public const string WebPushActive = "WebPushAktiv";

    /// <summary>Invite link to the Discord server shown to applicants who are not on it; unset means the built-in default.</summary>
    public const string DiscordInviteLink = "DiscordEinladungslink";

    /// <summary>Switch of the Discord bot (slash commands, live boards, status); default off.</summary>
    public const string DiscordBotEnabled = "DiscordBotAktiv";

    /// <summary>Channel id of the live emergency-alarm board; unset means no board.</summary>
    public const string DiscordBotAlarmChannel = "DiscordBotAlarmKanal";

    /// <summary>Channel id for classified and HRT call-outs; unset keeps them off the open channel.</summary>
    public const string DiscordBotSecretAlarmChannel = "DiscordBotAlarmKanalHrt";

    /// <summary>Channel id of the pinned live wanted board; unset means no board.</summary>
    public const string DiscordBotWantedChannel = "DiscordBotFahndungKanal";

    /// <summary>Channel id of the pinned faction board (most dangerous faction first); unset means no board.</summary>
    public const string DiscordBotFactionChannel = "DiscordBotFraktionKanal";

    /// <summary>The faction board's message as "channelId|messageId|hash"; worker state, not user-edited.</summary>
    public const string DiscordBotFactionBoardState = "DiscordBotFraktionTafel";

    /// <summary>Channel id of the self-updating command list; unset means no list.</summary>
    public const string DiscordBotCommandsChannel = "DiscordBotBefehleKanal";

    /// <summary>Comma-separated channel ids where a bot card may be shared; empty means every channel of the server.</summary>
    public const string DiscordBotShareChannels = "DiscordBotTeilenKanaele";

    /// <summary>Whether the bot answers a posted record link with its card; default off (needs the message content intent).</summary>
    public const string DiscordBotLinkPreview = "DiscordBotLinkVorschau";

    /// <summary>The wanted board's message as "channelId|messageId|hash"; worker state, not user-edited.</summary>
    public const string DiscordBotWantedBoardState = "DiscordBotFahndungTafel";

    /// <summary>The command list's messages as "channelId|messageId,messageId…|hash"; worker state, not user-edited.</summary>
    public const string DiscordBotCommandsBoardState = "DiscordBotBefehleTafel";

    /// <summary>Live alarm boards as JSON alarmId → "channelId|messageId"; worker state, not user-edited.</summary>
    public const string DiscordBotAlarmBoards = "DiscordBotAlarmTafeln";

    /// <summary>Channel id where the bot posts service regulation changes; unset means off.</summary>
    public const string DiscordBotDvoChannel = "DiscordBotDvoKanal";

    /// <summary>UTC time of the last regulation change already posted; worker state, not user-edited.</summary>
    public const string DiscordDvoState = "DiscordDvoStand";

    // periodic top-3 agent announcement; the interval also drives its wording
    public const string BestAgentEnabled = "BesterAgentAktiv";
    public const string BestAgentIntervalDays = "BesterAgentIntervallTage";
    public const string BestAgentCreateNote = "BesterAgentVermerkAktiv";
    /// <summary>Last time the announcement ran (round-trip UTC); worker guard, not user-edited.</summary>
    public const string BestAgentLastRun = "BesterAgentZuletzt";

    /// <summary>Key prefix of the daily-job stamp.</summary>
    public const string DailyJobLastRunPrefix = "TagesjobZuletzt:";

    /// <summary>Last time the daily ping digest went out (round-trip UTC); worker guard, not user-edited.</summary>
    public const string PingDigestLastRun = "TagesueberblickZuletzt";

    /// <summary>Since when the NOOSEI anomaly watch reports (round-trip UTC); empty = lay a silent baseline first. Not user-edited.</summary>
    public const string NooseiAnomalyWatchArmedAt = "KiAuffaelligkeitenScharfAb";

    /// <summary>Agent id of the office head who signs certificates; empty prints the plain office line.</summary>
    public const string CertificateSignatoryId = "UrkundeUnterzeichnerId";

    /// <summary>Signatory of the ID, falling back to <see cref="CertificateSignatoryId"/>.</summary>
    public const string CertificateSignatoryCid = "UrkundeUnterzeichnerCid";

    /// <summary>Legacy CTD signatory key, no longer read.</summary>
    public const string CertificateSignatoryCtd = "UrkundeUnterzeichnerCtd";

    /// <summary>Agent id who signs the certificates of the HRT; empty falls back to <see cref="CertificateSignatoryId"/>.</summary>
    public const string CertificateSignatoryHrt = "UrkundeUnterzeichnerHrt";

    /// <summary>Place line printed next to the date on every certificate.</summary>
    public const string CertificatePlace = "UrkundeOrt";

    /// <summary>Set once the one-shot search side-index backfill has fully completed; guards against re-scanning. Not user-edited.</summary>
    public const string SearchIndexBackfillDone = "SuchIndexBackfillFertig";

    /// <summary>Shuts the whole public area down at once; beats every single module switch.</summary>
    public const string PublicAreaKillSwitch = "OeffentlicherBereichNotAus";

    /// <summary>Published situation level, stored by name rather than by number.</summary>
    /// <remarks>
    /// Four rows instead of a table, the way the kill switch is stored: there is exactly one of these, ever. The
    /// name is stored because a bare "2" says nothing to whoever reads the settings table or the audit row.
    /// </remarks>
    public const string PublicSituationLevel = "GefahrenlageStufe";

    /// <summary>Assessment shown under the level; plain text, never HTML.</summary>
    public const string PublicSituationNote = "GefahrenlageEinschaetzung";

    /// <summary>Round-trip UTC of the last change of level; a corrected assessment does not move it.</summary>
    public const string PublicSituationSince = "GefahrenlageSeit";

    /// <summary>The level that stood before the current one; empty while the first one still stands.</summary>
    public const string PublicSituationPrevious = "GefahrenlageZuvor";
}

/// <summary>Banner urgency, stored as text; UI maps it to MudBlazor severity.</summary>
public static class BannerLevels
{
    public const string Info = "Info";
    public const string Warning = "Warnung";
    public const string Error = "Fehler";

    public static readonly IReadOnlyList<string> All = new[] { Info, Warning, Error };
}

/// <summary>Cached read snapshot of all system settings; null values fall back to code defaults.</summary>
public sealed record SystemConfiguration(
    bool MaintenanceModeActive,
    string? MaintenanceModeText,
    string? BannerText,
    string BannerLevel,
    string? ThemePrimary,
    string? ThemeSecondary,
    string? ThemeTertiary,
    string? LogoFileName,
    string? LogoContentType,
    bool DemoModeActive,
    HazardLevel WantedBoardMinHazard,
    int MeetingWindowSize,
    int MeetingAnomalyYellow,
    int MeetingAnomalyRed,
    InlineEditingMode InlineEditing = InlineEditingMode.Aus)
{
    public bool HasLogo => !string.IsNullOrWhiteSpace(LogoFileName);
}

/// <summary>Input model for the admin System page; logo goes through the separate upload path.</summary>
public class SystemConfigurationInput
{
    public bool MaintenanceModeActive { get; set; }
    public string? MaintenanceModeText { get; set; }
    public string? BannerText { get; set; }
    public string BannerLevel { get; set; } = BannerLevels.Info;
    public string? ThemePrimary { get; set; }
    public string? ThemeSecondary { get; set; }
    public string? ThemeTertiary { get; set; }
    public bool DemoModeActive { get; set; }
    public HazardLevel WantedBoardMinHazard { get; set; } = HazardLevel.Critical;
    public int MeetingWindowSize { get; set; } = MeetingAnomalyDefaults.WindowSize;
    public int MeetingAnomalyYellow { get; set; } = MeetingAnomalyDefaults.Yellow;
    public int MeetingAnomalyRed { get; set; } = MeetingAnomalyDefaults.Red;
    public InlineEditingMode InlineEditing { get; set; } = InlineEditingMode.Aus;
}

/// <summary>Code defaults for the attendance anomaly thresholds.</summary>
public static class MeetingAnomalyDefaults
{
    public const int WindowSize = 5;
    public const int Yellow = 2;
    public const int Red = 3;
}
