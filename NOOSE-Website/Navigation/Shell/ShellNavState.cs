namespace NOOSE_Website.Navigation.Shell;

/// <summary>Where the viewer is and which area is opened above the page.</summary>
public sealed class ShellNavState
{
    /// <summary>Catalog key of the page, or null.</summary>
    public string? CurrentKey { get; private set; }

    /// <summary>Opened area; null shows the page's own.</summary>
    public NavArea? Opened { get; private set; }

    /// <summary>Relative path of the page without query.</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>Takes over a new page and closes any opened area.</summary>
    public void Navigate(string path)
    {
        Path = path.Split('?', '#')[0].Trim('/');
        CurrentKey = NavCatalog.ByRoute(path)?.Key;
        Opened = null;
    }

    /// <summary>Opens an area; the own or already open one returns to the page's row.</summary>
    public void Toggle(NavArea area)
    {
        var own = CurrentKey is null ? null : NavCatalog.ByKey(CurrentKey)?.Area;
        Opened = area == own || area == Opened ? null : area;
    }

    /// <summary>Returns to the page's own row.</summary>
    public void Close() => Opened = null;
}
