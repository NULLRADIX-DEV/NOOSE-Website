using Microsoft.Extensions.Caching.Memory;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>An empty cache of its own for one service under test.</summary>
public static class TestCache
{
    public static IMemoryCache Empty() => new MemoryCache(new MemoryCacheOptions());
}
