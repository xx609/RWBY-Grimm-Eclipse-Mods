using System;
using System.IO;
using System.Runtime.InteropServices;

// Run just the managed tests under the 32-bit Mono shipped with Grimm Eclipse.
// This does not launch the game or connect to a running process.
internal static class MonoTestHost
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr LoadLibrary(string path);
    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern void mono_set_assemblies_path(string paths);
    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr mono_jit_init_version(string name, string version);
    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr mono_domain_assembly_open(IntPtr domain, string path);
    [DllImport("mono.dll", CallingConvention = CallingConvention.Cdecl)]
    static extern int mono_jit_exec(IntPtr domain, IntPtr assembly, int argc, string[] argv);

    static int Main(string[] args)
    {
        if (LoadLibrary(Path.Combine(args[0], "mono.dll")) == IntPtr.Zero)
            throw new System.ComponentModel.Win32Exception();
        mono_set_assemblies_path(args[1] + ";" + args[2]);
        IntPtr domain = mono_jit_init_version(Path.GetFileNameWithoutExtension(args[3]), "v2.0.50727");
        if (domain == IntPtr.Zero) return 2;
        IntPtr assembly = mono_domain_assembly_open(domain, args[3]);
        if (assembly == IntPtr.Zero) return 3;
        return mono_jit_exec(domain, assembly, 1, new string[] { args[3] });
    }
}
