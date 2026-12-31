using System.Globalization;
using System.Security.Claims;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Services;

namespace NOOSE_Website.Authorization;

/// <summary>Typed access to the NOOSE claims of a signed-in agent.</summary>
public static class AgentPrincipalExtensions
{
    /// <summary>Identity key (GUID) of the agent, or null if not signed in.</summary>
    public static string? GetAgentId(this ClaimsPrincipal user)
        => user.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>Codename, visible to all users.</summary>
    public static string? GetCodename(this ClaimsPrincipal user)
        => user.FindFirstValue(AgentClaimTypes.Codename);

    /// <summary>Badge number, visible to all users.</summary>
    public static string? GetBadgeNumber(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(AgentClaimTypes.BadgeNumber);
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }

    public static Rank? GetRank(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(AgentClaimTypes.Rank);
        return int.TryParse(raw, out var value) && Enum.IsDefined(typeof(Rank), value)
            ? (Rank)value
            : null;
    }

    public static AgentStatus? GetStatus(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(AgentClaimTypes.Status);
        return Enum.TryParse<AgentStatus>(raw, out var value) ? value : null;
    }

    public static bool IsAdmin(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsAdmin), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Configured bootstrap admin (Discord ID in Bootstrap config); gate for demo mode and demo data.</summary>
    public static bool IsBootstrapAdmin(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsBootstrap), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Configured AI owner (Discord ID in Ki config); sole gate for changing NOOSEI quotas.</summary>
    public static bool IsAiOwner(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsAiOwner), "true", StringComparison.OrdinalIgnoreCase);

    public static bool IsTRU(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsTRU), "true", StringComparison.OrdinalIgnoreCase);

    public static bool IsHRB(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsHRB), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Claim value: program number, pipe, optional end.</summary>
    public static string ClearanceClaimValue(ClearanceProgram program, DateTime? validUntil)
    {
        var end = validUntil is { } until
            ? AsUtc(until).ToString("O", CultureInfo.InvariantCulture)
            : string.Empty;
        return $"{(int)program}|{end}";
    }

    /// <summary>Unexpired single grant; malformed claims never count.</summary>
    public static bool HoldsProgram(this ClaimsPrincipal user, ClearanceProgram program, DateTime utcNow)
    {
        foreach (var claim in user.FindAll(AgentClaimTypes.Clearance))
        {
            if (TryParseClearance(claim.Value, out var granted, out var validUntil)
                && granted == program
                && (validUntil is null || validUntil > utcNow))
            {
                return true;
            }
        }
        return false;
    }

    private static bool TryParseClearance(string value, out ClearanceProgram program, out DateTime? validUntil)
    {
        program = default;
        validUntil = null;
        var parts = value.Split('|');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || !Enum.IsDefined(typeof(ClearanceProgram), number))
        {
            return false;
        }
        program = (ClearanceProgram)number;
        if (parts[1].Length == 0)
        {
            return true;
        }
        if (!DateTime.TryParseExact(parts[1], ClearanceStampFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out var until))
        {
            return false;
        }
        validUntil = AsUtc(until);
        return true;
    }

    /// <summary>The round-trip form the claim is written in, and plain seconds without zone.</summary>
    private static readonly string[] ClearanceStampFormats = ["O", "s"];

    /// <summary>The same instant in UTC; a value without zone already counts as UTC.</summary>
    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Utc => value,
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };

    /// <summary>Home division from claim, or null outside the divisions. The Board is no value here, see <see cref="IsBoard"/>.</summary>
    public static Division? GetDivision(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(AgentClaimTypes.Division);
        return int.TryParse(raw, out var value) && Enum.IsDefined(typeof(Division), value)
            ? (Division)value
            : null;
    }

    /// <summary>Department from the claim, null while none is assigned.</summary>
    public static Department? GetDepartment(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(AgentClaimTypes.Department);
        return int.TryParse(raw, out var value) && Enum.IsDefined(typeof(Department), value)
            ? (Department)value
            : null;
    }

    /// <summary>Asks from a Discord server channel, where only Open and FAP may be shown.</summary>
    public static bool ReadsForChannel(this ClaimsPrincipal user)
        => user.HasClaim(AgentClaimTypes.ReadsForChannel, "true");

    /// <summary>The same agent asking from a server channel; reads Open and FAP, every other right is kept.</summary>
    public static ClaimsPrincipal ForChannel(this ClaimsPrincipal user)
    {
        var copy = user.Clone();
        copy.AddIdentity(new ClaimsIdentity([new Claim(AgentClaimTypes.ReadsForChannel, "true")]));
        return copy;
    }

    /// <summary>Board of Directors = by rank alone; the admin flag does not make a Board member.</summary>
    public static bool IsBoard(this ClaimsPrincipal user) => DivisionRules.IsBoard(user.GetRank());

    /// <summary>TeamLead marker (FiveM supervision); on its own grants nothing, only forms read-only supervision when combined with no admin flag.</summary>
    public static bool IsTeamLead(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsTeamLead), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Read-only public demo visitor (synthetic principal); reads everything, writes nothing.</summary>
    public static bool IsDemo(this ClaimsPrincipal user)
        => string.Equals(user.FindFirstValue(AgentClaimTypes.IsDemo), "true", StringComparison.OrdinalIgnoreCase);

    /// <summary>Read-only supervision = TeamLead without admin: reads everything but writes nothing and never sees real names.</summary>
    public static bool IsOnlyReader(this ClaimsPrincipal user)
        => user.IsTeamLead() && !user.IsAdmin();

    /// <summary>External partner agency from claim, or null for internal NOOSE agents.</summary>
    public static PartnerAgency? GetPartnerAgency(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(AgentClaimTypes.PartnerAgency);
        return int.TryParse(raw, out var value) && Enum.IsDefined(typeof(PartnerAgency), value)
            ? (PartnerAgency)value
            : null;
    }

    /// <summary>Partner unit id from claim (up to 30 s old), or null; write paths re-read it from the database.</summary>
    public static string? GetPartnerUnitId(this ClaimsPrincipal user)
        => user.IsPartner() && user.FindFirstValue(AgentClaimTypes.PartnerUnit) is { Length: > 0 } unit ? unit : null;

    /// <summary>Leads their partner unit, from claim.</summary>
    public static bool IsPartnerUnitLead(this ClaimsPrincipal user)
        => user.GetPartnerUnitId() is not null && user.FindFirstValue(AgentClaimTypes.IsPartnerUnitLead) == "true";

    /// <summary>External partner (DoJ/LSPD/LSMD): read-only, sees only released non-classified content.</summary>
    public static bool IsPartner(this ClaimsPrincipal user) => user.GetPartnerAgency() is not null;

    /// <summary>May write at all; false for read-only supervisors, partners and demo visitors. Sole source for write-control visibility.</summary>
    public static bool MayWrite(this ClaimsPrincipal user) => !user.IsOnlyReader() && !user.IsPartner() && !user.IsDemo();

    /// <summary>May contribute content (post taskforce chat, author documents) = internal writers plus partner contributors, never read-only supervision or demo.</summary>
    public static bool MayContribute(this ClaimsPrincipal user) => user.MayWrite() || user.IsPartner();

    /// <summary>May change the SAP list of a record = a writer who may read it: a listed agent, Board or admin.</summary>
    public static bool MaySapListEdit(this ClaimsPrincipal user, bool onSapList)
        => user.MayWrite() && ClearanceScope.From(user).CanSee(DocumentClassification.Sap, onSapList);

    /// <summary>May grant and revoke this program for single agents; the service rereads the row.</summary>
    public static bool MayClearanceGrant(this ClaimsPrincipal user, ClearanceProgram program)
        => user.MayWrite() && ClearanceGrantRules.MayManage(ClearanceGrantStanding.Of(user), program);

    /// <summary>May share a record into a Discord channel = internal writers. Sole source of this rule.</summary>
    public static bool MayShareToChannel(this ClaimsPrincipal user) => user.MayWrite() && user.IsInternalAgent();

    /// <summary>May set up the share channels = internal leadership with write access.</summary>
    public static bool MayManageShareChannels(this ClaimsPrincipal user) => user.MayShareToChannel() && user.IsLeadership();

    /// <summary>Leadership = rank ≥ Deputy Section Chief or admin.</summary>
    public static bool IsLeadership(this ClaimsPrincipal user)
        => user.IsAdmin() || user.GetRank() is >= RankRules.LeadershipFloor;

    /// <summary>May READ classified content = leadership or read-only supervision. Read gates only, never write/real-name.</summary>
    public static bool MayClassifiedRead(this ClaimsPrincipal user)
        => user.IsLeadership() || user.IsOnlyReader();

    /// <summary>May see ALL taskforces (without assignment) = leadership or read-only supervision. Sole source of this rule.</summary>
    public static bool MayAllTaskforcesSee(this ClaimsPrincipal user)
        => user.IsLeadership() || user.IsOnlyReader();

    /// <summary>May see an agent's real name = internal agent from Special Agent up or admin, never read-only supervision. Sole source of the real-name rule.</summary>
    public static bool MayRealNameSee(this ClaimsPrincipal user)
        => user.IsInternalAgent() && !user.IsOnlyReader()
           && (user.IsAdmin() || user.GetRank() is >= Rank.SpecialAgent);

    /// <summary>May use the counter-intelligence cockpit = leadership but never read-only supervision (it would audit itself). Sole source of this rule.</summary>
    public static bool MayCounterIntel(this ClaimsPrincipal user) => user.IsLeadership() && !user.IsOnlyReader();

    /// <summary>May set "secured state-threatening" directly = rank ≥ Senior Special Agent or admin.</summary>
    public static bool MayHighestClassification(this ClaimsPrincipal user)
        => user.IsAdmin() || user.GetRank() is >= Rank.SeniorSpecialAgent;

    /// <summary>May take something out of the evidence room = rank ≥ Senior Special Agent or admin. Sole source of this rule.</summary>
    public static bool MayEvidenceWithdraw(this ClaimsPrincipal user)
        => user.IsAdmin() || user.GetRank() is >= Rank.SeniorSpecialAgent;

    /// <summary>May pay money out of a treasury account = rank ≥ Senior Special Agent or admin. Sole source of this rule.</summary>
    public static bool MayKassenWithdraw(this ClaimsPrincipal user)
        => user.IsAdmin() || user.GetRank() is >= Rank.SeniorSpecialAgent;

    /// <summary>May file a treasury booking of this kind: deposit any writer, withdrawal Senior Special Agent, setting the balance leadership.</summary>
    public static bool MayKassenBook(this ClaimsPrincipal user, KassenBuchungArt kind)
        => user.MayWrite() && kind switch
        {
            KassenBuchungArt.Einzahlung => true,
            KassenBuchungArt.Auszahlung => user.MayKassenWithdraw(),
            // fail closed: correction and anything unknown
            _ => user.IsLeadership(),
        };

    /// <summary>May READ meeting agendas and minutes = highest-classification rank or read-only supervision. Sole source of this rule.</summary>
    public static bool MayMeetingRead(this ClaimsPrincipal user)
        => user.MayHighestClassification() || user.IsOnlyReader();

    /// <summary>Coarse promotion gate: Deputy Section Chief or higher, or admin.</summary>
    /// <remarks>Which agent and which rank is the fine gate, <see cref="PromotionRules"/>.</remarks>
    public static bool MayPromotionDecide(this ClaimsPrincipal user)
        => user.IsAdmin() || user.GetRank() is >= PromotionRules.DeciderFloor;

    /// <summary>May move an agent between divisions = Board or admin. Sole source of this rule.</summary>
    public static bool MayDivisionSet(this ClaimsPrincipal user) => user.IsAdmin() || user.IsBoard();

    /// <summary>May request a warrant = internal agent with write access, never the team lead. Sole source of this rule.</summary>
    /// <remarks>The team lead is excluded even as admin: the requester's codename is shown, and supervision stays RP-wide invisible.</remarks>
    public static bool MayWarrantRequest(this ClaimsPrincipal user)
        => user.MayWrite() && user.IsInternalAgent() && !user.IsTeamLead();

    /// <summary>May sign, refuse or cancel a warrant = a warrant requester who is also leadership. Sole source of this rule.</summary>
    public static bool MayWarrantSign(this ClaimsPrincipal user)
        => user.MayWarrantRequest() && user.IsLeadership();

    /// <summary>Public applicant (status Applicant): portal-only access, never an internal agent.</summary>
    public static bool IsApplicant(this ClaimsPrincipal user) => user.GetStatus() == AgentStatus.Applicant;

    /// <summary>May act in the applicant portal: an applicant, a partner without giving up partner access, or an agent in service.</summary>
    /// <remarks>
    /// A partner keeps status Active while applying — the application is a row of its own, not an account state — so
    /// the portal cannot gate on <see cref="IsApplicant"/> alone. Mirrors the partner carve-out of
    /// <c>ReadOnlyBarrierInterceptor</c> (partner, but neither supervision nor demo), so guard and interceptor agree.
    /// </remarks>
    public static bool MayApply(this ClaimsPrincipal user)
        => user.IsApplicant() || (user.IsPartner() && !user.IsOnlyReader() && !user.IsDemo()) || user.AppliesInternally();

    /// <summary>An agent in service who applies for another post; keeps every right meanwhile.</summary>
    public static bool AppliesInternally(this ClaimsPrincipal user)
        => user.GetStatus() == AgentStatus.Active && user.MayWrite();

    /// <summary>HRB member or leadership: handbook editing, evaluations and career requirements.</summary>
    public static bool IsHrbOrLeadership(this ClaimsPrincipal user) => user.IsHRB() || user.IsLeadership();

    /// <summary>Recruiting, tests, onboarding and departments = Administration members, plus the supervision reading.</summary>
    /// <remarks>Division leads without the flag stay out, this is the Administration's job.</remarks>
    public static bool MayStaffing(this ClaimsPrincipal user) => user.IsAdministrationMember() || user.IsOnlyReader();

    /// <summary>The write half of <see cref="MayStaffing"/>, also the right to assign departments.</summary>
    public static bool MayStaffingWrite(this ClaimsPrincipal user) => user.MayWrite() && user.IsAdministrationMember();

    /// <summary>May tick modules = staffing writers or internal writers from Assistant Special Agent in Charge.</summary>
    public static bool MayModuleMark(this ClaimsPrincipal user)
        => user.MayStaffingWrite()
           || (user.MayWrite() && user.IsInternalAgent() && user.GetRank() is >= Rank.AssistantSpecialAgentInCharge);

    /// <summary>Works in the Administration Division workspace = the division, the Board or an admin; never a partner. Sole source of this rule.</summary>
    /// <remarks>A Section Chief without the flag stays out on purpose: proceedings against Administration staff belong to the Board.</remarks>
    public static bool IsAdministrationMember(this ClaimsPrincipal user)
        => !user.IsPartner() && (user.IsHRB() || user.IsBoard() || user.IsAdmin());

    /// <summary>May open the Administration workspace = a member or the read-only supervision.</summary>
    public static bool MayAdministrationRead(this ClaimsPrincipal user)
        => user.IsAdministrationMember() || user.IsOnlyReader();

    /// <summary>May write in the Administration workspace = a member who may write at all.</summary>
    public static bool MayAdministrationWrite(this ClaimsPrincipal user)
        => user.MayWrite() && user.IsAdministrationMember();

    /// <summary>May read the leadership parts of personnel files (comments, supervision sheet, terminations, firearm use) = leadership, supervision or the Administration Division; never a partner.</summary>
    public static bool MayPersonnelRead(this ClaimsPrincipal user)
        => !user.IsPartner() && (user.MayClassifiedRead() || user.IsAdministrationMember());

    /// <summary>May read the citizen ticket desk = leadership, supervision or the Administration Division; answering stays with leadership.</summary>
    public static bool MayTicketRead(this ClaimsPrincipal user)
        => user.IsInternalAgent() && (user.MayClassifiedRead() || user.IsAdministrationMember());

    /// <summary>May write personnel matters (notes, promotion requests, awards) = leadership or the Administration Division, both with write access.</summary>
    public static bool MayPersonnelWrite(this ClaimsPrincipal user)
        => user.MayWrite() && !user.IsPartner() && (user.IsLeadership() || user.IsAdministrationMember());

    /// <summary>Citizen (status Civilian): public-area account only, never an agent and never an applicant.</summary>
    public static bool IsCitizen(this ClaimsPrincipal user) => user.GetStatus() == AgentStatus.Civilian;

    /// <summary>May enter the citizen area = every signed-in account; Civilian only means the account has nothing else.</summary>
    public static bool MayUseCitizenPortal(this ClaimsPrincipal user) => user.Identity?.IsAuthenticated == true;

    /// <summary>May act as a private person in the citizen area (civilian identity, ticket, tip) = every signed-in account; only the synthetic demo visitor is out. Sole source of this rule.</summary>
    /// <remarks>
    /// Partner and read-only supervision are in on purpose, unlike <see cref="MayWrite"/>: behind both accounts sits
    /// a person who plays a civilian on the server, and what they file out of that identity is not a write into the
    /// record stock. The demo visitor is the one exclusion, because it is nobody: a synthetic principal shared by
    /// every anonymous guest, so its "own" tickets would be everyone's.
    /// </remarks>
    public static bool MayCitizenSubmit(this ClaimsPrincipal user)
        => user.MayUseCitizenPortal() && !user.IsDemo();

    /// <summary>An in-house account: released, not external. The read-only supervision is one, a partner is not.</summary>
    /// <remarks>
    /// Active alone does the work of four exclusions — Pending, Blocked, Applicant and Civilian all fail it — so a
    /// caller does not have to remember which of them still carries an agent id.
    /// </remarks>
    public static bool IsInternalAgent(this ClaimsPrincipal user)
        => user.GetStatus() == AgentStatus.Active
           && !user.IsPartner()
           && !string.IsNullOrEmpty(user.GetAgentId());

    /// <summary>May report a firearm use = an in-house account that may write; never partner, team lead (admin flag or not) or demo. Sole source of this rule.</summary>
    public static bool MayReportFirearmUse(this ClaimsPrincipal user)
        => user.IsInternalAgent() && user.MayWrite() && !user.IsTeamLead();
}
