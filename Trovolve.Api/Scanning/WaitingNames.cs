using System.Text.Json;
using Trovolve.Domain.Services;

namespace Trovolve.Api.Scanning;

/// <summary>What the page is told of pictures that wait: why, and what has to be there before they can be read.</summary>
internal static class WaitingNames
{
    /// <summary>Why a picture cannot be shown now; null when it can be, as once what was missing is there. One that waits for good never can.</summary>
    /// <param name="reason">Why it cannot be shown, for a HEIC where the system lacks what reads it (<see cref="Domain.Entities.Photo.ShownOnlyWith"/>); null when nothing it needs can be missing.</param>
    /// <param name="analyzer">What reads pictures here now.</param>
    public static string? Now(WaitingReason? reason, IImageAnalyzer analyzer) => reason is { } why && (why != WaitingReason.Hevc || analyzer.Missing is not null) ? Of(why) : null;

    /// <summary>A reason by its name.</summary>
    public static string Of(WaitingReason reason) => JsonNamingPolicy.CamelCase.ConvertName(reason.ToString());

    /// <summary>What is missing, by its name; null for nothing.</summary>
    public static string? Of(SystemPart? missing) => missing is { } part ? JsonNamingPolicy.CamelCase.ConvertName(part.ToString()) : null;
}
