using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

// Test only folders created for this probe. Never uses the installed game, AppData, or registry.
if (args.Length != 2) return 90;
string low = args[0], medium = args[1];
File.WriteAllText(Path.Combine(low, "low-write.txt"), "Low integrity write succeeded.");
bool denied = false;
try { File.WriteAllText(Path.Combine(medium, "must-not-exist.txt"), "ERROR"); } catch (UnauthorizedAccessException) { denied = true; }
bool childDenied = false;
try { using var child = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--child") { UseShellExecute = false }); child?.WaitForExit(); } catch (Win32Exception ex) when (ex.NativeErrorCode == 5 || ex.NativeErrorCode == 367) { childDenied = true; }
IntPtr window = Native.CreateWindowEx(0, "STATIC", "Owned Low Integrity UI Probe", 0x00CF0000, 0, 0, 100, 100, IntPtr.Zero, IntPtr.Zero, Native.GetModuleHandle(null), IntPtr.Zero);
int windowError = window == IntPtr.Zero ? Marshal.GetLastWin32Error() : 0;
if (window != IntPtr.Zero) Native.DestroyWindow(window);
var report = new { mediumWriteDenied = denied, lowWriteSucceeded = true, childCreationDenied = childDenied, win32WindowCreated = window != IntPtr.Zero, windowError, processId = Environment.ProcessId };
File.WriteAllText(Path.Combine(low, "probe-result.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
return denied && childDenied && window != IntPtr.Zero ? 0 : 91;
static class Native
{
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr CreateWindowEx(uint exStyle, string cls, string name, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);
    [DllImport("user32.dll")] public static extern bool DestroyWindow(IntPtr window);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string? name);
}
