using System.Text;

namespace Trovolve.Tests;

/// <summary>
/// The record iOS 27 keeps in its maker note (0x0054), which an edit changes: a binary property list of short names, each with a
/// number or a yes or no.
/// </summary>
internal static class AppleRecord
{
    /// <summary>A whole number, as the list writes one.</summary>
    public static byte[] Whole(byte value) => [0x10, value];

    /// <summary>A number with a part, as the list writes one.</summary>
    public static byte[] Real(float value) => [0x22, .. BitConverter.GetBytes(value).Reverse()];

    /// <summary>The record with these entries, each value as the list writes it.</summary>
    public static byte[] Of(params (string Name, byte[] Value)[] entries) => Of(entries, once: false);

    /// <summary>The record as another program might pack it, or as a damaged file has it.</summary>
    /// <param name="entries">The entries.</param>
    /// <param name="once">Whether values that are alike are written once, as the camera writes them.</param>
    /// <param name="wide">Whether each place takes two bytes.</param>
    /// <param name="count">How many entries it says it has, where that is not the truth.</param>
    /// <param name="misplaced">Whether its first entry is said to lie past its end.</param>
    public static byte[] Of((string Name, byte[] Value)[]? entries = null, bool once = false, bool wide = false, int? count = null, bool misplaced = false)
    {
        entries ??= misplaced ? [("5", Whole(1))] : [];
        var things = entries.Select(e => (byte[])[(byte)(0x50 | e.Name.Length), .. Encoding.ASCII.GetBytes(e.Name)]).ToList();
        var values = new List<byte>();
        foreach (var (_, value) in entries)
        {
            var at = once ? things.FindIndex(t => t.SequenceEqual(value)) : -1;
            if (at < 0) { at = things.Count; things.Add(value); }
            values.Add((byte)(at + 1));
        }
        things.Insert(0, [(byte)(0xD0 | (count ?? entries.Length)), .. Enumerable.Range(1, entries.Length).Select(i => (byte)i), .. values]);

        List<byte> list = [.. "bplist00"u8], places = [];
        foreach (var thing in things)
        {
            var place = misplaced && things.IndexOf(thing) == 1 ? 250 : list.Count;
            if (wide) places.Add((byte)(place >> 8));
            places.Add((byte)place);
            list.AddRange(thing);
        }
        var table = list.Count;
        return [.. list, .. places, .. new byte[6], (byte)(wide ? 2 : 1), 1, .. new byte[7], (byte)things.Count, .. new byte[8], .. new byte[7], (byte)table];
    }
}
