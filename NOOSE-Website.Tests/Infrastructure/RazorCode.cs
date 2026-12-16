using System.Text.RegularExpressions;

namespace NOOSE_Website.Tests.Infrastructure;

/// <summary>Source-scan helpers for the <c>@code</c> block of a Razor file.</summary>
public static class RazorCode
{
    /// <summary>Members of the @code block, cut at the closing brace or semicolon of each top-level member.</summary>
    public static List<string> SplitMembers(string razor)
    {
        var start = razor.IndexOf('{', razor.IndexOf("@code", StringComparison.Ordinal)) + 1;
        var members = new List<string>();
        var depth = 0;
        var memberStart = start;
        for (var i = start; i < razor.Length; i++)
        {
            if (razor[i] == '}' && depth == 0)
            {
                break;
            }
            depth += razor[i] == '{' ? 1 : razor[i] == '}' ? -1 : 0;
            if ((razor[i] == '}' || razor[i] == ';') && depth == 0)
            {
                members.Add(razor[memberStart..(i + 1)]);
                memberStart = i + 1;
            }
        }
        return members;
    }

    /// <summary>Name of a method member, empty for fields and properties.</summary>
    public static string MemberName(string member)
        => Regex.Match(member, @"(\w+)\s*\([^)]*\)\s*(=>|\{)").Groups[1].Value;
}
