// Runs a command on a desktop of its own, which nobody sees: windows of the checks do not disturb the person and are not seen by the person's programs.
// Everything the command has started ends together with it. It is built by the compiler that is a part of Windows, see aside.sh in the root of the project.
using System;
using System.Runtime.InteropServices;

static class Aside
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO { public int cb; public string reserved, desktop, title; public int x, y, w, h, cx, cy, fill, flags; public short show, n; public IntPtr r, input, output, error; }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr process, thread; public int pid, tid; }
    [StructLayout(LayoutKind.Sequential)] struct LIMITS { public long a, b; public uint flags; public UIntPtr c, d; public uint e; public UIntPtr f; public uint g, h; public ulong i1, i2, i3, i4, i5, i6; public UIntPtr j, k, l, m; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr d);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcessW(string app, string line, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out int code);
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32.dll")] static extern bool SetHandleInformation(IntPtr h, int mask, int flags);
    [DllImport("kernel32.dll")] static extern uint ResumeThread(IntPtr h);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObjectW(IntPtr security, string name);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool SetInformationJobObject(IntPtr job, int what, ref LIMITS l, int size);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

    static string Env(string name, string or) { return Environment.GetEnvironmentVariable(name) ?? or; }

    static int Main()
    {
        string line = Env("ASIDE_LINE", ""), name = Env("ASIDE_NAME", "FocusRocketChecks"); // the command comes this way because quotes would not survive on the way through the shell
        int minutes = int.Parse(Env("ASIDE_MINUTES", "9"));
        IntPtr d = CreateDesktopW(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
        if (d == IntPtr.Zero) { Console.Error.WriteLine("no desktop: " + Marshal.GetLastWin32Error()); return 90; }
        IntPtr job = CreateJobObjectW(IntPtr.Zero, null); var limits = new LIMITS { flags = 0x2000 }; // whatever is left ends when this program ends
        if (!SetInformationJobObject(job, 9, ref limits, Marshal.SizeOf(typeof(LIMITS)))) { Console.Error.WriteLine("no job: " + Marshal.GetLastWin32Error()); return 92; }
        var si = new STARTUPINFO { desktop = name, flags = 0x100, input = GetStdHandle(-10), output = GetStdHandle(-11), error = GetStdHandle(-12) }; si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
        foreach (var h in new[] { si.input, si.output, si.error }) SetHandleInformation(h, 1, 1);
        PROCESS_INFORMATION pi;
        if (!CreateProcessW(null, line, IntPtr.Zero, IntPtr.Zero, true, 0x08000004, IntPtr.Zero, null, ref si, out pi)) { Console.Error.WriteLine("did not start: " + Marshal.GetLastWin32Error()); return 91; }
        if (!AssignProcessToJobObject(job, pi.process)) Console.Error.WriteLine("not in the job: " + Marshal.GetLastWin32Error());
        ResumeThread(pi.thread);
        int code = 93;
        if (WaitForSingleObject(pi.process, (uint)minutes * 60000) == 0) GetExitCodeProcess(pi.process, out code); else Console.Error.WriteLine("stopped after " + minutes + " minutes");
        CloseHandle(job); CloseDesktop(d); return code;
    }
}
