using Carcinus.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Carcinus.Endpoints;

/// <summary>
/// Writes down a fault whose caller only hears that something is unavailable. Without it nobody would ever know.
/// The kind of fault, the SQL error number and the place in the code are enough to find it. Its message stays out,
/// because a message can repeat what a caller sent.
/// </summary>
public static class Faults
{
    /// <summary>For an action that answers a fault itself. Call it first in every <c>catch (Exception e)</c>.</summary>
    public static void Note(this ControllerBase controller, Exception fault) =>
        Note(controller.HttpContext, controller.HttpContext.RequestServices?.GetService<ILoggerFactory>()?.CreateLogger(controller.GetType()), fault);

    public static void Note(HttpContext context, ILogger? logger, Exception fault) =>
        logger?.LogError("{Method} {Address} failed: {Fault} (SQL error {SqlErrorNumber}) at {Place}. Reference {Reference}.",
            context.Request.Method, Address(context), Kind(fault), DatabaseFailureDetails.GetSqlErrorNumber(fault), Place(fault), context.TraceIdentifier);

    /// <summary>Which address was asked, without what the caller put into it. The link of a meeting is an address too, and whoever reads it can go in.</summary>
    public static string Address(HttpContext context)
    {
        if (context.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { } pattern }) return pattern;
        // Before an address is matched, only its first words are known to be ours.
        string[] parts = (context.Request.Path.Value ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries);
        int known = parts is ["api", ..] ? 3 : 1;
        return "/" + string.Join('/', parts.Take(known).Select(p => p.Length <= 40 && p.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ? p : "?")) + (parts.Length > known ? "/..." : "");
    }

    /// <summary>The types of the fault and of what caused it, outermost first.</summary>
    public static string Kind(Exception fault)
    {
        List<string> kinds = new List<string>();
        for (Exception? e = fault; e != null && kinds.Count < 5; e = e.InnerException) kinds.Add(e.GetType().Name);
        return string.Join(" < ", kinds);
    }

    /// <summary>The innermost lines of this program that the fault passed. A stack trace names code only, never data.</summary>
    public static string Place(Exception fault)
    {
        while (fault.InnerException is { StackTrace: not null } inner) fault = inner;
        IEnumerable<string> lines = (fault.StackTrace ?? "").Split('\n', StringSplitOptions.TrimEntries).Where(l => l.Contains("Carcinus.", StringComparison.Ordinal)).Take(4)
            .Select(l => l[(l.IndexOf(' ') + 1)..]).Select(l => l.LastIndexOf(" in ", StringComparison.Ordinal) is var at and > 0 ? l[..at] + " " + l[(l.LastIndexOfAny(['/', '\\']) + 1)..] : l);
        string place = string.Join(" < ", lines);
        return place.Length == 0 ? "unknown" : place;
    }
}
