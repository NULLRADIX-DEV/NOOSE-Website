using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Resource limits and hygiene of the compose files, held by source scan.</summary>
public class ComposeScanTests
{
    [Fact]
    public void Fib_web_gets_four_cpus_and_db_two()
    {
        var compose = File.ReadAllText(Path.Combine(DeployRoot(), "fib", "compose.yml"));

        Assert.Equal("4", Limit(compose, "web", "cpus"));
        Assert.Equal("2", Limit(compose, "db", "cpus"));
    }

    [Fact]
    public void Frozen_production_compose_is_unchanged()
    {
        var compose = File.ReadAllText(Path.Combine(DeployRoot(), "compose.yml"));

        Assert.Equal("2", Limit(compose, "web", "cpus"));
    }

    [Fact]
    public void Demo_limits_are_unchanged()
    {
        var compose = File.ReadAllText(Path.Combine(DeployRoot(), "demo", "compose.yml"));

        Assert.Equal("1", Limit(compose, "web", "cpus"));
        Assert.Equal("512m", Limit(compose, "web", "mem_limit"));
        Assert.Equal("1", Limit(compose, "db", "cpus"));
        Assert.Equal("384m", Limit(compose, "db", "mem_limit"));
    }

    [Fact]
    public void Previews_live_on_the_persistent_volume()
    {
        Assert.StartsWith("App_Data/", new NOOSE_Website.Infrastructure.Storage.FileUploadOptions().VariantsPath);
        foreach (var file in new[] { Path.Combine("fib", "compose.yml"), Path.Combine("demo", "compose.yml"), "compose.yml" })
        {
            Assert.Contains("- ./data:/app/App_Data", File.ReadAllText(Path.Combine(DeployRoot(), file)));
        }
    }

    [Fact]
    public void Compose_files_carry_no_comments()
    {
        var files = Directory.GetFiles(DeployRoot(), "compose.yml", SearchOption.AllDirectories);

        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var comments = File.ReadLines(file).Where(l => l.TrimStart().StartsWith('#')).ToList();
            Assert.True(comments.Count == 0, $"{file} carries comments");
        }
    }

    [Fact]
    public void Fib_memory_limit_is_unchanged()
    {
        var compose = File.ReadAllText(Path.Combine(DeployRoot(), "fib", "compose.yml"));

        Assert.Equal("1536m", Limit(compose, "web", "mem_limit"));
        Assert.Equal("1536m", Limit(compose, "db", "mem_limit"));
    }

    private static string Limit(string compose, string service, string key)
    {
        var block = Regex.Match(compose, $@"(?ms)^  {service}:\r?\n(.*?)(?=^  \w[\w-]*:\r?\n|\z)");
        Assert.True(block.Success, $"service {service} missing");
        var value = Regex.Match(block.Groups[1].Value, $@"(?m)^    {key}:\s*(\S+)\s*$");
        Assert.True(value.Success, $"{service}.{key} missing");
        return value.Groups[1].Value;
    }

    private static string DeployRoot([CallerFilePath] string here = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", "..", "deploy"));
}
