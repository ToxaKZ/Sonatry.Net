using System.Runtime.InteropServices;

namespace Sonatry.Net;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate nint NativeCoreWriteAudio(ulong engineId, [MarshalAs(UnmanagedType.LPUTF8Str)] string sessionId,
    [MarshalAs(UnmanagedType.LPUTF8Str)] string trackId, ulong startSample, uint sampleRate, ushort channels,
    [In] float[] samples, nuint sampleCount);
