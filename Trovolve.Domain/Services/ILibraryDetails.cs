namespace Trovolve.Domain.Services;

/// <summary>
/// What a phone's photo library keeps about each picture and video itself, read without opening the file. An iPhone's
/// Photos holds the date, place, size and length of every item, where opening one copies it whole out of the library
/// first, so listing a library by its files' own records would read every photo and video on the phone.
/// </summary>
public interface ILibraryDetails
{
    /// <summary>
    /// When and where the file at <paramref name="path"/> was taken, its picture's size, a video's length, and the Live
    /// Photo it belongs to, as the library keeps them; null for a path that is not in the library.
    /// </summary>
    MediaDetails? DetailsOf(string path);
}
