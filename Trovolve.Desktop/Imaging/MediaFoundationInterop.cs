using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Trovolve.Desktop.Imaging;

// Media Foundation's own interfaces, as mfobjects.h and mftransform.h declare them, with only the methods Trovolve calls;
// the others before them are kept as placeholders, in order, as COM finds a method by its place. A media type, a sample
// and an activation each start with the thirty methods of IMFAttributes. Every method returns its HRESULT, which
// MediaFoundationHevcDecoder checks.
#pragma warning disable CS1591, IDE1006 // the system's own names, documented by Microsoft

[SupportedOSPlatform("windows")]
[ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFMediaType
{
    [PreserveSig] int GetItem();
    [PreserveSig] int GetItemType();
    [PreserveSig] int CompareItem();
    [PreserveSig] int Compare();
    [PreserveSig] int GetUINT32(ref Guid key, out int value);
    [PreserveSig] int GetUINT64(ref Guid key, out ulong value);
    [PreserveSig] int GetDouble();
    [PreserveSig] int GetGUID(ref Guid key, out Guid value);
    [PreserveSig] int GetStringLength();
    [PreserveSig] int GetString();
    [PreserveSig] int GetAllocatedString();
    [PreserveSig] int GetBlobSize();
    [PreserveSig] int GetBlob();
    [PreserveSig] int GetAllocatedBlob();
    [PreserveSig] int GetUnknown();
    [PreserveSig] int SetItem();
    [PreserveSig] int DeleteItem();
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32();
    [PreserveSig] int SetUINT64(ref Guid key, ulong value);
    [PreserveSig] int SetDouble();
    [PreserveSig] int SetGUID(ref Guid key, ref Guid value);
}

[SupportedOSPlatform("windows")]
[ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFSample
{
    [PreserveSig] int GetItem();
    [PreserveSig] int GetItemType();
    [PreserveSig] int CompareItem();
    [PreserveSig] int Compare();
    [PreserveSig] int GetUINT32();
    [PreserveSig] int GetUINT64();
    [PreserveSig] int GetDouble();
    [PreserveSig] int GetGUID();
    [PreserveSig] int GetStringLength();
    [PreserveSig] int GetString();
    [PreserveSig] int GetAllocatedString();
    [PreserveSig] int GetBlobSize();
    [PreserveSig] int GetBlob();
    [PreserveSig] int GetAllocatedBlob();
    [PreserveSig] int GetUnknown();
    [PreserveSig] int SetItem();
    [PreserveSig] int DeleteItem();
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32();
    [PreserveSig] int SetUINT64();
    [PreserveSig] int SetDouble();
    [PreserveSig] int SetGUID();
    [PreserveSig] int SetString();
    [PreserveSig] int SetBlob();
    [PreserveSig] int SetUnknown();
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount();
    [PreserveSig] int GetItemByIndex();
    [PreserveSig] int CopyAllItems();
    [PreserveSig] int GetSampleFlags();
    [PreserveSig] int SetSampleFlags();
    [PreserveSig] int GetSampleTime();
    [PreserveSig] int SetSampleTime(long time);
    [PreserveSig] int GetSampleDuration();
    [PreserveSig] int SetSampleDuration(long duration);
    [PreserveSig] int GetBufferCount();
    [PreserveSig] int GetBufferByIndex();
    [PreserveSig] int ConvertToContiguousBuffer(out IMFMediaBuffer buffer);
    [PreserveSig] int AddBuffer(IMFMediaBuffer buffer);
}

[SupportedOSPlatform("windows")]
[ComImport, Guid("7fee9e9a-4a89-47a6-899c-b6a53a70fb67"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFActivate
{
    [PreserveSig] int GetItem();
    [PreserveSig] int GetItemType();
    [PreserveSig] int CompareItem();
    [PreserveSig] int Compare();
    [PreserveSig] int GetUINT32();
    [PreserveSig] int GetUINT64();
    [PreserveSig] int GetDouble();
    [PreserveSig] int GetGUID();
    [PreserveSig] int GetStringLength();
    [PreserveSig] int GetString();
    [PreserveSig] int GetAllocatedString();
    [PreserveSig] int GetBlobSize();
    [PreserveSig] int GetBlob();
    [PreserveSig] int GetAllocatedBlob();
    [PreserveSig] int GetUnknown();
    [PreserveSig] int SetItem();
    [PreserveSig] int DeleteItem();
    [PreserveSig] int DeleteAllItems();
    [PreserveSig] int SetUINT32();
    [PreserveSig] int SetUINT64();
    [PreserveSig] int SetDouble();
    [PreserveSig] int SetGUID();
    [PreserveSig] int SetString();
    [PreserveSig] int SetBlob();
    [PreserveSig] int SetUnknown();
    [PreserveSig] int LockStore();
    [PreserveSig] int UnlockStore();
    [PreserveSig] int GetCount();
    [PreserveSig] int GetItemByIndex();
    [PreserveSig] int CopyAllItems();
    [PreserveSig] int ActivateObject(ref Guid type, out IMFTransform made);
}

[SupportedOSPlatform("windows")]
[ComImport, Guid("045fa593-8799-42b8-bc8d-8968c6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFMediaBuffer
{
    [PreserveSig] int Lock(out IntPtr bytes, out int most, out int length);
    [PreserveSig] int Unlock();
    [PreserveSig] int GetCurrentLength(out int length);
    [PreserveSig] int SetCurrentLength(int length);
}

[SupportedOSPlatform("windows")]
[ComImport, Guid("bf94c121-5b05-4e6f-8000-ba598961414d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IMFTransform
{
    [PreserveSig] int GetStreamLimits();
    [PreserveSig] int GetStreamCount();
    [PreserveSig] int GetStreamIDs();
    [PreserveSig] int GetInputStreamInfo();
    [PreserveSig] int GetOutputStreamInfo(int stream, out OutputStreamInfo info);
    [PreserveSig] int GetAttributes();
    [PreserveSig] int GetInputStreamAttributes();
    [PreserveSig] int GetOutputStreamAttributes();
    [PreserveSig] int DeleteInputStream();
    [PreserveSig] int AddInputStreams();
    [PreserveSig] int GetInputAvailableType();
    [PreserveSig] int GetOutputAvailableType(int stream, int index, out IMFMediaType type);
    [PreserveSig] int SetInputType(int stream, IMFMediaType type, int flags);
    [PreserveSig] int SetOutputType(int stream, IMFMediaType type, int flags);
    [PreserveSig] int GetInputCurrentType();
    [PreserveSig] int GetOutputCurrentType(int stream, out IMFMediaType type);
    [PreserveSig] int GetInputStatus();
    [PreserveSig] int GetOutputStatus();
    [PreserveSig] int SetOutputBounds();
    [PreserveSig] int ProcessEvent();
    [PreserveSig] int ProcessMessage(int message, IntPtr value);
    [PreserveSig] int ProcessInput(int stream, IMFSample sample, int flags);
    [PreserveSig] int ProcessOutput(int flags, int count, ref OutputDataBuffer output, out int status);
}

/// <summary>What a decoder needs of the memory it writes a picture to (MFT_OUTPUT_STREAM_INFO).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OutputStreamInfo
{
    public int Flags;
    public int Size;
    public int Alignment;
}

/// <summary>Where a decoder writes a picture (MFT_OUTPUT_DATA_BUFFER).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct OutputDataBuffer
{
    public int Stream;
    public IntPtr Sample;
    public int Status;
    public IntPtr Events;
}

/// <summary>What a decoder takes or gives (MFT_REGISTER_TYPE_INFO).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RegisteredType
{
    public Guid Major;
    public Guid Minor;
}

#pragma warning restore CS1591, IDE1006
