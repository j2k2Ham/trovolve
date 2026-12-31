using System.Security.Cryptography;

namespace Trovolve.Domain.ValueObjects;

/// <summary>A small picture every program carries and decodes as it starts, so that a decoder that has changed is noticed.</summary>
/// <param name="name">What the log calls it: "HEIC".</param>
/// <param name="bytes">The file.</param>
public sealed class CheckPicture(string name, byte[] bytes)
{
    /// <summary>What the log calls it.</summary>
    public string Name { get; } = name;

    /// <summary>The file.</summary>
    public byte[] Bytes { get; } = bytes;

    /// <summary>The file's checksum, by which its readings are kept: another picture in its place is not a decoder that changed.</summary>
    public string Key { get; } = Convert.ToHexString(SHA256.HashData(bytes));
}
