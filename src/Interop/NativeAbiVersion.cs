using System.Runtime.InteropServices;

namespace Sonatry.Native;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate uint NativeAbiVersion();
