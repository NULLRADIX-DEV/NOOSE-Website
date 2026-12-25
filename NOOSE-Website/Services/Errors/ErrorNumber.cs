using System.Buffers.Binary;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace NOOSE_Website.Services.Errors;

/// <summary>The short number of an unexpected error: same type at the same place, same number.</summary>
public static partial class ErrorNumber
{
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    private const int Digits = 5;
    private const string Prefix = "F-";

    private static readonly ConditionalWeakTable<Exception, string> Numbers = new();

    /// <summary>Number of an exception; it keeps the first one even if rethrown elsewhere.</summary>
    public static string For(Exception ex)
        => Numbers.GetValue(Unwrap(ex), static e => Hash($"{e.GetType().FullName}|{Place(e)}"));

    /// <summary>Number of an error that was only logged.</summary>
    public static string ForLog(string category, string template)
        => Hash($"{category}|{ErrorText.Clean(template)}");

    /// <summary>The method of our code that failed, without compiler names.</summary>
    public static string Place(Exception ex)
    {
        var real = Unwrap(ex);
        var method = OwnMethod(real) ?? real.TargetSite;
        return method?.DeclaringType is { } type
            ? Describe(type, method.Name)
            : real.GetType().FullName ?? real.GetType().Name;
    }

    /// <summary>A typed number in its stored form; null if it is none.</summary>
    public static string? Normalize(string? typed)
    {
        if (typed is null)
        {
            return null;
        }
        var text = typed.Replace(" ", "").Replace("-", "").ToUpperInvariant();
        // F is a digit too
        if (text.Length == Digits + 1 && text[0] == 'F')
        {
            text = text[1..];
        }
        return text.Length == Digits && text.All(Alphabet.Contains) ? Prefix + text : null;
    }

    internal static Exception Unwrap(Exception ex)
    {
        while (true)
        {
            var inner = ex switch
            {
                TargetInvocationException invocation => invocation.InnerException,
                AggregateException { InnerExceptions.Count: 1 } aggregate => aggregate.InnerExceptions[0],
                _ => null,
            };
            if (inner is null)
            {
                return ex;
            }
            ex = inner;
        }
    }

    private static MethodBase? OwnMethod(Exception ex)
        => new StackTrace(ex, false).GetFrames()
            .Select(f => f.GetMethod())
            .FirstOrDefault(m => m is not null && ErrorRules.IsOwn(m.Module.Assembly)
                                 && !ErrorRules.IsCompilerHelper(m.DeclaringType));

    // walks out of <SaveAsync>d__3 and <>c__DisplayClass1_0
    private static string Describe(Type type, string name)
    {
        while (type is { IsNested: true, DeclaringType: { } outer } && type.Name.StartsWith('<'))
        {
            if (name == "MoveNext" && CompilerName().IsMatch(type.Name))
            {
                name = type.Name;
            }
            type = outer;
        }
        if (CompilerName().Match(name) is { Success: true } match)
        {
            name = match.Groups[1].Value;
        }
        // no type arguments
        if (type.IsGenericType)
        {
            type = type.GetGenericTypeDefinition();
        }
        var owner = (type.FullName ?? type.Name).Replace('+', '.');
        const string root = "NOOSE_Website.";
        if (owner.StartsWith(root, StringComparison.Ordinal))
        {
            owner = owner[root.Length..];
        }
        return $"{owner}.{name}";
    }

    private static string Hash(string source)
    {
        var value = BinaryPrimitives.ReadUInt64BigEndian(SHA256.HashData(Encoding.UTF8.GetBytes(source)));
        var digits = new char[Digits];
        for (var i = 0; i < digits.Length; i++)
        {
            digits[i] = Alphabet[(int)(value % (ulong)Alphabet.Length)];
            value /= (ulong)Alphabet.Length;
        }
        return Prefix + new string(digits);
    }

    [GeneratedRegex(@"^<+([^<>|]+)>")]
    private static partial Regex CompilerName();
}
