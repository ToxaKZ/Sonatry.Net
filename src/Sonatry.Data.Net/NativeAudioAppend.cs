using System.Runtime.InteropServices;

namespace Sonatry.Data.Net;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate nint NativeAudioAppend([MarshalAs(UnmanagedType.LPUTF8Str)] string request,
    [In] byte[] pcm, nuint byteLength);
