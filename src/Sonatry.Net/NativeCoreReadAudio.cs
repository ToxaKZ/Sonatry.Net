using System.Runtime.InteropServices;

namespace Sonatry.Net;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate nint NativeCoreReadAudio(ulong engineId, [MarshalAs(UnmanagedType.LPUTF8Str)] string sessionId,
    [Out] float[] samples, nuint sampleCapacity);
