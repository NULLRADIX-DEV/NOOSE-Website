using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using NOOSE_Website.Services;

namespace NOOSE_Website.Components.Common.Nr;

/// <summary>Writes text so that no case number breaks at its hyphens.</summary>
public static partial class CaseNumberText
{
    public static RenderFragment Of(string? text) => builder => Write(builder, text);

    public static void Write(RenderTreeBuilder builder, string? text)
    {
        builder.OpenRegion(0);
        var rest = 0;
        foreach (var number in Number().EnumerateMatches(text))
        {
            builder.AddContent(0, text![rest..number.Index]);
            builder.OpenElement(1, "span");
            builder.AddAttribute(2, "class", "nummer");
            builder.AddContent(3, text.Substring(number.Index, number.Length));
            builder.CloseElement();
            rest = number.Index + number.Length;
        }
        builder.AddContent(4, rest == 0 ? text : text![rest..]);
        builder.CloseRegion();
    }

    [GeneratedRegex(NooseiCitations.CaseNumberPattern)]
    private static partial Regex Number();
}
