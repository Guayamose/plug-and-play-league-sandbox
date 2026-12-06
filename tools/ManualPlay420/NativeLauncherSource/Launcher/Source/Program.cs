using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32.SafeHandles;

namespace NativeProgress;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            if (args.Length == 2 && args[0] == "--notice")
            {
                ValidateMessage(args[1]);
                MessageBox.Show(args[1], "LoL 4.20", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            if (args.Length != 2 || args[0] != "--progress-file")
                throw new ProgressValidationException("No se ha indicado un archivo de progreso válido.");

            var source = new ProgressSource(args[1]);
            Application.Run(new ProgressWindow(source));
        }
        catch (Exception ex) when (ex is ProgressValidationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            MessageBox.Show(ex is ProgressValidationException ? ex.Message : "No se puede abrir el progreso de esta sesión.",
                "LoL 4.20", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return 0;
    }

    internal static void ValidateMessage(string message)
    {
        if (message.Length > 500 || message.Any(c => char.IsControl(c) && c is not '\r' and not '\n' and not '\t'))
            throw new ProgressValidationException("El mensaje de progreso no es válido.");
    }
}

internal sealed class ProgressWindow : Form
{
    private readonly ProgressSource source;
    private readonly Label heading;
    private readonly Label message;
    private readonly TextBox errorMessage;
    private readonly ProgressBar progress;
    private readonly Button close;
    private readonly System.Windows.Forms.Timer timer;

    internal ProgressWindow(ProgressSource source)
    {
        this.source = source;
        Text = "LoL 4.20 — Iniciando";
        ClientSize = new Size(640, 220);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.Dpi;
        Font = new Font("Segoe UI", 11F);
        BackColor = SystemColors.Window;

        heading = new Label { Text = "Iniciando LoL 4.20…", AutoSize = false, Location = new Point(24, 20), Size = new Size(592, 28), Font = new Font(Font, FontStyle.Bold) };
        message = new Label { Text = "Preparando la sesión…", AutoSize = false, Location = new Point(24, 58), Size = new Size(592, 74), AutoEllipsis = true, UseMnemonic = false };
        errorMessage = new TextBox { Location = new Point(24, 58), Size = new Size(592, 108), Multiline = true, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = SystemColors.Window, ScrollBars = ScrollBars.Vertical, Visible = false, TabStop = false };
        progress = new ProgressBar { Location = new Point(24, 150), Size = new Size(592, 20), Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30 };
        close = new Button { Text = "Cerrar", Location = new Point(516, 176), Size = new Size(100, 32), Visible = false };
        close.Click += (_, _) => Close();
        Controls.AddRange(new Control[] { heading, message, errorMessage, progress, close });
        timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (_, _) => ReadProgress();
        Shown += (_, _) => { ReadProgress(); if (!IsDisposed && !close.Visible) timer.Start(); };
        FormClosed += (_, _) => { timer.Stop(); timer.Dispose(); };
    }

    private void ReadProgress()
    {
        try
        {
            ProgressState? state = source.Read();
            if (state is null) return;
            switch (state.Stage)
            {
                case "ready":
                case "closed":
                    timer.Stop();
                    Close();
                    return;
                case "error":
                    ShowError(string.IsNullOrWhiteSpace(state.Message) ? "No se ha podido iniciar la sesión." : state.Message);
                    return;
                default:
                    message.Text = string.IsNullOrWhiteSpace(state.Message) ? state.Stage switch
                    {
                        "copying" => "Preparando los archivos de la sesión…",
                        "server" => "Iniciando el servidor…",
                        _ => "Iniciando el cliente…"
                    } : state.Message;
                    return;
            }
        }
        catch (ProgressValidationException ex) { ShowError(ex.Message); }
        catch (UnauthorizedAccessException) { ShowError("No se puede leer el progreso de esta sesión."); }
        catch (IOException) { /* El escritor puede estar reemplazando el archivo. */ }
        catch (JsonException) { /* Se reintenta si el escritor aún no ha terminado. */ }
    }

    private void ShowError(string text)
    {
        timer.Stop();
        Text = "LoL 4.20 — Error";
        heading.Text = "No se ha podido iniciar LoL 4.20";
        heading.ForeColor = Color.Firebrick;
        message.Visible = false;
        errorMessage.Text = text;
        errorMessage.Visible = true;
        progress.Visible = false;
        close.Visible = true;
        AcceptButton = close;
        CancelButton = close;
        close.Focus();
    }
}

internal sealed record ProgressState(string Stage, string Message);
internal sealed class ProgressValidationException : Exception
{
    internal ProgressValidationException(string message) : base(message) { }
}

internal sealed class ProgressSource
{
    private const int MaximumBytes = 8192;
    private readonly string path;

    internal ProgressSource(string input)
    {
        path = ValidatePath(input);
        ValidateComponents();
    }

    private static string ValidatePath(string input)
    {
        string value = input.Replace('/', '\\');
        if (value.Length < 3 || !(value[0] is >= 'A' and <= 'Z' or >= 'a' and <= 'z') || value[1] != ':' || value[2] != '\\' || value.Length > 32000)
            throw InvalidPath();

        string[] parts = value[3..].Split('\\');
        if (parts.Length < 4 || parts.Any(part => string.IsNullOrWhiteSpace(part) || part is "." or ".." ||
            part.EndsWith(' ') || part.EndsWith('.') || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0))
            throw InvalidPath();
        if (!parts[^4].Equals("ManualPlay-4.20", StringComparison.OrdinalIgnoreCase) ||
            !parts[^3].Equals("NativeSessions", StringComparison.OrdinalIgnoreCase) ||
            !Guid.TryParseExact(parts[^2], "D", out _) ||
            !parts[^1].Equals("progress.json", StringComparison.OrdinalIgnoreCase))
            throw InvalidPath();

        string full = Path.GetFullPath(value);
        if (!full.Equals(value, StringComparison.OrdinalIgnoreCase)) throw InvalidPath();
        if (new DriveInfo(full[..3]).DriveType != DriveType.Fixed) throw InvalidPath();
        return full;
    }

    private void ValidateComponents()
    {
        string root = Path.GetPathRoot(path)!;
        CheckAttributes(root, directory: true);
        string current = root;
        string[] parts = path[root.Length..].Split('\\');
        for (int i = 0; i < parts.Length; i++)
        {
            current = Path.Combine(current, parts[i]);
            try { CheckAttributes(current, directory: i != parts.Length - 1); }
            catch (FileNotFoundException) when (i == parts.Length - 1) { }
        }
    }

    private static void CheckAttributes(string value, bool directory)
    {
        FileAttributes attributes = File.GetAttributes(value);
        if ((attributes & FileAttributes.ReparsePoint) != 0 || ((attributes & FileAttributes.Directory) != 0) != directory)
            throw InvalidPath();
    }

    internal ProgressState? Read()
    {
        ValidateComponents();
        using SafeFileHandle handle = NativeMethods.CreateFile(path, 0x80000000, 1 | 2 | 4, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastWin32Error();
            if (error == 2) return null;
            if (error == 5) throw new UnauthorizedAccessException();
            throw new IOException("No se puede leer el progreso.", new Win32Exception(error));
        }

        if (!NativeMethods.GetFileInformationByHandleEx(handle, 9, out NativeMethods.FileAttributeTagInfo info, 8))
            throw new IOException("No se puede validar el archivo de progreso.");
        if ((info.FileAttributes & (uint)(FileAttributes.ReparsePoint | FileAttributes.Directory)) != 0) throw InvalidPath();

        // Comprueba el destino abierto antes de leer, por si cambió algún directorio entre comprobaciones.
        var finalPath = new StringBuilder(32768);
        uint length = NativeMethods.GetFinalPathNameByHandle(handle, finalPath, (uint)finalPath.Capacity, 0);
        if (length == 0 || length >= finalPath.Capacity || !finalPath.ToString().Equals("\\\\?\\" + path, StringComparison.OrdinalIgnoreCase))
            throw InvalidPath();
        ValidateComponents();

        using var stream = new FileStream(handle, FileAccess.Read);
        byte[] bytes = new byte[MaximumBytes + 1];
        int count = 0;
        while (count < bytes.Length)
        {
            int read = stream.Read(bytes, count, bytes.Length - count);
            if (read == 0) break;
            count += read;
        }
        if (count > MaximumBytes) throw new ProgressValidationException("El archivo de progreso supera el tamaño permitido.");
        if (count == 0) return null;

        int offset = count >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF ? 3 : 0;
        using JsonDocument document = JsonDocument.Parse(bytes.AsMemory(offset, count - offset), new JsonDocumentOptions { MaxDepth = 8 });
        JsonElement json = document.RootElement;
        if (json.ValueKind != JsonValueKind.Object || !json.TryGetProperty("stage", out JsonElement stageElement) || stageElement.ValueKind != JsonValueKind.String)
            throw new ProgressValidationException("El estado de progreso no es válido.");
        string stage = stageElement.GetString()!;
        if (stage is not ("copying" or "server" or "client" or "ready" or "error" or "closed"))
            throw new ProgressValidationException("El estado de progreso no es válido.");
        string message = "";
        if (json.TryGetProperty("message", out JsonElement messageElement))
        {
            if (messageElement.ValueKind != JsonValueKind.String) throw new ProgressValidationException("El mensaje de progreso no es válido.");
            message = messageElement.GetString()!;
        }
        Program.ValidateMessage(message);
        return new ProgressState(stage, message);
    }

    private static ProgressValidationException InvalidPath() => new("La ruta del progreso de esta sesión no es válida.");
}

internal static class NativeMethods
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct FileAttributeTagInfo { internal uint FileAttributes; internal uint ReparseTag; }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode, IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetFileInformationByHandleEx(SafeFileHandle file, int fileInformationClass, out FileAttributeTagInfo fileInformation, uint bufferSize);

    [DllImport("kernel32.dll", EntryPoint = "GetFinalPathNameByHandleW", CharSet = CharSet.Unicode, SetLastError = true)]
    internal static extern uint GetFinalPathNameByHandle(SafeFileHandle file, StringBuilder filePath, uint filePathSize, uint flags);
}
