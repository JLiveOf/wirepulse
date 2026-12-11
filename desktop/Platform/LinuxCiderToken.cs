using System.Diagnostics;
using System.Text;

namespace WirePulse;

internal static class LinuxCiderToken
{
    const string Tool = "/usr/bin/secret-tool";

    public static string? Read(string profile)
    {
        try
        {
            var result = Run("lookup", profile);
            return result.Code == 0 ? result.Output.TrimEnd('\r', '\n') : null;
        }
        catch (InvalidOperationException) { return null; }
    }

    public static void Write(string profile, string token)
    {
        var result = Run(token.Length == 0 ? "clear" : "store", profile, token);
        if (result.Code != 0) throw Unavailable();
    }

    static (int Code, string Output) Run(string action, string profile, string token = "")
    {
        var info = new ProcessStartInfo(Tool)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardInput = true,
            RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8, StandardInputEncoding = new UTF8Encoding(false)
        };
        info.ArgumentList.Add(action);
        if (action == "store") info.ArgumentList.Add("--label=WirePulse · Cider");
        foreach (var argument in new[] { "application", "WirePulse", "service", "Cider", "profile", profile })
            info.ArgumentList.Add(argument);
        try
        {
            using var process = Process.Start(info) ?? throw Unavailable();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errors = process.StandardError.ReadToEndAsync(timeout.Token);
            try
            {
                if (action == "store")
                    process.StandardInput.WriteAsync(token.AsMemory(), timeout.Token).GetAwaiter().GetResult();
                process.StandardInput.Close();
                process.WaitForExitAsync(timeout.Token).GetAwaiter().GetResult();
                errors.GetAwaiter().GetResult();
                return (process.ExitCode, output.GetAwaiter().GetResult());
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill();
                throw Unavailable();
            }
        }
        catch (Exception e) when (e is IOException or System.ComponentModel.Win32Exception) { throw Unavailable(); }
    }

    static InvalidOperationException Unavailable() =>
        new(L10n.Text("No se pudo acceder al almacén de credenciales de Linux. Comprueba Secret Service y secret-tool."));
}
