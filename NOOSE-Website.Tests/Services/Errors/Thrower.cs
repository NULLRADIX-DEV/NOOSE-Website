using System.Runtime.CompilerServices;

namespace NOOSE_Website.Tests.Services.Errors;

/// <summary>An exception type of our own, derived like the real ones.</summary>
internal sealed class BlockedException(string message) : InvalidOperationException(message);

/// <summary>One method per way an exception can leave our code.</summary>
internal static class Thrower
{
    public static void Own(Type type) => throw Create(type);

    public static void Other(Type type) => throw Create(type);

    public static void Named(string message) => throw new InvalidOperationException(message);

    public static void Wrapped(string message)
    {
        try
        {
            Named(message);
        }
        catch (InvalidOperationException ex)
        {
            throw new IOException(message, ex);
        }
    }

    public static async Task OwnAsync(Type type)
    {
        await Task.Yield();
        throw Create(type);
    }

    public static async Task SaveAsync()
    {
        await Task.Yield();
        throw new InvalidOperationException("Speichern fehlgeschlagen.");
    }

    public static async Task AwaitingAsync() => await SaveAsync();

    public static async Task RethrowingAsync()
    {
        try
        {
            await SaveAsync();
        }
        catch (InvalidOperationException)
        {
            throw;
        }
    }

    // resets the trace
    public static void Again(Exception ex) => throw ex;

    public static void Lambda()
    {
        Action act = () => throw new InvalidOperationException("Lambda.");
        act();
    }

    public static void Local()
    {
        Inner();

        static void Inner() => throw new InvalidOperationException("Lokal.");
    }

    // keeps its frame
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Switch()
    {
        var value = 2;
#pragma warning disable CS8509
        _ = value switch { 1 => "eins" };
#pragma warning restore CS8509
    }

    public static void EmptyList() => _ = new List<int>().First();

    public static void MissingArgument()
    {
        object? missing = null;
        ArgumentNullException.ThrowIfNull(missing);
    }

    public static void OutOfRange() => throw new ArgumentOutOfRangeException("wert");

    public static void NullReference()
    {
        string? text = null;
        _ = text!.Length;
    }

    public static void Database() => throw new DbUpdateException("Schreiben fehlgeschlagen.");

    private static Exception Create(Type type) => (Exception)Activator.CreateInstance(type, "Akte fehlt.")!;
}
