using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace WirePulse;

internal sealed class RecoverySession : IDisposable
{
    internal record Failure(string Type,string Module,int Code);
    internal record Session(string Version, DateTimeOffset Started, string Backend,Failure? Error=null);
    static string Marker => Path.Combine(Settings.Folder, "active-session.json");
    static string Log => Path.Combine(Settings.Folder, "session.log");
    static TextWriter? writer;
    Session? session;

    internal static void Append(string message)
    {
        try { writer?.WriteLine(message); }
        catch (IOException) { }
    }

    public static bool Continue()
    {
        if (!File.Exists(Marker)) return true;
        try
        {
            if (new FileInfo(Marker).Length>8192) return true;
            var previous = JsonSerializer.Deserialize<Session>(File.ReadAllText(Marker));
            if (previous is null) return true;
            string summary = $"WirePulse {previous.Version}\n{RuntimeInformation.OSDescription}\n{RuntimeInformation.ProcessArchitecture} · {previous.Backend}\n"
                + $"{L10n.Text("Idioma de WirePulse")}: {L10n.Language}\n{L10n.Text("Idioma del sistema")}: {CultureInfo.InstalledUICulture.Name}";
            string title = L10n.Text("WirePulse se ha cerrado inesperadamente");
            string record = L10n.Text("Inicio de la sesión anterior") + " · " + previous.Started.ToLocalTime().ToString("g");
            if (previous.Error is { } failure)
                record += $"\n{L10n.Text("Excepción")}: {failure.Type}\n{L10n.Text("Módulo")}: {failure.Module}\nHRESULT: 0x{failure.Code:X8}";
            var data = new Dictionary<string, string>
            {
                ["title"] = title,
                ["description"] = L10n.Text("Puedes reiniciar WirePulse o abrir solo los ajustes en modo seguro."),
                ["summary"] = summary,
                ["details"] = L10n.Text("Detalles técnicos"),
                ["record"] = record,
                ["copy"] = L10n.Text("Copiar detalles técnicos"),
                ["log"] = File.Exists(Log) ? Log : "",
                ["openLog"] = L10n.Language == "es" ? "Abrir registro completo de la sesión" : "Open full session log",
                ["privacy"] = L10n.Text("El informe se abre como borrador. Puedes revisarlo antes de enviarlo."),
                ["report"] = L10n.Text("Reportar un error en GitHub"),
                ["restart"] = L10n.Text("Reiniciar WirePulse"),
                ["safe"] = L10n.Text("Modo seguro"),
                ["close"] = L10n.Text("Cerrar"),
                ["url"] = "https://github.com/JLiveOf/wirepulse/issues/new?body=" + Uri.EscapeDataString($"## {title}\n\n{summary}\n\n{record}")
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
            var initial = new Session(UpdateService.InstalledVersion, DateTimeOffset.Now, backend);
            Write(initial);
            session = initial;
            if (File.Exists(Log)) File.Move(Log,Path.Combine(Settings.Folder,"previous-session.log"),true);
            var options = new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.Read};
            if (!OperatingSystem.IsWindows()) options.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;
            writer = TextWriter.Synchronized(new StreamWriter(new FileStream(Log,options)){AutoFlush=true});
            Console.SetOut(writer);
            Console.SetError(writer);
            Append($"[{initial.Started:O}] WirePulse {initial.Version} {initial.Backend}");
            AppDomain.CurrentDomain.UnhandledException += RecordUnhandled;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e); }
    }

    static void Write(Session record)
    {
        string temporary=Marker+".tmp-"+Guid.NewGuid().ToString("N");
        try {
            File.WriteAllText(temporary,JsonSerializer.Serialize(record));
            File.Move(temporary,Marker,overwrite:true);
        } finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    void RecordUnhandled(object sender,UnhandledExceptionEventArgs args)
    {
        if(args.IsTerminating && args.ExceptionObject is Exception error)RecordFailure(error);
    }

    public void RecordFailure(Exception error)
    {
        if(session is not { } current)return;
        static string Diagnostic(string? value)=>new string((value??"").Where(c=>char.IsAsciiLetterOrDigit(c)||c is '.' or '_' or '-' or '+').Take(160).ToArray());
        Append(error.ToString());
        var failure=new Failure(Diagnostic(error.GetType().FullName),Diagnostic(error.TargetSite?.Module.Name),error.HResult);
        try { Write(current with{Error=failure}); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    public void Dispose()
    {
        if (session==null) return;
        session=null;
        AppDomain.CurrentDomain.UnhandledException -= RecordUnhandled;
        try { File.Delete(Marker); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Trace.WriteLine(e); }
    }
}
