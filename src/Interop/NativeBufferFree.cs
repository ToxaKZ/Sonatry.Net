using System.Runtime.InteropServices;

namespace Sonatry.Native;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate void NativeBufferFree(nint buffer);
