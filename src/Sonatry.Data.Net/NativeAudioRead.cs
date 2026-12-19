using System.Runtime.InteropServices;

namespace Sonatry.Data.Net;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate nint NativeAudioRead([MarshalAs(UnmanagedType.LPUTF8Str)] string request,
    [Out] byte[] buffer, nuint capacity);
