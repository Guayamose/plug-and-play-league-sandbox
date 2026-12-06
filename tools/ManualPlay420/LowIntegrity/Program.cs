using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

internal static class Program
{
    const string WorkRoot = @"C:\Users\Rafa Pradillo\Documents\Codex\2026-11-19\una\work\manual-play420";
    const string GameRoot = @"C:\Users\Rafa Pradillo\Desktop\lol_bots\Client-4.20";
    const string ManualRoot = @"C:\Users\Rafa Pradillo\Desktop\lol_bots\ManualPlay-4.20";
    const string DataRoot = ManualRoot + @"\ClientData";
    const uint TokenAccess = 0x0001 | 0x0002 | 0x0008 | 0x0080;
    static int Main(string[] args)
    {
        try
        {
            if (args.Length != 5 || (args[0] != "launch" && args[0] != "probe") || args[1] != "--request" || args[3] != "--state")
                throw new ArgumentException("Usage: ManualLowIntegrity.dll launch|probe --request <absolute-request.json> --state <new-state.json>");
            var requestPath = OwnedPath(args[2], true);
            if (Within(requestPath, GameRoot) || Within(requestPath, DataRoot)) throw new Exception("Launch request must stay in a medium-integrity owned control directory.");
            var request = JsonSerializer.Deserialize<Request>(File.ReadAllText(requestPath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? throw new Exception("Empty launch request.");
            request.StatePath = args[4];
            return Launch(request, args[0] == "probe");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    static int Launch(Request request, bool probe)
    {
        string root = OwnedPath(request.ClientRoot, true), exe = OwnedPath(request.Exe, true), cwd = OwnedPath(request.Cwd, true), state = OwnedPath(request.StatePath, false);
        if (!Within(exe, root) || !(cwd.Equals(root, StringComparison.OrdinalIgnoreCase) || Within(cwd, root))) throw new Exception("Executable/cwd must stay inside the selected client root.");
        if (!probe && !root.Equals(GameRoot, StringComparison.OrdinalIgnoreCase)) throw new Exception("Game root must be the fixed new owned Client-4.20 directory.");
        if (probe && !Within(root, WorkRoot)) throw new Exception("Probe root must stay under the owned manual-play work directory.");
        if (!Path.GetFileName(exe).Equals(probe ? "ManualLowIntegrityProbe.exe" : "League of Legends.exe", StringComparison.OrdinalIgnoreCase)) throw new Exception("Only the pinned old game executable or owned probe is permitted.");
        string hash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(exe)));
        if (!hash.Equals(request.ExpectedSha256, StringComparison.OrdinalIgnoreCase) || request.ExpectedSha256.Length != 64) throw new Exception("Executable SHA256 mismatch.");
        if (File.Exists(state)) throw new Exception("State path must be new.");
        if (Within(state, GameRoot) || Within(state, DataRoot)) throw new Exception("State must stay in a medium-integrity owned control directory.");
        foreach (var name in new[] { "APPDATA", "LOCALAPPDATA", "TEMP", "TMP", "USERPROFILE", "PROGRAMDATA", "ALLUSERSPROFILE" })
        {
            if (!request.Environment.TryGetValue(name, out string? value)) throw new Exception("Missing isolated environment variable: " + name);
            string data = OwnedPath(value, true);
            if (!probe && !data.Equals(DataRoot, StringComparison.OrdinalIgnoreCase) && !Within(data, DataRoot)) throw new Exception("Client environment path is outside owned ClientData.");
        }
        // Use ONLY the supplied environment. No ambient user variables or inherited handles.
        var env = new SortedDictionary<string,string>(request.Environment, StringComparer.OrdinalIgnoreCase);
        foreach (var pair in env)
            if (pair.Key.Length == 0 || pair.Key.Contains('=') || pair.Key.Contains('\0') || pair.Value.Contains('\0')) throw new Exception("Malformed environment.");
        if (!env.ContainsKey("SystemRoot")) throw new Exception("SystemRoot is required for the Windows loader.");
        string command = Quote(exe) + (request.Args.Length == 0 ? "" : " " + string.Join(" ", request.Args.Select(Quote)));
        IntPtr token = IntPtr.Zero, restricted = IntPtr.Zero, sid = IntPtr.Zero, envPtr = IntPtr.Zero, attrs = IntPtr.Zero, policy = IntPtr.Zero, job = IntPtr.Zero;
        PROCESS_INFORMATION pi = default;
        bool resumed = false;
        try
        {
            Check(OpenProcessToken(GetCurrentProcess(), TokenAccess, out token), "OpenProcessToken");
            // Restricted copy of our own primary token: no elevation, alternate credentials, or privilege enabling.
            Check(CreateRestrictedToken(token, 1, 0, IntPtr.Zero, 0, IntPtr.Zero, 0, IntPtr.Zero, out restricted), "CreateRestrictedToken(DISABLE_MAX_PRIVILEGE)");
            Check(ConvertStringSidToSid("S-1-16-4096", out sid), "ConvertStringSidToSid(Low)");
            var label = new TOKEN_MANDATORY_LABEL { Label = new SID_AND_ATTRIBUTES { Sid = sid, Attributes = 0x20 } };
            Check(SetTokenInformation(restricted, 25, ref label, (uint)Marshal.SizeOf<TOKEN_MANDATORY_LABEL>() + GetLengthSid(sid)), "SetTokenInformation(Low)");
            if (IntegrityRid(restricted) != 4096) throw new Exception("Prepared token is not Low integrity.");
            nuint attrSize = 0;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref attrSize);
            attrs = Marshal.AllocHGlobal(checked((int)attrSize));
            Check(InitializeProcThreadAttributeList(attrs, 1, 0, ref attrSize), "InitializeProcThreadAttributeList");
            policy = Marshal.AllocHGlobal(4); Marshal.WriteInt32(policy, 1);
            Check(UpdateProcThreadAttribute(attrs, 0, (IntPtr)0x2000E, policy, (nuint)4, IntPtr.Zero, IntPtr.Zero), "ChildProcessPolicy(RESTRICTED)");
            var startup = new STARTUPINFOEX(); startup.StartupInfo.cb = Marshal.SizeOf<STARTUPINFOEX>(); startup.StartupInfo.lpDesktop = @"winsta0\default"; startup.lpAttributeList = attrs;
            envPtr = Marshal.StringToHGlobalUni(string.Join("\0", env.Select(p => p.Key + "=" + p.Value)) + "\0\0");
            job = CreateJobObject(IntPtr.Zero, null); if (job == IntPtr.Zero) Fail("CreateJobObject");
            var limits = new JOBOBJECT_EXTENDED_LIMIT_INFORMATION(); limits.BasicLimitInformation.LimitFlags = 0x2000 | 0x8; limits.BasicLimitInformation.ActiveProcessLimit = 1;
            Check(SetInformationJobObject(job, 9, ref limits, (uint)Marshal.SizeOf<JOBOBJECT_EXTENDED_LIMIT_INFORMATION>()), "Job kill-on-close and active-process-limit");
            Check(CreateProcessAsUser(restricted, exe, new StringBuilder(command), IntPtr.Zero, IntPtr.Zero, false, 0x00080000 | 0x00000400 | 0x00000004, envPtr, cwd, ref startup, out pi), "CreateProcessAsUserW (no privileged fallback)");
            Check(AssignProcessToJobObject(job, pi.hProcess), "AssignProcessToJobObject");
            Check(OpenProcessToken(pi.hProcess, 0x8, out IntPtr childToken), "OpenProcessToken(child)");
            uint childRid;
            try { childRid = IntegrityRid(childToken); } finally { CloseHandle(childToken); }
            if (childRid != 4096) throw new Exception("Child Low integrity verification failed; refusing to resume.");
            var status = new { schemaVersion = 1, childPid = pi.dwProcessId, processId = pi.dwProcessId, helperProcessId = Environment.ProcessId, executable = exe, sha256 = hash, integrityRid = childRid, lowIntegrity = true, childProcessRestricted = true, jobActiveProcessLimit = 1, environmentReplaced = true, createdUtc = DateTime.UtcNow };
            File.WriteAllText(state + ".tmp", JsonSerializer.Serialize(status, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(state + ".tmp", state); // Parent sees only a complete pre-resume verification record.
            if (ResumeThread(pi.hThread) == uint.MaxValue) Fail("ResumeThread");
            resumed = true;
            Console.WriteLine(JsonSerializer.Serialize(status));
            Check(WaitForSingleObject(pi.hProcess, 0xffffffff) == 0, "WaitForSingleObject");
            Check(GetExitCodeProcess(pi.hProcess, out uint exitCode), "GetExitCodeProcess");
            File.WriteAllText(state + ".exit.json", JsonSerializer.Serialize(new { processId = pi.dwProcessId, exitCode, exitedUtc = DateTime.UtcNow }));
            return unchecked((int)exitCode);
        }
        finally
        {
            if (!resumed && pi.hProcess != IntPtr.Zero) TerminateProcess(pi.hProcess, 1);
            if (job != IntPtr.Zero) CloseHandle(job); // Also terminates child if helper exits unexpectedly.
            if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
            if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
            if (attrs != IntPtr.Zero) { DeleteProcThreadAttributeList(attrs); Marshal.FreeHGlobal(attrs); }
            if (policy != IntPtr.Zero) Marshal.FreeHGlobal(policy);
            if (envPtr != IntPtr.Zero) Marshal.FreeHGlobal(envPtr);
            if (sid != IntPtr.Zero) LocalFree(sid);
            if (restricted != IntPtr.Zero) CloseHandle(restricted);
            if (token != IntPtr.Zero) CloseHandle(token);
        }
    }
    static uint IntegrityRid(IntPtr token)
    {
        GetTokenInformation(token, 25, IntPtr.Zero, 0, out uint size);
        IntPtr data = Marshal.AllocHGlobal(checked((int)size));
        try { Check(GetTokenInformation(token, 25, data, size, out _), "GetTokenInformation(IntegrityLevel)"); IntPtr sid = Marshal.ReadIntPtr(data); byte count = Marshal.ReadByte(GetSidSubAuthorityCount(sid)); return unchecked((uint)Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)))); }
        finally { Marshal.FreeHGlobal(data); }
    }
    static bool Within(string value, string root) => value.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    static string OwnedPath(string value, bool exists)
    {
        if (!Path.IsPathFullyQualified(value) || value.IndexOf(':', 2) >= 0 || value.Any(c => c < 32 || c == '"')) throw new Exception("Invalid absolute owned path.");
        string path = Path.GetFullPath(value);
        if (!Within(path, WorkRoot) && !path.Equals(GameRoot, StringComparison.OrdinalIgnoreCase) && !Within(path, GameRoot) && !path.Equals(ManualRoot, StringComparison.OrdinalIgnoreCase) && !Within(path, ManualRoot)) throw new Exception("Path is outside the authorized manual-play directories.");
        // Check every existing ancestor before accessing the descendant: no junctions/symlinks.
        string current = Path.GetPathRoot(path)!;
        foreach (string part in path[current.Length..].Split('\\')) { current = Path.Combine(current, part); if ((File.Exists(current) || Directory.Exists(current)) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0) throw new Exception("Reparse points are forbidden: " + current); }
        if (exists && !File.Exists(path) && !Directory.Exists(path)) throw new Exception("Missing owned path: " + path);
        return path;
    }
    static string Quote(string value)
    {
        if (value.Contains('\0')) throw new Exception("NUL in argument.");
        var b = new StringBuilder("\""); int slashes = 0;
        foreach (char c in value) { if (c == '\\') { slashes++; continue; } if (c == '"') { b.Append('\\', slashes * 2 + 1); b.Append(c); } else { b.Append('\\', slashes); b.Append(c); } slashes = 0; }
        b.Append('\\', slashes * 2); return b.Append('"').ToString();
    }
    static void Check(bool ok, string step) { if (!ok) Fail(step); }
    static void Fail(string step) => throw new Win32Exception(Marshal.GetLastWin32Error(), step);
    sealed class Request { public string ClientRoot { get; set; } = ""; public string Exe { get; set; } = ""; public string Cwd { get; set; } = ""; public string StatePath { get; set; } = ""; public string ExpectedSha256 { get; set; } = ""; public string[] Args { get; set; } = Array.Empty<string>(); public Dictionary<string,string> Environment { get; set; } = new(StringComparer.OrdinalIgnoreCase); }
    [StructLayout(LayoutKind.Sequential)] struct SID_AND_ATTRIBUTES { public IntPtr Sid; public uint Attributes; }
    [StructLayout(LayoutKind.Sequential)] struct TOKEN_MANDATORY_LABEL { public SID_AND_ATTRIBUTES Label; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct STARTUPINFO { public int cb; public string? lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
    [StructLayout(LayoutKind.Sequential)] struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }
    [StructLayout(LayoutKind.Sequential)] struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public uint dwProcessId, dwThreadId; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_BASIC_LIMIT_INFORMATION { public long PerProcessUserTimeLimit, PerJobUserTimeLimit; public uint LimitFlags; public nuint MinimumWorkingSetSize, MaximumWorkingSetSize; public uint ActiveProcessLimit; public nuint Affinity; public uint PriorityClass, SchedulingClass; }
    [StructLayout(LayoutKind.Sequential)] struct IO_COUNTERS { public ulong ReadOperationCount, WriteOperationCount, OtherOperationCount, ReadTransferCount, WriteTransferCount, OtherTransferCount; }
    [StructLayout(LayoutKind.Sequential)] struct JOBOBJECT_EXTENDED_LIMIT_INFORMATION { public JOBOBJECT_BASIC_LIMIT_INFORMATION BasicLimitInformation; public IO_COUNTERS IoInfo; public nuint ProcessMemoryLimit, JobMemoryLimit, PeakProcessMemoryUsed, PeakJobMemoryUsed; }
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool CloseHandle(IntPtr value);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool CreateRestrictedToken(IntPtr existing, uint flags, uint disableCount, IntPtr disable, uint deleteCount, IntPtr delete, uint restrictCount, IntPtr restrict, out IntPtr token);
    [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool ConvertStringSidToSid(string value, out IntPtr sid);
    [DllImport("advapi32.dll")] static extern uint GetLengthSid(IntPtr sid);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool SetTokenInformation(IntPtr token, int type, ref TOKEN_MANDATORY_LABEL info, uint size);
    [DllImport("advapi32.dll", SetLastError=true)] static extern bool GetTokenInformation(IntPtr token, int type, IntPtr info, uint size, out uint needed);
    [DllImport("advapi32.dll")] static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
    [DllImport("advapi32.dll")] static extern IntPtr GetSidSubAuthority(IntPtr sid, uint n);
    [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr value);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref nuint size);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, nuint size, IntPtr previous, IntPtr returned);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("advapi32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcessAsUser(IntPtr token, string app, StringBuilder cmd, IntPtr processAttributes, IntPtr threadAttributes, bool inherit, uint flags, IntPtr environment, string cwd, ref STARTUPINFOEX startup, out PROCESS_INFORMATION info);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr security, string? name);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetInformationJobObject(IntPtr job, int type, ref JOBOBJECT_EXTENDED_LIMIT_INFORMATION info, uint size);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);
    [DllImport("kernel32.dll", SetLastError=true)] static extern uint ResumeThread(IntPtr thread);
    [DllImport("kernel32.dll", SetLastError=true)] static extern uint WaitForSingleObject(IntPtr handle, uint timeout);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool TerminateProcess(IntPtr process, uint code);
}
