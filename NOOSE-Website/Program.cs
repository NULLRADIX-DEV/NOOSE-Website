using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection.Extensions;
using MudBlazor.Services;
using NOOSE_Website.Authorization;
using NOOSE_Website.Components;
using NOOSE_Website.Components.Account;
using NOOSE_Website.Components.Factions;
using NOOSE_Website.Components.Groups;
using NOOSE_Website.Components.Investigations;
using NOOSE_Website.Components.Operations;
using NOOSE_Website.Components.Parties;
using NOOSE_Website.Components.DrugRoutes;
using NOOSE_Website.Components.People;
using NOOSE_Website.Components.Common;
using NOOSE_Website.Components.Recruiting;
using NOOSE_Website.Components.Public;
using NOOSE_Website.Data;
using NOOSE_Website.Data.Entities;
using NOOSE_Website.Infrastructure;
using NOOSE_Website.Infrastructure.Announcements;
using NOOSE_Website.Infrastructure.CounterIntel;
using NOOSE_Website.Infrastructure.Audit;
using NOOSE_Website.Infrastructure.Authorization;
using NOOSE_Website.Infrastructure.Discord;
using NOOSE_Website.Infrastructure.Discord.Bot;
using NOOSE_Website.Infrastructure.Threat;
using NOOSE_Website.Infrastructure.Gamification;
using NOOSE_Website.Infrastructure.Search;
using NOOSE_Website.Infrastructure.Chat;
using NOOSE_Website.Infrastructure.CurrentUser;
using NOOSE_Website.Infrastructure.Shares;
using NOOSE_Website.Infrastructure.Financing;
using NOOSE_Website.Infrastructure.Food;
using NOOSE_Website.Infrastructure.Notifications;
using NOOSE_Website.Infrastructure.Statistics;
using NOOSE_Website.Infrastructure.Storage;
using NOOSE_Website.Services.Images;
using NOOSE_Website.Infrastructure.Followups;
using NOOSE_Website.Infrastructure.Tickets;
using NOOSE_Website.Infrastructure.Jobs;
using NOOSE_Website.Infrastructure.Meetings;
using NOOSE_Website.Infrastructure.Public;
using NOOSE_Website.Infrastructure.Recruiting;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Services;
using NOOSE_Website.Services.Decorations;
using NOOSE_Website.Services.Export;
using NOOSE_Website.Services.Prefetch;
using NOOSE_Website.Services.Public;
using NOOSE_Website.Services.Search;
using NOOSE_Website.Services.Statistics;

// a child process of the Slides import: reads one PDF and exits, so a hostile file can only bring down itself
if (args is [NOOSE_Website.Services.Import.PdfInspectorProcess.Switch, var pdfPath])
{
    Environment.Exit(NOOSE_Website.Services.Import.PdfInspectorProcess.Run(pdfPath));
    return;
}

// prints VAPID keys, exits
if (args is [NOOSE_Website.Services.WebPush.VapidKeyTool.Switch])
{
    Environment.Exit(NOOSE_Website.Services.WebPush.VapidKeyTool.Run());
    return;
}

var germanCulture = new CultureInfo("de-DE");
CultureInfo.DefaultThreadCurrentCulture = germanCulture;
CultureInfo.DefaultThreadCurrentUICulture = germanCulture;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddMudServices(config =>
{
    // fluidity animates instead
    config.SnackbarConfiguration.ShowTransitionDuration = 0;
    config.SnackbarConfiguration.HideTransitionDuration = 0;
    config.SnackbarConfiguration.VisibleStateDuration = 6500;
});
builder.Services.AddTransient<MudBlazor.MudLocalizer, GermanMudLocalizer>();

builder.Services.AddHttpContextAccessor();

// trust the loopback reverse proxy, plus the networks in ForwardedHeaders:KnownNetworks: on the server the app runs
// in its own container network and sees the host nginx as that network's gateway
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownProxies.Add(IPAddress.Loopback);
    options.KnownProxies.Add(IPAddress.IPv6Loopback);
    foreach (var network in builder.Configuration.GetSection("ForwardedHeaders:KnownNetworks").Get<string[]>() ?? [])
    {
        options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
    }
});

// persist data-protection keys to App_Data so a restart doesn't sign everyone out
var dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
    .SetApplicationName("NOOSE-Website");

builder.Services.Configure<FileUploadOptions>(builder.Configuration.GetSection("FileUpload"));

LoggingDefaults.Apply(builder.Logging);
using var startupLoggerFactory = LoggerFactory.Create(lb =>
    LoggingDefaults.Apply(lb.AddConfiguration(builder.Configuration.GetSection("Logging")).AddConsole()));
var (connectionString, serverVersion) = DatabaseConnectionResolver.Resolve(
    builder.Configuration, startupLoggerFactory.CreateLogger("NOOSE.Datenbank"));

// exposes the circuit scope (for AuthenticationStateProvider) to app-wide singletons
builder.Services.AddCircuitServicesAccessor();
// Singleton so it fits the singleton-registered SaveChanges interceptors (see CurrentUserService)
builder.Services.AddSingleton<ICurrentUserService, CurrentUserService>();
// interceptors must be Singleton: resolved from the root provider of the singleton DbContext factory; per-context state lives in a ConditionalWeakTable
builder.Services.AddSingleton<ReadOnlyBarrierInterceptor>();
builder.Services.AddSingleton<RichTextHtmlInterceptor>();
builder.Services.AddSingleton<AuditSaveChangesInterceptor>();
builder.Services.AddSingleton<WatchlistChangeInterceptor>();
builder.Services.AddSingleton<SearchIndexInterceptor>();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.Usage.QueryCountingInterceptor>();
builder.Services.AddSingleton<PartnerReleaseGeneration>();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.PartnerReleaseInterceptor>();

// Singleton factory so created contexts don't hang off the circuit scope (avoids ObjectDisposedException on dialog/nav refresh)
builder.Services.AddDbContextFactory<AppDbContext>((sp, options) =>
    options.UseMySql(connectionString, serverVersion)
           .AddInterceptors(
               sp.GetRequiredService<ReadOnlyBarrierInterceptor>(),
               // before audit: the TextImage rows it adds still need their stamp
               sp.GetRequiredService<RichTextHtmlInterceptor>(),
               sp.GetRequiredService<AuditSaveChangesInterceptor>(),
               sp.GetRequiredService<WatchlistChangeInterceptor>(),
               sp.GetRequiredService<SearchIndexInterceptor>(), // reads final state
               sp.GetRequiredService<NOOSE_Website.Infrastructure.Usage.QueryCountingInterceptor>(),
               sp.GetRequiredService<NOOSE_Website.Infrastructure.PartnerReleaseInterceptor>())
           .ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning)));

builder.Services.AddHealthChecks()
    .AddDbContextCheck<AppDbContext>("database");

// ---- Identity ----
builder.Services.AddIdentityCore<Agent>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager()
    .AddDefaultTokenProviders();

builder.Services.AddScoped<IUserClaimsPrincipalFactory<Agent>, AgentClaimsPrincipalFactory>();

// kill switch
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
    options.ValidationInterval = AuthTimings.CookieValidation);
builder.Services.AddSingleton<IAgentSessionCheck, AgentSessionCheck>();

// ---- Auth ----
var authentication = builder.Services.AddAuthentication(options =>
{
    options.DefaultScheme = IdentityConstants.ApplicationScheme;
    options.DefaultSignInScheme = IdentityConstants.ExternalScheme;
});

// Discord is optional: only wired when client id+secret are configured
var discordClientId = builder.Configuration["Authentication:Discord:ClientId"];
var discordClientSecret = builder.Configuration["Authentication:Discord:ClientSecret"];
if (!string.IsNullOrWhiteSpace(discordClientId) && !string.IsNullOrWhiteSpace(discordClientSecret))
{
    authentication.AddDiscord(options =>
    {
        options.ClientId = discordClientId;
        options.ClientSecret = discordClientSecret;
        options.SignInScheme = IdentityConstants.ExternalScheme;
        options.Scope.Add("email");
        options.SaveTokens = true;
        options.Events.OnRemoteFailure = DiscordLoginFailure.HandleAsync;
    });
}

authentication.AddIdentityCookies();

// ---- Authorization ----
builder.Services.AddNooseAuthorization();

// ---- Auth state ----
builder.Services.AddCascadingAuthenticationState();
// demo instance (Demo:AutoSetup): a constant demo principal the framework can never seed or
// revalidate away — a plain provider is not IHostEnvironmentAuthenticationStateProvider, so the
// circuit start can't push an anonymous state past CascadingAuthenticationState (which would
// dead-end on the disabled Discord login). Prod keeps the real revalidating provider.
if (NOOSE_Website.Infrastructure.DemoInstance.IsDemo(builder.Configuration))
{
    builder.Services.AddScoped<AuthenticationStateProvider, DemoAuthenticationStateProvider>();
}
else
{
    builder.Services.AddScoped<AuthenticationStateProvider, DemoAwareAuthenticationStateProvider>();
}

// ---- Services ----
builder.Services.AddScoped<IAgentManagementService, AgentManagementService>();
builder.Services.AddScoped<IAccessLogService, AccessLogService>();
builder.Services.AddSingleton(new RecordOpenOptions());
builder.Services.AddScoped<IRecordOpenService, RecordOpenService>();
builder.Services.AddScoped<IRecordHeaderService, RecordHeaderService>();
builder.Services.AddScoped<IAuditLogQueryService, AuditLogQueryService>();
builder.Services.AddSingleton<IImageVariantService>(sp => new ImageVariantService(
    ImageVariantService.ResolveBasePath(sp.GetRequiredService<IWebHostEnvironment>(), sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<FileUploadOptions>>().Value),
    sp.GetRequiredService<ILogger<ImageVariantService>>()));
builder.Services.AddSingleton<IImageShapeService, ImageShapeService>();
builder.Services.AddSingleton<ImagePreviewQueue>();
builder.Services.AddSingleton<IImagePreviewQueue>(sp => sp.GetRequiredService<ImagePreviewQueue>());
builder.Services.AddHostedService<ImagePreviewWorker>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.StartupWarmup>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<ISourcesStorageService, SourcesStorageService>();
builder.Services.AddScoped<IFactionPhotoStorageService, FactionPhotoStorageService>();
builder.Services.AddScoped<IPersonGroupPhotoStorageService, PersonGroupPhotoStorageService>();
builder.Services.AddScoped<IPartyPhotoStorageService, PartyPhotoStorageService>();
builder.Services.AddScoped<IDrugRoutePhotoStorageService, DrugRoutePhotoStorageService>();
builder.Services.AddScoped<IInvestigationPhotoStorageService, InvestigationPhotoStorageService>();
builder.Services.AddScoped<IOperationEvidencePhotoStorageService, OperationEvidencePhotoStorageService>();
builder.Services.AddScoped<IEvidenceImageStorageService, EvidenceImageStorageService>();
builder.Services.AddScoped<IEvidenceShapeService, EvidenceShapeService>();
builder.Services.AddScoped<IAgentAvatarStorageService, AgentAvatarStorageService>();
builder.Services.AddScoped<IPublicWantedPhotoStorageService, PublicWantedPhotoStorageService>();
builder.Services.AddScoped<IPublicLeadershipPhotoStorageService, PublicLeadershipPhotoStorageService>();
builder.Services.AddScoped<ITipAttachmentStorageService, TipAttachmentStorageService>();
builder.Services.AddScoped<ITicketAttachmentStorageService, TicketAttachmentStorageService>();
builder.Services.AddScoped<ICitizenAssistService, CitizenAssistService>();
builder.Services.AddScoped<ITicketConversionService, TicketConversionService>();
builder.Services.AddScoped<ITextImageStorageService, TextImageStorageService>();
builder.Services.AddScoped<ICaseNumberService, CaseNumberService>();
builder.Services.AddScoped<IPersonService, PersonService>();
builder.Services.AddScoped<IPhotoMarkService, PhotoMarkService>();
builder.Services.AddScoped<NOOSE_Website.Services.Lists.IPersonListInsightService, NOOSE_Website.Services.Lists.PersonListInsightService>();
builder.Services.AddScoped<NOOSE_Website.Services.Lists.IOperationListInsightService, NOOSE_Website.Services.Lists.OperationListInsightService>();
builder.Services.AddScoped<NOOSE_Website.Services.Lists.IOrgListInsightService, NOOSE_Website.Services.Lists.OrgListInsightService>();
builder.Services.AddScoped<NOOSE_Website.Services.Lists.IFileListInsightService, NOOSE_Website.Services.Lists.FileListInsightService>();
builder.Services.AddScoped<NOOSE_Website.Services.Lists.IApplicationListInsightService, NOOSE_Website.Services.Lists.ApplicationListInsightService>();
builder.Services.AddScoped<IPersonDocService, PersonDocService>();
builder.Services.AddScoped<IRecordUrgencyService, RecordUrgencyService>();
builder.Services.AddScoped<IAbductionService, AbductionService>();
builder.Services.AddScoped<IEvidenceService, EvidenceService>();
builder.Services.AddScoped<IKassenService, KassenService>();
builder.Services.AddScoped<IKassenTemplateService, KassenTemplateService>();
builder.Services.AddScoped<IFinancingConfigService, FinancingConfigService>();
builder.Services.AddScoped<IFinancingCatalogService, FinancingCatalogService>();
builder.Services.AddScoped<IFinancingBudgetService, FinancingBudgetService>();
builder.Services.AddScoped<IFinancingService, FinancingService>();
builder.Services.AddScoped<IFoodLimitConfigService, FoodLimitConfigService>();
builder.Services.AddScoped<IFoodCatalogService, FoodCatalogService>();
builder.Services.AddScoped<IFoodLimitService, FoodLimitService>();
builder.Services.AddScoped<IFoodService, FoodService>();
builder.Services.AddScoped<IWarrantService, WarrantService>();
builder.Services.AddScoped<IInvestigationService, InvestigationService>();
builder.Services.AddScoped<IInvestigationLinkService, InvestigationLinkService>();
builder.Services.AddScoped<IProfileSuggestionService, ProfileSuggestionService>();
builder.Services.AddScoped<IValueListLabelService, ValueListLabelService>();
builder.Services.AddScoped<IDocTemplateService, DocTemplateService>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
// presentations: decks in the database, live sessions in memory on this host
builder.Services.AddScoped<IPresentationService, PresentationService>();
builder.Services.AddScoped<IPresentationLiveService, PresentationLiveService>();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.Presentations.PresentationLiveRegistry>();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.Presentations.PresentationBroadcaster>();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.Meetings.MeetingBroadcaster>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.Presentations.PresentationLiveSweeper>();
builder.Services.AddScoped<IPresentationFileStorageService, PresentationFileStorageService>();
// one import of the slide renderer per circuit, shared by every slide on the page
builder.Services.AddScoped<NOOSE_Website.Infrastructure.Presentations.PresentationScript>();
// Google import: the client follows no redirect by itself, the fetcher allows only Google's own download hosts.
// A minute, because Google renders a large Slides deck to PDF before the first byte comes. No cookies: the pooled
// handler is shared by every agent, and some requests carry an agent's own Google token
builder.Services.AddHttpClient(NOOSE_Website.Services.Import.GoogleExportFetcher.ClientName,
        client => client.Timeout = TimeSpan.FromSeconds(60))
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
// Google sign-in for the import only (Picker + drive.file); Discord stays the login. Unset values hide it
builder.Services.Configure<NOOSE_Website.Services.Import.GoogleDriveOptions>(
    builder.Configuration.GetSection(NOOSE_Website.Services.Import.GoogleDriveOptions.Section));
builder.Services.AddScoped<NOOSE_Website.Services.Import.IGoogleExportFetcher, NOOSE_Website.Services.Import.GoogleExportFetcher>();
builder.Services.AddScoped<NOOSE_Website.Services.Import.IGoogleImportService, NOOSE_Website.Services.Import.GoogleImportService>();
builder.Services.AddScoped<NOOSE_Website.Services.Import.ISlidesImportService, NOOSE_Website.Services.Import.SlidesImportService>();
builder.Services.AddSingleton(NOOSE_Website.Services.Import.PdfInspectorCommand.ForThisApp());
builder.Services.AddSingleton<NOOSE_Website.Services.Import.IPdfInspector, NOOSE_Website.Services.Import.IsolatedPdfInspector>();
builder.Services.AddScoped<IDocumentTemplateService, DocumentTemplateService>();
builder.Services.AddScoped<IDocumentAccessService, DocumentAccessService>();
builder.Services.AddScoped<ISapGrantService, SapGrantService>();
builder.Services.AddScoped<IClearanceDefaults, ClearanceDefaults>();
builder.Services.AddScoped<IClearanceGrantService, ClearanceGrantService>();
builder.Services.AddScoped<IPlaceholderService, PlaceholderService>();
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.RareData>();
builder.Services.AddSingleton<NOOSE_Website.Infrastructure.GlossaryAnnotateCache>();
builder.Services.AddScoped<IRecencyService, RecencyService>();
builder.Services.AddScoped<IFollowupService, FollowupService>();
builder.Services.AddHostedService<FollowupDueWorker>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.Operations.EmergencyAlarmExpiryWorker>();
builder.Services.AddHostedService<TicketFollowupWorker>();
builder.Services.AddHostedService<JobDueSoonWorker>();
builder.Services.AddScoped<IPingDigestService, PingDigestService>();
builder.Services.AddHostedService<PingDigestWorker>();
builder.Services.AddScoped<ISourceService, SourceService>();
builder.Services.AddScoped<ITagService, TagService>();
builder.Services.AddScoped<ICommentService, CommentService>();
builder.Services.AddScoped<ITextImageService, TextImageService>();
builder.Services.AddScoped<ICustomFieldDefinitionService, CustomFieldDefinitionService>();
builder.Services.AddScoped<ICustomFieldValueService, CustomFieldValueService>();
builder.Services.AddScoped<ILinkService, LinkService>();
builder.Services.AddScoped<IRelationService, RelationService>();
builder.Services.AddScoped<IGraphService, GraphService>();
builder.Services.AddScoped<IGraphCanvasLayoutService, GraphCanvasLayoutService>();
builder.Services.AddScoped<ILinkSuggestionService, LinkSuggestionService>();
builder.Services.AddScoped<ITimelineService, TimelineService>();
builder.Services.AddScoped<IGlobalChronikService, GlobalChronikService>();
builder.Services.AddScoped<ILeadService, LeadService>();
builder.Services.AddScoped<ICounterIntelRuleService, CounterIntelRuleService>();
builder.Services.AddScoped<ICounterIntelService, CounterIntelService>();
// counter-intel rules and NOOSEI anomalies ring the leadership bell on their own
builder.Services.AddScoped<IFindingWatchService, FindingWatchService>();
builder.Services.AddHostedService<FindingWatchWorker>();
builder.Services.AddScoped<IInformantService, InformantService>();

// AI assistant (OpenAI-compatible: OpenRouter or DeepSeek). Keys come from user-secrets / env, never the repo.
builder.Services.Configure<NOOSE_Website.Models.Llm.LlmOptions>(
    builder.Configuration.GetSection(NOOSE_Website.Models.Llm.LlmOptions.SectionName));
builder.Services.AddHttpClient("llm", (sp, client) =>
{
    var o = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<NOOSE_Website.Models.Llm.LlmOptions>>().Value;
    // No BaseAddress and no key here: the upstream is a runtime choice, and a pooled client that carried one
    // endpoint's credentials would hand them to the other. LlmService addresses and authorises each request.
    client.DefaultRequestHeaders.TryAddWithoutValidation("HTTP-Referer", "https://fibhq.com");
    client.DefaultRequestHeaders.TryAddWithoutValidation("X-Title", "FIB Intelligence");
    // Ceiling over all attempts; the per-attempt budget lives in LlmService.
    client.Timeout = TimeSpan.FromSeconds(Math.Max(5, o.TotalTimeoutSeconds));
});
// SDK owns timeouts
builder.Services.AddHttpClient(ClaudeTransport.HttpClientName,
    client => client.Timeout = System.Threading.Timeout.InfiniteTimeSpan)
    .RemoveAllLoggers();
builder.Services.AddScoped<ILlmService, LlmService>();
// Which upstream NOOSEI talks to, and the quota boost it earns — the AI owner's switch.
builder.Services.AddScoped<INooseiProviderService, NooseiProviderService>();
builder.Services.AddScoped<IClaudeGiftService, ClaudeGiftService>();
builder.Services.AddScoped<IInventoryScanBudget, InventoryScanBudget>();
builder.Services.AddScoped<IInventoryScanService, InventoryScanService>();
// NOOSEI token quota: the gateway is the only path to the transport, so nothing bypasses the meter.
builder.Services.AddScoped<ILlmQuotaConfigService, LlmQuotaConfigService>();
builder.Services.AddScoped<ILlmQuotaService, LlmQuotaService>();
builder.Services.AddScoped<INooseiGateway, NooseiGateway>();
builder.Services.AddScoped<INooseiSettingsService, NooseiSettingsService>();
builder.Services.AddScoped<IDossierSummaryService, DossierSummaryService>();
// NOOSEI record-database tools; the registry resolves whatever is registered here.
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.SearchRecordsTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.LawBooksTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.LawSearchTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.LawReadTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.FilterRecordsTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.StatisticsTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ReadAreaTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ReadRecordTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ReadRecordContentTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ListRelatedTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.FindPathTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ReadTimelineTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.RecentChangesTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ResolveMentionTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.GetBriefTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ReadCalendarTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ExplainThreatScoreTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.MyRecordsTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.InvestigationTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.HandbookLookupTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.RegulationLookupTool>();
// propose only; the executor writes
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ProposeFollowupTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ProposeTagTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ProposeJobTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ProposeWatchTool>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.INooseiTool, NOOSE_Website.Services.Llm.Tools.ProposeLinkTool>();
builder.Services.AddScoped<INooseiProposalService, NooseiProposalService>();
builder.Services.AddScoped<INooseiProposalExecutor, NooseiProposalExecutor>();
builder.Services.AddScoped<NOOSE_Website.Services.Llm.Tools.NooseiToolRegistry>();
builder.Services.AddScoped<INooseiChatService, NooseiChatService>();
builder.Services.AddScoped<ITextAssistService, TextAssistService>();
builder.Services.AddScoped<ILlmRequestLogService, LlmRequestLogService>();
builder.Services.AddScoped<ILlmAnomalyService, LlmAnomalyService>();
builder.Services.AddScoped<IOrgChartService, OrgChartService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<ICalendarService, CalendarService>();
builder.Services.AddScoped<IAbsenceService, AbsenceService>();
builder.Services.AddScoped<IFirearmUseService, FirearmUseService>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddScoped<IAttendanceStatisticsService, AttendanceStatisticsService>();
builder.Services.AddScoped<IMeetingService, MeetingService>();
builder.Services.AddScoped<IMeetingMeasureService, MeetingMeasureService>();
builder.Services.AddHostedService<MeetingReminderWorker>();
builder.Services.AddScoped<IThreatScoreConfigService, ThreatScoreConfigService>();
builder.Services.AddSingleton<ThreatScoreRecalculationGate>();
builder.Services.AddScoped<IThreatScoreService, ThreatScoreService>();
builder.Services.AddScoped<IThreatTrendService, ThreatTrendService>();
builder.Services.AddHostedService<ThreatScoreSweepWorker>();
builder.Services.AddSingleton<ThreatScoreQueue>();
builder.Services.AddSingleton<IThreatScoreQueue>(sp =>
    sp.GetRequiredService<ThreatScoreQueue>());
builder.Services.AddSingleton<PersonScoreBroadcaster>();
builder.Services.AddHostedService<ThreatScoreWorker>();
builder.Services.AddScoped<IFactionThreatBoardService, FactionThreatBoardService>();
builder.Services.AddHostedService<FactionThreatBoardWorker>();
builder.Services.AddScoped<IGamificationService, GamificationService>();
builder.Services.AddHostedService<GamificationSweepWorker>();
builder.Services.AddScoped<ITopAgentAwardService, TopAgentAwardService>();
builder.Services.AddScoped<IDecorationService, DecorationService>();
builder.Services.AddHostedService<TopAgentAwardWorker>();
// ---- global search: one provider per SearchCatalog category, coverage-tested against the catalog ----
builder.Services.Configure<SearchOptions>(builder.Configuration.GetSection(SearchOptions.SectionName));
builder.Services.AddScoped<ISearchService, SearchService>();
builder.Services.AddSearchProviders();
builder.Services.AddHostedService<SearchIndexBackfillWorker>();
builder.Services.AddScoped<ISavedSearchService, SavedSearchService>();
builder.Services.AddScoped<IAgentPrincipalService, AgentPrincipalService>();
builder.Services.AddScoped<IAgentRealNames, AgentRealNames>();
builder.Services.AddScoped<ISavedSearchWatchService, SavedSearchWatchService>();
builder.Services.AddHostedService<SavedSearchWatchWorker>();
builder.Services.AddScoped<ITextSnippetService, TextSnippetService>();
builder.Services.AddScoped<IFactionService, FactionService>();
builder.Services.AddScoped<IPersonGroupService, PersonGroupService>();
builder.Services.AddScoped<IPartyService, PartyService>();
builder.Services.AddScoped<IDrugRouteService, DrugRouteService>();
builder.Services.AddScoped<IDrugRouteCategoryService, DrugRouteCategoryService>();
builder.Services.AddScoped<IOperationService, OperationService>();
builder.Services.AddScoped<IAgentActivityService, AgentActivityService>();
builder.Services.AddScoped<IActivityTemplateService, ActivityTemplateService>();
builder.Services.AddScoped<IPersonnelTemplateService, PersonnelTemplateService>();
builder.Services.AddScoped<ICaseService, CaseService>();
builder.Services.AddScoped<ITaskforceService, TaskforceService>();
builder.Services.AddScoped<ITaskforceChatService, TaskforceChatService>();
builder.Services.AddScoped<IMentionService, MentionService>();
builder.Services.AddSingleton<TaskforceChatBroadcaster>();
// Administration Division workspace
builder.Services.AddSingleton<AdministrationChatBroadcaster>();
builder.Services.AddScoped<NOOSE_Website.Services.Administration.IAdministrationChatService, NOOSE_Website.Services.Administration.AdministrationChatService>();
builder.Services.AddScoped<NOOSE_Website.Services.Administration.IAdministrationService, NOOSE_Website.Services.Administration.AdministrationService>();
builder.Services.AddScoped<NOOSE_Website.Services.Administration.IDisciplinaryService, NOOSE_Website.Services.Administration.DisciplinaryService>();
builder.Services.AddScoped<NOOSE_Website.Services.Administration.ITransferService, NOOSE_Website.Services.Administration.TransferService>();
builder.Services.AddScoped<NOOSE_Website.Services.Administration.IServiceReferenceService, NOOSE_Website.Services.Administration.ServiceReferenceService>();
builder.Services.AddScoped<NOOSE_Website.Services.Administration.IParliamentService, NOOSE_Website.Services.Administration.ParliamentService>();
builder.Services.AddScoped<IOperationLogService, OperationLogService>();
builder.Services.AddScoped<IOperationEvidenceService, OperationEvidenceService>();
builder.Services.AddSingleton<OperationLogBroadcaster>();
builder.Services.AddScoped<IEmergencyAlarmService, EmergencyAlarmService>();
builder.Services.AddSingleton<EmergencyAlarmBroadcaster>();
builder.Services.AddScoped<IObservationService, ObservationService>();
// fans the global recycle bin out over every record service, so restore keeps its guards
builder.Services.AddScoped<ITrashService, TrashService>();
builder.Services.AddScoped<IPersonnelFileService, PersonnelFileService>();
builder.Services.AddScoped<IInactivityRadarService, InactivityRadarService>();
builder.Services.AddScoped<IRouteAccessService, RouteAccessService>();
// one per circuit
builder.Services.AddScoped<PrefetchCache>();
builder.Services.AddScoped<IPrefetcher, ListFirstPagePrefetcher>();
builder.Services.AddScoped<IPrefetcher, RecordHeadPrefetcher>();
builder.Services.AddScoped<IAgentHandoverService, AgentHandoverService>();
builder.Services.AddScoped<IRecordKeeperService, RecordKeeperService>();
builder.Services.AddScoped<ISupervisionSheetService, SupervisionSheetService>();
builder.Services.AddScoped<IRecordExportService, RecordExportService>();
builder.Services.AddScoped<ITrainingModuleService, TrainingModuleService>();
builder.Services.AddScoped<IProbationService, ProbationService>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.Personnel.ProbationReminderWorker>();
builder.Services.AddScoped<IRequestService, RequestService>();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<DashboardCache>();
builder.Services.AddSingleton(sp => new DbFanOutGate(
    DbFanOutGate.DefaultSlots, sp.GetRequiredService<ILogger<DbFanOutGate>>()));
builder.Services.AddSingleton(sp => new FullSearchLimit(
    FullSearchLimit.DefaultSlots, sp.GetRequiredService<ILogger<FullSearchLimit>>()));
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<DashboardLoader>();
builder.Services.AddScoped<IStatisticsService, StatisticsService>();
builder.Services.AddScoped<IInventoryStatisticsService, InventoryStatisticsService>();
builder.Services.AddScoped<IThreatStatisticsService, ThreatStatisticsService>();
builder.Services.AddScoped<IActivityStatisticsService, ActivityStatisticsService>();
builder.Services.AddScoped<IThroughputStatisticsService, ThroughputStatisticsService>();
builder.Services.AddScoped<INetworkStatisticsService, NetworkStatisticsService>();
builder.Services.AddScoped<IWorkforceStatisticsService, WorkforceStatisticsService>();
builder.Services.AddScoped<IAbductionStatisticsService, AbductionStatisticsService>();
builder.Services.AddScoped<IKasseStatisticsService, KasseStatisticsService>();
builder.Services.AddScoped<IFinancingStatisticsService, FinancingStatisticsService>();
builder.Services.AddScoped<IFoodStatisticsService, FoodStatisticsService>();
builder.Services.AddScoped<IDrugRouteStatisticsService, DrugRouteStatisticsService>();
builder.Services.AddScoped<IUsageStatisticsService, UsageStatisticsService>();
builder.Services.AddSingleton<NOOSE_Website.Services.Usage.UsageCollector>();
builder.Services.AddScoped<NOOSE_Website.Services.Usage.IUsageStore, NOOSE_Website.Services.Usage.UsageStore>();
builder.Services.AddScoped<NOOSE_Website.Services.Usage.IUsageTracker, NOOSE_Website.Services.Usage.UsageTracker>();
builder.Services.AddScoped<ILoadTimeStatisticsService, LoadTimeStatisticsService>();
builder.Services.AddSingleton<NOOSE_Website.Services.Usage.LoadTimeCollector>();
builder.Services.AddScoped<NOOSE_Website.Services.Usage.ILoadTimeStore, NOOSE_Website.Services.Usage.LoadTimeStore>();
builder.Services.AddScoped<NOOSE_Website.Infrastructure.Usage.LoadTimeMeter>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.Usage.UsageStatsWorker>();
builder.Services.AddSingleton<NOOSE_Website.Services.Errors.ErrorCollector>();
builder.Services.AddScoped<NOOSE_Website.Services.Errors.IErrorStore, NOOSE_Website.Services.Errors.ErrorStore>();
builder.Services.AddScoped<NOOSE_Website.Services.Errors.IErrorOverviewService, NOOSE_Website.Services.Errors.ErrorOverviewService>();
builder.Services.AddSingleton<ILoggerProvider, NOOSE_Website.Infrastructure.Errors.ErrorLogProvider>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.Errors.ErrorFlushWorker>();
builder.Services.AddScoped<ISituationReportService, SituationReportService>();
builder.Services.AddScoped<IStatisticsInsights, StatisticsInsights>();
builder.Services.AddHostedService<SituationReportWorker>();
// webhook path is the secret
builder.Services.AddHttpClient("discord", client => client.Timeout = TimeSpan.FromSeconds(5)).RemoveAllLoggers();
builder.Services.AddHttpClient(DiscordWebhookService.BoardClient, client => client.Timeout = TimeSpan.FromSeconds(30))
    .RemoveAllLoggers();
builder.Services.AddScoped<IDiscordWebhookService, DiscordWebhookService>();
// bot token rides in the header
builder.Services.AddHttpClient(DiscordBotClient.ClientName, client => client.Timeout = TimeSpan.FromSeconds(15))
    .RemoveAllLoggers();
builder.Services.AddScoped<IDiscordBotClient, DiscordBotClient>();
builder.Services.AddScoped<IDiscordRoleSyncService, DiscordRoleSyncService>();
// one per process
builder.Services.AddSingleton<IDiscordRoleSyncQueue, DiscordRoleSyncQueue>();
builder.Services.AddHostedService<DiscordRoleSyncWorker>();
builder.Services.AddScoped<IDiscordDmService, DiscordDmService>();
builder.Services.AddScoped<ICitizenDmService, CitizenDmService>();
builder.Services.AddScoped<IDiscordMembershipCheck, DiscordMembershipCheck>();
builder.Services.AddScoped<IApplicantDmNotifier, ApplicantDmNotifier>();
builder.Services.AddSingleton<IDiscordDmQueue, DiscordDmQueue>();
builder.Services.AddHostedService<DiscordDmWorker>();
builder.Services.AddSingleton<IDiscordWebhookQueue, DiscordWebhookQueue>();
builder.Services.AddHostedService<DiscordWebhookWorker>();
// phone pushes; unset keys hide them
builder.Services.Configure<NOOSE_Website.Services.WebPush.WebPushOptions>(
    builder.Configuration.GetSection(NOOSE_Website.Services.WebPush.WebPushOptions.Section));
// endpoint is the secret
builder.Services.AddHttpClient(NOOSE_Website.Services.WebPush.WebPushSender.ClientName,
        client => client.Timeout = NOOSE_Website.Services.WebPush.WebPushService.SendTimeout)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    .RemoveAllLoggers();
builder.Services.AddSingleton<NOOSE_Website.Services.WebPush.IWebPushQueue, NOOSE_Website.Services.WebPush.WebPushQueue>();
builder.Services.AddSingleton<NOOSE_Website.Services.WebPush.IWebPushSender, NOOSE_Website.Services.WebPush.WebPushSender>();
builder.Services.AddScoped<NOOSE_Website.Services.WebPush.IWebPushService, NOOSE_Website.Services.WebPush.WebPushService>();
builder.Services.AddHostedService<NOOSE_Website.Services.WebPush.WebPushWorker>();
// webhook to channel
builder.Services.AddSingleton<IDiscordBotRoutes, DiscordBotRoutes>();
// bot post queue
builder.Services.AddSingleton<IDiscordPostQueue, DiscordPostQueue>();
// DVO sample post
builder.Services.AddScoped<NOOSE_Website.Services.Discord.Bot.IRegulationTestPost, NOOSE_Website.Services.Discord.Bot.RegulationTestPost>();
// slash commands, live boards, status; gateway only with a bot token
builder.Services.AddFibDiscordBot(builder.Configuration);
// per-process share quota
builder.Services.AddSingleton<ChannelShareQuota>();
builder.Services.AddScoped<IChannelShareService, ChannelShareService>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddSingleton<NotificationBroadcaster>();
builder.Services.AddSingleton<SharesBroadcaster>();
builder.Services.AddSingleton<DocumentAccessBroadcaster>();
builder.Services.AddSingleton<AcknowledgmentBroadcaster>();
builder.Services.AddSingleton<FinancingBroadcaster>();
builder.Services.AddSingleton<FoodBroadcaster>();
builder.Services.AddScoped<IWatchlistService, WatchlistService>();
builder.Services.AddScoped<WatchlistFanout>();
builder.Services.AddSingleton<WatchlistDispatcher>();
builder.Services.AddScoped<IJobService, JobService>();
builder.Services.AddScoped<IAnnouncementService, AnnouncementService>();
builder.Services.AddScoped<IRegulationService, RegulationService>();
builder.Services.AddHostedService<AcknowledgmentReminderWorker>();
builder.Services.AddScoped<ISystemSettingService, SystemSettingService>();
builder.Services.AddScoped<IDemoDataService, DemoDataService>();
builder.Services.AddSingleton<NavWriteBehind>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<NavWriteBehind>());
builder.Services.AddScoped<INavPreferencesService, NavPreferencesService>();
builder.Services.AddScoped<INavLabelService, NavLabelService>();
builder.Services.AddScoped<ICurrentLocation, CurrentLocation>();
builder.Services.AddScoped<NavBadgeState>();
builder.Services.AddScoped<ShellPageState>();
builder.Services.AddScoped<PhotoMarkNews>();
builder.Services.AddScoped<NOOSE_Website.Components.Common.Shared.QuickActions>();
builder.Services.AddScoped<NOOSE_Website.Components.Layout.LayoutSnapshotLoader>();
builder.Services.AddSingleton<INavBadgeCounts, NavBadgeCounts>();
builder.Services.AddSingleton<NavBadgeHub>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<NavBadgeHub>());
builder.Services.AddScoped<IPartnerVisibilityPolicyService, PartnerVisibilityPolicyService>();
builder.Services.AddScoped<IPartnerAgencyProfileService, PartnerAgencyProfileService>();
builder.Services.AddScoped<IPartnerUnitService, PartnerUnitService>();
builder.Services.AddScoped<ILawService, LawService>();
builder.Services.AddScoped<IRadioService, RadioService>();
builder.Services.AddScoped<NOOSE_Website.Services.Changelog.IChangelogService,
    NOOSE_Website.Services.Changelog.ChangelogService>();
builder.Services.AddScoped<NOOSE_Website.Services.Handbook.IHandbookService,
    NOOSE_Website.Services.Handbook.HandbookService>();
builder.Services.AddScoped<ILibraryStorageService, LibraryStorageService>();
builder.Services.AddScoped<ILibraryService, LibraryService>();
builder.Services.AddScoped<IPersonMergeService, PersonMergeService>();
builder.Services.AddScoped<IPartnerShareService, PartnerShareService>();
builder.Services.AddScoped<IPartnerShareExpiryService, PartnerShareExpiryService>();
builder.Services.AddHostedService<NOOSE_Website.Infrastructure.Shares.PartnerShareExpiryWorker>();

// ---- recruiting (applications, invites, tests) ----
builder.Services.AddScoped<IAgentInviteService, AgentInviteService>();
builder.Services.AddScoped<IBewerbungService, BewerbungService>();
builder.Services.AddScoped<IApplicationRatingService, ApplicationRatingService>();
builder.Services.AddScoped<IApplicationCaseService, ApplicationCaseService>();
builder.Services.AddScoped<IRecruitingAutomationService, RecruitingAutomationService>();
builder.Services.AddScoped<IJobPostingService, JobPostingService>();
builder.Services.AddScoped<IRatingCategoryService, RatingCategoryService>();
builder.Services.AddScoped<IBewerbungssperreService, BewerbungssperreService>();
builder.Services.AddScoped<IBewerbungTestService, BewerbungTestService>();
builder.Services.AddScoped<IBewerbungTestExpiryService, BewerbungTestExpiryService>();
builder.Services.AddHostedService<BewerbungTestExpiryWorker>();
// internal tests: the same catalog, assigned to agents and graded by HRB/leadership
builder.Services.AddScoped<IAgentTestService, AgentTestService>();
builder.Services.AddScoped<ITestLockService, TestLockService>();
builder.Services.TryAddSingleton(TimeProvider.System);
// one per circuit
builder.Services.AddScoped<TestLockState>();
builder.Services.AddScoped<IAgentTestExpiryService, AgentTestExpiryService>();
builder.Services.AddHostedService<AgentTestWorker>();
builder.Services.AddScoped<IBewerbungTemplateService, BewerbungTemplateService>();

// ---- public area (citizen accounts, module switches) ----
builder.Services.AddScoped<IBuergerService, BuergerService>();
builder.Services.AddScoped<IPublicModuleService, PublicModuleService>();
builder.Services.AddScoped<IPublicPageService, PublicPageService>();
builder.Services.AddScoped<IPublicFaqService, PublicFaqService>();
builder.Services.AddScoped<IPressReleaseService, PressReleaseService>();
builder.Services.AddScoped<IPublicWarningService, PublicWarningService>();
builder.Services.AddScoped<IPublicLawService, PublicLawService>();
builder.Services.AddScoped<IPublicReportService, PublicReportService>();
builder.Services.AddScoped<IPublicSituationService, PublicSituationService>();
builder.Services.AddScoped<IPublicStatisticsService, PublicStatisticsService>();
builder.Services.AddScoped<IPublicSearchService, PublicSearchService>();
builder.Services.AddScoped<IPublicKpiService, PublicKpiService>();
builder.Services.AddScoped<IPublicLeadershipService, PublicLeadershipService>();
builder.Services.AddScoped<IPublicServiceIdService, PublicServiceIdService>();
builder.Services.AddScoped<IPublicWarrantCheckService, PublicWarrantCheckService>();
builder.Services.AddScoped<IServiceIdService, ServiceIdService>();
builder.Services.AddScoped<ICalendarFeedService, CalendarFeedService>();
builder.Services.AddScoped<IPublicWantedService, PublicWantedService>();
builder.Services.AddScoped<IWantedPhotoUploadService, WantedPhotoUploadService>();
builder.Services.AddHostedService<PublicWantedExpiryWorker>();
builder.Services.AddScoped<IWarnhinweisService, WarnhinweisService>();
builder.Services.AddScoped<IBountyService, BountyService>();
builder.Services.AddScoped<ITipPriorityService, TipPriorityService>();
builder.Services.AddScoped<ITipService, TipService>();
builder.Services.AddScoped<ITipTakeoverService, TipTakeoverService>();
builder.Services.AddScoped<IRewardService, RewardService>();
builder.Services.AddScoped<ITicketService, TicketService>();
builder.Services.AddScoped<IPublicTemplateService, PublicTemplateService>();
builder.Services.AddScoped<IPublicFactionProfileService, PublicFactionProfileService>();
builder.Services.AddScoped<IObjectionService, ObjectionService>();
builder.Services.AddSingleton<BewerbungBroadcaster>();
builder.Services.AddSingleton<AgentTestBroadcaster>();
builder.Services.AddSingleton<TipsBroadcaster>();
builder.Services.AddSingleton<TicketBroadcaster>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Answer with a body: a bodyless 429 is re-executed by UseStatusCodePagesWithReExecute, which would tell a
    // rate-limited visitor that the route does not exist.
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter =
                ((int)retryAfter.TotalSeconds).ToString(NumberFormatInfo.InvariantInfo);
        }
        await context.HttpContext.Response.WriteAsync(
            "Zu viele Anfragen. Bitte versuche es in einer Minute erneut.", cancellationToken);
    };
    // Partitioned per caller: AddFixedWindowLimiter would share ONE bucket across the whole site, so ten
    // anonymous requests a minute could hold the login endpoint at 429 for every agent, citizen and applicant.
    options.AddPolicy(IdentityComponentsEndpointRouteBuilderExtensions.LoginRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            CallerKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    // guards the tip attachment endpoint only. The submission itself travels over SignalR and never reaches this
    // middleware, so the real quota is the count in TipService.SubmitAsync
    options.AddPolicy(TipFileEndpointRouteBuilderExtensions.TipRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.GetAgentId() ?? CallerKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    // same shape for the ticket attachments: the upload goes over SignalR, so this bounds the downloads only
    options.AddPolicy(TicketFileEndpointRouteBuilderExtensions.TicketRateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.User.GetAgentId() ?? CallerKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 60,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    // The public search rebuilds its haystacks per request, and it is a Razor route: it carries no endpoint
    // metadata a named policy could attach to, so it has to be gated here. Everything else - above all the
    // SignalR and framework paths - stays unlimited.
    // The ID check is a Razor route too: forty possible numbers, so a tight bucket per caller keeps it from being
    // walked as a directory.
    // The calendar feed is a minimal-API route that is anonymous by design, so its buckets are chained on here: one per
    // secret and one per caller, each a no-op for every other path.
    var pageLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        context.Request.Path.StartsWithSegments("/suche-oeffentlich", StringComparison.OrdinalIgnoreCase)
            ? RateLimitPartition.GetFixedWindowLimiter(
                "suche:" + CallerKey(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0,
                })
            : context.Request.Path.StartsWithSegments(ServiceIdAddress.Prefix, StringComparison.OrdinalIgnoreCase)
                ? RateLimitPartition.GetFixedWindowLimiter(
                    "ausweis:" + CallerKey(context),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 15,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    })
                : RateLimitPartition.GetNoLimiter<string>("unbegrenzt"));
    options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
        pageLimiter,
        PartitionedRateLimiter.Create<HttpContext, string>(CalendarFeedRateLimits.PerSecret),
        PartitionedRateLimiter.Create<HttpContext, string>(CalendarFeedRateLimits.PerCaller));

    static string CallerKey(HttpContext context)
        => context.Connection.RemoteIpAddress?.ToString() ?? "unbekannt";
});

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(options =>
    {
        // client retries for ~350s; outlive that so a network flap keeps unsaved input
        options.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(10);
    })
    .AddHubOptions(options =>
    {
        // 25 MB: the RichTextEditor streams full HTML incl. base64 images over SignalR — do not lower
        options.MaximumReceiveMessageSize = 25 * 1024 * 1024;
    });

var app = builder.Build();

// forwarded headers must run first
app.UseForwardedHeaders();

app.UseRequestLocalization(new RequestLocalizationOptions()
    .SetDefaultCulture("de-DE")
    .AddSupportedCultures("de-DE")
    .AddSupportedUICultures("de-DE"));

// noindex for everything outside the public routes; before the error handler so re-executed pages keep the header
app.UseMiddleware<NOOSE_Website.Infrastructure.PublicIndexingMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseMiddleware<NOOSE_Website.Infrastructure.StatusPageMethodMiddleware>();
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseMiddleware<NOOSE_Website.Infrastructure.DemoModeMiddleware>();
app.UseAuthorization();
app.UseAntiforgery();
// after Antiforgery on purpose: a tokenless POST must be refused before it spends a permit, or an anonymous
// visitor could hold the login endpoint at 429 for everyone
app.UseRateLimiter();

app.MapStaticAssets();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();
app.MapNooseAccountEndpoints();
app.MapNooseAppEntryEndpoint();
app.MapNoosePeopleFileEndpoints();
app.MapNooseAgentFileEndpoints();
app.MapNooseSourcesFileEndpoints();
app.MapNooseFactionsFileEndpoints();
app.MapNooseGroupsFileEndpoints();
app.MapNoosePartiesFileEndpoints();
app.MapNooseDrugRoutesFileEndpoints();
app.MapNooseInvestigationFileEndpoints();
app.MapNooseOperationEvidenceFileEndpoints();
app.MapNooseEvidenceFileEndpoints();
app.MapNooseLibraryFileEndpoints();
app.MapNooseSystemEndpoints();
app.MapNooseStatisticsExportEndpoints();
app.MapNooseCalendarFeedEndpoints();
app.MapNooseRecruitingFileEndpoints();
app.MapNoosePublicWantedFileEndpoints();
app.MapNooseWantedShortLinkEndpoints();
app.MapNoosePublicLeadershipFileEndpoints();
app.MapNooseTipFileEndpoints();
app.MapNooseTicketFileEndpoints();
app.MapNooseTextImageFileEndpoints();
app.MapNoosePresentationFileEndpoints();

// apply pending migrations on startup
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // the text sweep updates whole tables, the default 30 s would abort it
    db.Database.SetCommandTimeout(TimeSpan.FromMinutes(10));
    await db.Database.MigrateAsync();
    db.Database.SetCommandTimeout((int?)null);

    // backfill or stop
    try
    {
        await using var clearanceDb = await scope.ServiceProvider
            .GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync();
        var reconciled = await NOOSE_Website.Infrastructure.ClearanceLegacyReconciler.RunAsync(clearanceDb, CancellationToken.None);
        app.Logger.LogInformation("Freigabestufen mit den alten VS-Feldern abgeglichen: {Anzahl} Zeilen geändert.", reconciled);
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex, "Abgleich der Freigabestufen fehlgeschlagen; der Start wird abgebrochen.");
        throw;
    }

    var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    if (!await roleManager.RoleExistsAsync("Admin"))
    {
        await roleManager.CreateAsync(new IdentityRole("Admin"));
    }

    // Content seeders write editorial material, and editorial material can collide with what a redaction has
    // already written - a unique slug or glossary name held by a row no seeder can see. Each one is isolated so a
    // collision costs its own content rather than the whole boot: an unhandled throw here aborts startup, systemd
    // restarts, and the site stays down until somebody edits the database by hand.
    async Task SeedAsync(string was, Func<Task> seed)
    {
        try
        {
            await seed();
        }
        catch (Exception ex)
        {
            app.Logger.LogError(ex, "Seeding {Bereich} fehlgeschlagen; der Start läuft ohne weiter.", was);
            // the failed rows are still tracked and the next seeder shares this context: it would retry them
            db.ChangeTracker.Clear();
        }
    }

    // seed the default recruiting message templates (idempotent)
    await SeedAsync("Bewerbungsvorlagen", () => NOOSE_Website.Infrastructure.RecruitingSeeder.SeedTemplatesAsync(db));

    // seed the auto-provisioned Sicherheitsüberprüfung case-document template (idempotent)
    await SeedAsync("Sicherheitsüberprüfung", () => NOOSE_Website.Infrastructure.ApplicationTemplateSeeder.SeedAsync(db));

    // seed one switch row per public module (idempotent; never overwrites a stored choice)
    await SeedAsync("Modulschalter", () => NOOSE_Website.Infrastructure.PublicModuleSeeder.SeedAsync(db));

    // seed the four editorial starter pages as drafts (idempotent; never overwrites an edited page)
    await SeedAsync("Öffentliche Seiten", () => NOOSE_Website.Infrastructure.PublicPageSeeder.SeedAsync(db));

    // seed the shipped changelog; keeps untouched lines current, never rewrites an edited one, revives nothing
    await SeedAsync("Neuerungen", () => NOOSE_Website.Infrastructure.Changelog.ChangelogSeeder.SeedAsync(db));

    // seed the shipped handbook; same promise as the changelog - an edited article is never rewritten
    await SeedAsync("Handbuch", () => NOOSE_Website.Infrastructure.Handbook.HandbookSeeder.SeedAsync(db));

    // seed the four starting warning chips (only while the table is empty; a deleted one stays deleted)
    await SeedAsync("Warnhinweise", () => NOOSE_Website.Infrastructure.WarnhinweisSeeder.SeedAsync(db));

    // seed one starting template per kind (only while the table is empty; a deleted one stays deleted)
    await SeedAsync("Bürger-Vorlagen", () => NOOSE_Website.Infrastructure.PublicTemplateSeeder.SeedAsync(db));

    // partner accounts an older build left without a unit, and the old per-tier allowlist (idempotent)
    await SeedAsync("Partner-Einheiten", () => NOOSE_Website.Services.PartnerUnitService.SyncAsync(db));

    // the one workspace row comments and follow-ups hang on (idempotent)
    await SeedAsync("Administration", () => scope.ServiceProvider
        .GetRequiredService<NOOSE_Website.Services.Administration.IAdministrationService>().EnsureWorkspaceAsync());

    // one time only
    await SeedAsync("Vorgänge entschiedener Bewerbungen", () => NOOSE_Website.Services.ApplicationCaseClosing.CloseDecidedOnceAsync(db));

    // warm the static enum-label overrides so display classes show custom names
    var labelRows = await db.EnumLabelOverrides.Select(o => new { o.List, o.Key, o.Label }).ToListAsync();
    NOOSE_Website.Models.Enums.EnumLabelText.ReplaceAll(labelRows.Select(o => (o.List, o.Key, o.Label)));

    // demo instance only (Demo:AutoSetup): seed demo data + enable demo mode without a login
    await NOOSE_Website.Infrastructure.DemoAutoSetup.RunAsync(scope.ServiceProvider, builder.Configuration, app.Logger);
}

app.Run();
