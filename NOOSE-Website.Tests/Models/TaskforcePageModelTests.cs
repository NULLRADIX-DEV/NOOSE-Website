using NOOSE_Website.Data.Entities.Taskforces;
using NOOSE_Website.Models.Common;
using NOOSE_Website.Models.Enums;
using NOOSE_Website.Models.Nr;
using NOOSE_Website.Models.Organisations;
using NOOSE_Website.Models.Taskforces;

namespace NOOSE_Website.Tests.Models;

/// <summary>Sections, facts, list, editor comparison and chat rules of the taskforce pages.</summary>
public sealed class TaskforcePageModelTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private static List<string> Slugs(OrgSectionContext context)
        => OrgSections.For(TaskforceSections.All, context, TaskforceSections.ListAddress).Select(l => l.Slug).ToList();

    private static TaskforceListItem Row(string id, bool archived = false, TaskforceStatus status = TaskforceStatus.Approved,
        int age = 1)
        => new(id, "FIB-TF-" + id, "Einheit " + id, TaskforceScope.InternalAgency, status, false, archived, "Auftrag.",
            Now.AddDays(-age), RecencyLevel.Fresh);

    [Fact]
    public void A_partner_gets_neither_agents_nor_the_brief_nor_the_editor()
    {
        var slugs = Slugs(new OrgSectionContext("tf", "Hafen", IsPartner: true));

        Assert.Contains(TaskforceSections.Chat, slugs);
        Assert.DoesNotContain(TaskforceSections.Agents, slugs);
        Assert.DoesNotContain("ki-kurzbrief", slugs);
        Assert.DoesNotContain(OrgSections.Edit, slugs);
    }

    [Fact]
    public void A_partner_gets_only_the_released_sections()
    {
        var slugs = Slugs(new OrgSectionContext("tf", "Hafen", IsPartner: true,
            VisibleTabs: new HashSet<string> { TaskforceSections.Master }));

        Assert.Contains(TaskforceSections.Master, slugs);
        Assert.DoesNotContain(TaskforceSections.Chat, slugs);
        Assert.DoesNotContain(TaskforceSections.Investigations, slugs);
    }

    [Fact]
    public void A_reader_sees_the_sections_without_the_editor()
    {
        var slugs = Slugs(new OrgSectionContext("tf", "Hafen"));

        Assert.Contains(TaskforceSections.Agents, slugs);
        Assert.DoesNotContain(OrgSections.Edit, slugs);
    }

    [Fact]
    public void A_partner_gets_neither_lead_nor_number_of_agents()
    {
        var record = new Taskforce { Id = "tf", Name = "Hafen", CreatedAt = Now };
        (NamedAgent, TaskforceRole)[] leads = [(new("a1", "Wolf"), TaskforceRole.LeadInvestigator)];

        var head = TaskforceRecord.Facts(record, leads, true).Select(f => f.Label).ToList();
        var details = TaskforceRecord.DetailFacts(record, leads, 4, null, true, Now).Select(f => f.Label).ToList();

        Assert.Equal(["Status", "Eröffnet"], head);
        Assert.DoesNotContain("Leitung", details);
        Assert.DoesNotContain("Agenten", details);
    }

    [Fact]
    public void The_head_names_three_figures_and_the_line_under_the_name_the_secrecy()
    {
        var record = new Taskforce
        {
            Id = "tf", Name = "Hafen", CaseNumber = "FIB-TF-1", IsClassified = true, CreatedAt = Now,
        };

        var head = TaskforceRecord.Facts(record, [(new("a1", "Wolf"), TaskforceRole.LeadInvestigator)], false);

        Assert.Equal(["Status", "Leitung", "Eröffnet"], head.Select(f => f.Label));
        Assert.Equal("Taskforce, FIB-TF-1, Verschlusssache", TaskforceRecord.Alias(record));
    }

    [Fact]
    public void Unread_messages_give_one_line_and_none_without_any()
    {
        Assert.Null(TaskforceRecord.UnreadLine("tf", 0));
        Assert.Equal("/taskforces/tf?tab=chat", TaskforceRecord.UnreadLine("tf", 2)?.Href);
    }

    [Fact]
    public void The_list_keeps_the_archive_apart_and_sorts_the_newest_first()
    {
        var rows = new[] { Row("1", age: 5), Row("2", archived: true), Row("3", age: 2) };

        var active = rows.Where(r => TaskforceListRules.Matches(r, new TaskforceListFilter(), null));

        Assert.Equal(["3", "1"], TaskforceListRules.Ordered(active, TaskforceListRules.DefaultOrder).Select(r => r.Id));
        Assert.Equal(["2"], rows.Where(r => TaskforceListRules.Matches(r, new(Archive: ArchiveFilter.Only), null)).Select(r => r.Id));
    }

    [Fact]
    public void A_row_says_its_unread_messages_before_anything_else()
    {
        var view = TaskforceListRules.View(Row("1", archived: true), 3);

        Assert.Equal("3 neue Nachrichten", view.Status);
        Assert.True(view.StatusUrgent);
        Assert.Equal("Archiviert", TaskforceListRules.View(Row("1", archived: true), 0).Status);
    }

    [Fact]
    public void Only_a_field_both_changed_differently_is_a_conflict()
    {
        var loaded = new TaskforceEditorInput { Name = "Alt", Purpose = "A" };
        var mine = TaskforceEditRules.Copy(loaded);
        mine.Name = "Meins";
        var stored = TaskforceEditRules.Copy(loaded);
        stored.Name = "Deins";
        stored.Purpose = "B";

        var conflicts = TaskforceEditRules.Conflicts(mine, loaded, stored);
        TaskforceEditRules.Rebase(mine, loaded, stored);

        Assert.Equal(TaskforceField.Name, Assert.Single(conflicts).Field);
        Assert.Equal("Meins", mine.Name);
        Assert.Equal("B", mine.Purpose);
    }

    [Fact]
    public void The_divider_stands_above_the_first_news_of_others()
    {
        TaskforceMessage[] messages =
        [
            new() { Id = "a", CreatedAt = Now.AddHours(-3), CreatedById = "other" },
            new() { Id = "b", CreatedAt = Now.AddHours(-1), CreatedById = "me" },
            new() { Id = "c", CreatedAt = Now, CreatedById = "other" },
        ];

        Assert.Equal("c", TaskforceChatRules.FirstNewId(messages, new TaskforceReadState(Now.AddHours(-2), 1), "me"));
        Assert.Null(TaskforceChatRules.FirstNewId(messages, TaskforceReadState.None, "me"));
    }

    [Fact]
    public void A_message_on_paper_names_no_hidden_record()
    {
        var text = TaskforceChatRules.PlainText(
            [new MentionSegment(false, "Siehe "), new MentionSegment(true, "Geheimname", "Person", Hidden: true)]);

        Assert.StartsWith("Siehe ", text);
        Assert.DoesNotContain("Geheimname", text);
    }
}
