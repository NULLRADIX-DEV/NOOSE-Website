using Microsoft.AspNetCore.Components;
using NOOSE_Website.Navigation.Shell;

namespace NOOSE_Website.Services;

/// <summary>What the current page tells the shell: sections, side content and layout width.</summary>
public sealed class ShellPageState
{
    private readonly List<SectionSet> _sections = [];
    private readonly List<SideContent> _sides = [];
    private readonly List<Column> _columns = [];
    private readonly List<Mark> _wide = [];
    private readonly List<Mark> _large = [];
    private readonly List<Mark> _public = [];

    /// <summary>A list page, with room for the preview under the stage.</summary>
    public const string ListView = "liste";

    /// <summary>A record page, the stage takes the full height.</summary>
    public const string RecordView = "akte";

    /// <summary>Raised after anything published changed.</summary>
    public event Action? Changed;

    /// <summary>Sections of the latest publisher.</summary>
    public IReadOnlyList<PageSection> Sections => _sections.Count > 0 ? _sections[^1].Sections : [];

    /// <summary>Open section of the latest publisher.</summary>
    public string? ActiveSlug => _sections.Count > 0 ? _sections[^1].ActiveSlug : null;

    /// <summary>Extra content for the side list.</summary>
    public RenderFragment? Side => _sides.Count > 0 ? _sides[^1].Content : null;

    /// <summary>True when the side content is the whole side list.</summary>
    public bool SideAlone => _sides.Count > 0 && _sides[^1].Alone;

    /// <summary>True when the page asked for the narrow text column.</summary>
    public bool UsesColumn => _columns.Count > 0;

    /// <summary>True without a text column or when asked for: the page takes the width, the stage is gone.</summary>
    public bool Wide => _wide.Count > 0 || (_columns.Count == 0 && _large.Count == 0);

    /// <summary>True when the stage takes most of the width, beside a narrow list.</summary>
    public bool LargeStage => _large.Count > 0;

    /// <summary>True on a public page: same frame, no side list and no agent tools.</summary>
    public bool Public => _public.Count > 0;

    /// <summary>View the page asked for; null leaves it to the address.</summary>
    public string? View => _large.Count > 0 ? RecordView : _columns.Count > 0 ? _columns[^1].View : null;

    /// <summary>Offers the page's sections until disposed.</summary>
    public IDisposable Publish(IReadOnlyList<PageSection> sections, string? activeSlug, Func<string, Task> open)
        => Add(_sections, new SectionSet(this, sections, activeSlug, open));

    /// <summary>Fills the side list until disposed; alone, it replaces the built-in blocks.</summary>
    public IDisposable PublishSide(RenderFragment side, bool alone = false) => Add(_sides, new SideContent(this, side, alone));

    /// <summary>Tells the shell that published content changed.</summary>
    public void Refresh() => Changed?.Invoke();

    /// <summary>Keeps the page in the text column until disposed; pages are wide otherwise.</summary>
    public IDisposable UseColumn(string? view = null) => Add(_columns, new Column(this, view));

    /// <summary>Keeps the page wide until disposed, whatever its blocks ask for.</summary>
    public IDisposable UseWide() => Add(_wide, new Mark(this, _wide));

    /// <summary>Gives the stage the large share until disposed.</summary>
    public IDisposable UseLargeStage() => Add(_large, new Mark(this, _large));

    /// <summary>Marks the page as public until disposed.</summary>
    public IDisposable UsePublic() => Add(_public, new Mark(this, _public));

    /// <summary>Opens a published section.</summary>
    public Task OpenAsync(string slug) => _sections.Count > 0 ? _sections[^1].Open(slug) : Task.CompletedTask;

    private T Add<T>(List<T> list, T item)
    {
        list.Add(item);
        Changed?.Invoke();
        return item;
    }

    private void Remove<T>(List<T> list, T item)
    {
        if (list.Remove(item))
        {
            Changed?.Invoke();
        }
    }

    private sealed class SectionSet(ShellPageState owner, IReadOnlyList<PageSection> sections, string? activeSlug,
        Func<string, Task> open) : IDisposable
    {
        public IReadOnlyList<PageSection> Sections { get; } = sections;
        public string? ActiveSlug { get; } = activeSlug;
        public Func<string, Task> Open { get; } = open;

        public void Dispose() => owner.Remove(owner._sections, this);
    }

    private sealed class SideContent(ShellPageState owner, RenderFragment content, bool alone) : IDisposable
    {
        public RenderFragment Content { get; } = content;
        public bool Alone { get; } = alone;

        public void Dispose() => owner.Remove(owner._sides, this);
    }

    private sealed class Mark(ShellPageState owner, List<Mark> list) : IDisposable
    {
        public void Dispose() => owner.Remove(list, this);
    }

    private sealed class Column(ShellPageState owner, string? view) : IDisposable
    {
        public string? View { get; } = view;

        public void Dispose() => owner.Remove(owner._columns, this);
    }
}
