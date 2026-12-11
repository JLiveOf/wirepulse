using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace WirePulse;

internal sealed class RecoverySession : IDisposable
{
    internal record Session(string Version, DateTimeOffset Started, string Backend);
    static string Marker => Path.Combine(Settings.Folder, "active-session.json");
    bool active;

    public static bool Continue()
    {
        if (!File.Exists(Marker)) return true;
        try
        {
            var previous = JsonSerializer.Deserialize<Session>(File.ReadAllText(Marker));
            if (previous is null) return true;
            string summary = $"WirePulse {previous.Version}\n{RuntimeInformation.OSDescription}\n{RuntimeInformation.ProcessArchitecture} · {previous.Backend}\n"
                + $"{L10n.Text("Idioma de WirePulse")}: {L10n.Language}\n{L10n.Text("Idioma del sistema")}: {CultureInfo.InstalledUICulture.Name}";
            string title = L10n.Text("WirePulse se ha cerrado inesperadamente");
            var data = new Dictionary<string, string>
            {
                ["title"] = title,
                ["description"] = L10n.Text("Puedes reiniciar WirePulse o abrir solo los ajustes en modo seguro."),
                ["summary"] = summary,
                ["details"] = L10n.Text("Detalles técnicos"),
                ["record"] = L10n.Text("Inicio de la sesión anterior") + " · " + previous.Started.ToLocalTime().ToString("g"),
                ["privacy"] = L10n.Text("El informe se abre como borrador. Puedes revisarlo antes de enviarlo."),
                ["report"] = L10n.Text("Reportar un error en GitHub"),
                ["restart"] = L10n.Text("Reiniciar WirePulse"),
                ["safe"] = L10n.Text("Modo seguro"),
                ["close"] = L10n.Text("Cerrar"),
                ["url"] = "https://github.com/JLiveOf/wirepulse/issues/new?body=" + Uri.EscapeDataString($"## {title}\n\n{summary}")
            };
            string file = OperatingSystem.IsWindows()
                ? Path.Combine(AppContext.BaseDirectory, "WindowsSettings", "WirePulse.Settings.exe")
                : "/usr/bin/python3";
            var start = new ProcessStartInfo(file) { UseShellExecute = false };
            if (OperatingSystem.IsLinux())
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "LinuxUI", "native.py"));
            start.ArgumentList.Add("--recovery");
            start.ArgumentList.Add(Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(data))));
            using var ui = Process.Start(start);
            if (ui is null) return true;
            ui.WaitForExit();
            if (ui.ExitCode is not (10 or 11 or 12)) return true;
            File.Delete(Marker);
            Program.SafeMode = ui.ExitCode == 11;
            return ui.ExitCode != 12;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or System.ComponentModel.Win32Exception)
        { Trace.WriteLine(e); return true; }
    }

    public void Begin(string backend)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(Marker + ".tmp", JsonSerializer.Serialize(new Session(UpdateService.InstalledVersion, DateTimeOffset.Now, backend)));
            File.Move(Marker + ".tmp", Marker, overwrite: true);
            active = true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e); }
    }

    public void Dispose()
    {
        if (!active) return;
        try { File.Delete(Marker); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e); }
    }
}
