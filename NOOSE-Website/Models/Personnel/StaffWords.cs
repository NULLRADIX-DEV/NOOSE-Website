using NOOSE_Website.Data.Entities;
using NOOSE_Website.Models.Analysis;
using NOOSE_Website.Models.Decorations;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.People;
using NOOSE_Website.Models.Scenes;
using NOOSE_Website.Services;

namespace NOOSE_Website.Models.Personnel;

/// <summary>What an account is called and how it looks, the same on every page of the personnel area.</summary>
public static class StaffWords
{
    private static readonly HairStyle[] Hair =
        [HairStyle.Short, HairStyle.Quiff, HairStyle.Spiky, HairStyle.Curls, HairStyle.Bob, HairStyle.Long, HairStyle.Ponytail, HairStyle.Bun, HairStyle.Shaved];

    private static readonly NoseShape[] Noses = [NoseShape.Small, NoseShape.Straight, NoseShape.Upturned];

    public static string Name(string? codename) => string.IsNullOrWhiteSpace(codename) ? "Unbenannter Agent" : codename;

    public static string Name(Agent agent) => Name(agent.Codename);

    /// <summary>Board or division; null for an account without a rank.</summary>
    public static string? Unit(Agent agent)
        => DivisionRules.Of(agent) is { IsNone: false } unit ? DivisionRules.Label(unit) : null;

    /// <summary>The department, or that one is missing.</summary>
    public static string? Department(Agent agent)
        => DepartmentRules.IsPending(agent) ? DepartmentRules.PendingLabel
            : agent.Department is { } department ? DepartmentDisplay.Short(department) : null;

    public static string? Rank(Agent agent) => agent.Rank is null ? null : DivisionRules.RankName(agent);

    /// <summary>Agency and unit of a partner account.</summary>
    public static string Partner(Agent agent)
    {
        var agency = PartnerAgencyDisplay.Name(agent.PartnerAgency);
        var unit = PartnerUnitDisplay.Name(agent.PartnerUnitId);
        return string.IsNullOrWhiteSpace(unit) ? agency : $"{agency}, {unit}";
    }

    /// <summary>Time in service in words, "seit 14 Monaten dabei".</summary>
    public static string? Since(DateTime? releasedUtc, DateTime nowUtc)
    {
        if (releasedUtc is not { } start || start > nowUtc)
        {
            return null;
        }
        var (from, to) = (MonthWords.Local(start).Date, MonthWords.Local(nowUtc).Date);
        var days = (to - from).Days;
        var months = (to.Year - from.Year) * 12 + to.Month - from.Month - (to.Day < from.Day ? 1 : 0);
        return days switch
        {
            0 => "seit heute dabei",
            1 => "seit gestern dabei",
            < 14 => $"seit {NumberWords.Of(days)} Tagen dabei",
            _ when months < 2 => $"seit {NumberWords.Of(days / 7)} Wochen dabei",
            _ when months < 24 => $"seit {NumberWords.Of(months)} Monaten dabei",
            _ => $"seit {NumberWords.Of(months / 12)} Jahren dabei",
        };
    }

    /// <summary>Honours by name, the rest as a number.</summary>
    public static string? Honours(IReadOnlyList<DecorationPlaqueView>? plaques, int limit = 2)
    {
        if (plaques is not { Count: > 0 })
        {
            return null;
        }
        var names = plaques.Take(limit).Select(p => p.Count > 1 ? $"{p.Name} ({p.Count}×)" : p.Name).ToList();
        if (plaques.Count > limit)
        {
            names.Add(plaques.Count - limit == 1 ? "ein weiteres" : $"{NumberWords.Of(plaques.Count - limit)} weitere");
        }
        return NumberWords.Join(names);
    }

    /// <summary>The released picture of the agent, else a drawn head that stays the same for the same account.</summary>
    public static Scene Picture(string agentId, string? avatar, string name, string? note)
        => AgentAvatar.MediumUrl(avatar) is { } url ? Scenes.Scenes.Photo(url, name, note) : Scenes.Scenes.Portrait(Look(agentId));

    public static Scene Picture(Agent agent, string? note = null)
        => AgentAvatar.MediumUrl(agent.AvatarFileName) is null ? Scenes.Scenes.Portrait(Look(agent))
            : Picture(agent.Id, agent.AvatarFileName, Name(agent), note ?? Rank(agent));

    /// <summary>The chosen look where it can be drawn, else the head made of the id.</summary>
    public static PersonLook Look(Agent agent) => PersonLook.Parse(agent.Look) is { Drawable: true } chosen ? chosen : Look(agent.Id);

    /// <summary>A head made of the id alone: hair, colour and nose, nothing that could be read as a description.</summary>
    public static PersonLook Look(string agentId)
    {
        // stable across restarts
        var seed = agentId.Aggregate(17u, (sum, c) => unchecked(sum * 31 + c));
        return new PersonLook
        {
            Hair = Hair[seed % (uint)Hair.Length],
            Nose = Noses[seed / 97 % (uint)Noses.Length],
        };
    }
}
