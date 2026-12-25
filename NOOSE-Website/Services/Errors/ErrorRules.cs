using System.Reflection;
using Microsoft.AspNetCore.Connections;
using Microsoft.JSInterop;

namespace NOOSE_Website.Services.Errors;

/// <summary>Limits of the error overview and what counts as a fault of the program.</summary>
public static class ErrorRules
{
    /// <summary>Distinct numbers held in memory between two writes.</summary>
    public const int MaxPending = 200;

    /// <summary>Longest stored trace.</summary>
    public const int MaxTraceLength = 8000;

    /// <summary>Longest stored text.</summary>
    public const int MaxTextLength = 1000;

    /// <summary>Days an error is kept.</summary>
    public const int RetentionDays = 90;

    // test seam only
    internal static Assembly? TestAssembly { get; set; }

    /// <summary>True for a cancelled request or a lost connection; an HTTP timeout counts.</summary>
    public static bool IsIgnored(Exception ex)
    {
        if (ex is not AggregateException aggregate)
        {
            return IsBreakOff(ex);
        }
        // cancelled bundles too
        var inner = aggregate.Flatten().InnerExceptions;
        return inner.Count > 0 && inner.All(IsBreakOff);
    }

    private static bool IsBreakOff(Exception ex)
        => ex is OperationCanceledException && ex.InnerException is not TimeoutException
           || ex is JSDisconnectedException or ConnectionResetException or ConnectionAbortedException;

    /// <summary>True for a refusal our own code words for the user.</summary>
    public static bool IsHint(Exception ex)
    {
        if (!IsThrownByOwn(ex) || IsCompilerHelper(ex.TargetSite?.DeclaringType))
        {
            return false;
        }
        // exact, not derived
        var type = ex.GetType();
        return type == typeof(InvalidOperationException)
               || type == typeof(UnauthorizedAccessException)
               || type == typeof(ArgumentException)
               || type == typeof(KeyNotFoundException)
               || type == typeof(InvalidDataException)
               || IsOwn(type.Assembly);
    }

    /// <summary>True if our own code may have worded the message.</summary>
    public static bool HasOwnText(Exception ex)
        => (IsThrownByOwn(ex) || IsOwn(ex.GetType().Assembly))
           && ex is not (NullReferenceException or IndexOutOfRangeException or InvalidCastException
               or DivideByZeroException or OverflowException);

    internal static bool IsOwn(Assembly? assembly)
        => assembly is not null && (assembly == typeof(ErrorRules).Assembly || assembly == TestAssembly);

    // emitted into our assembly
    internal static bool IsCompilerHelper(Type? type)
        => type?.Name.StartsWith("<PrivateImplementationDetails>", StringComparison.Ordinal) == true;

    private static bool IsThrownByOwn(Exception ex) => IsOwn(ex.TargetSite?.Module.Assembly);
}
