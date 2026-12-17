namespace NOOSE_Website.Components.Common.Shared;

/// <summary>Takes a list the page already loaded instead of loading it again.</summary>
public static class PreloadedList
{
    public static async Task<List<T>> OrLoadAsync<T>(IReadOnlyList<T>? preloaded, Func<Task<List<T>>> load)
        => preloaded is null ? await load() : preloaded.ToList();
}
