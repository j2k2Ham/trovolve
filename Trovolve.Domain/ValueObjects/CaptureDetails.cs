namespace Trovolve.Domain.ValueObjects;

/// <summary>
/// What an iPhone or iPad writes of a capture into every picture made from it, by which a HEIC this device cannot read is
/// known to be the one a JPEG was made from (docs/adr/0001). A conversion keeps every part; an edit made on the phone changes
/// a mark (<see cref="WouldShowAnEdit"/>), the turn or the size. Two are equal only when each part is, or is missing from both.
/// </summary>
/// <param name="PhotoIdentifier">The capture's own identifier, in Apple's maker note; a panorama has none.</param>
/// <param name="SceneFlags">Apple's flags, which iOS changed in an edit and no longer writes (missing on iOS 27).</param>
/// <param name="CustomRendered">EXIF's word on how the picture was made, which iOS changed in an edit; on iOS 27 only a panorama has it.</param>
/// <param name="EditRecord">Tells apart what Apple's undocumented record says of the picture, which iOS 27 changes in an edit.</param>
/// <param name="Orientation">How the picture is turned to be shown, by EXIF's number.</param>
/// <param name="Width">Width as EXIF records it.</param>
/// <param name="Height">Height as EXIF records it.</param>
/// <param name="Software">What wrote the file last: the iOS version, or the program that saved the picture again.</param>
public sealed record CaptureDetails(string? PhotoIdentifier, int? SceneFlags, int? CustomRendered, string? EditRecord, int? Orientation, int? Width, int? Height, string? Software)
{
    /// <summary>Whether it has any of the marks an edit changes: without one, an edit looks just like the photo it was made from.</summary>
    public bool WouldShowAnEdit => SceneFlags is not null || CustomRendered is not null || EditRecord is not null;
}
