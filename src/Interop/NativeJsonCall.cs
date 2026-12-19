using System.Runtime.InteropServices;

namespace Sonatry.Native;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate nint NativeJsonCall([MarshalAs(UnmanagedType.LPUTF8Str)] string request);
