using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Caching.Memory;
using NOOSE_Website.Services.Handbook;

namespace NOOSE_Website.Infrastructure;

/// <summary>Remembers the glossary pass per html text and glossary generation.</summary>
/// <remarks>The output depends on the text and the glossary only, never on who views it.</remarks>
public sealed class GlossaryAnnotateCache : IDisposable
{
    public const int MaxEntries = 2000;
    public const int MaxLength = 32 * 1024;

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly MemoryCache _cache = new(new MemoryCacheOptions { SizeLimit = MaxEntries });
    private int _misses;

    /// <summary>How often the pass actually ran instead of being served from the cache.</summary>
    public int Misses => Volatile.Read(ref _misses);

    /// <summary>Same result as <see cref="GlossaryHtml.Annotate"/>, computed once per text and generation.</summary>
    public string Annotate(string html, GlossaryMatcher matcher, long glossaryGeneration)
    {
        if (string.IsNullOrEmpty(html) || matcher.IsEmpty || html.Length >= MaxLength)
        {
            return Run(html, matcher);
        }

        var key = $"{glossaryGeneration}:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(html)))}";
        if (_cache.TryGetValue(key, out string? hit) && hit is not null)
        {
            return hit;
        }

        var result = Run(html, matcher);
        if (result.Length < MaxLength)
        {
            _cache.Set(key, result, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = Lifetime });
        }
        return result;
    }

    private string Run(string html, GlossaryMatcher matcher)
    {
        Interlocked.Increment(ref _misses);
        return GlossaryHtml.Annotate(html, matcher);
    }

    public void Dispose() => _cache.Dispose();
}
