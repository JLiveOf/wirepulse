using System.Text.Json.Nodes;
#if WINDOWS
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;
using Windows.Media.Audio;
#endif

namespace WirePulse;

internal sealed class BluetoothReceiver : IDisposable
{
    internal record Device(string Id, string Name);
    internal record Snapshot(bool Enabled, string Status, IReadOnlyList<Device> Devices, string ConnectedId = "", string Source = "", Track? Track = null);
    static readonly Snapshot Off = new(false, "Recepción Bluetooth desactivada", []);
    readonly SemaphoreSlim operations = new(1, 1);
    volatile Snapshot state = Off;
    volatile bool disposed;
    public Snapshot State => state;
#if WINDOWS
    AudioPlaybackConnection? connection;
#endif

    public async Task SetEnabled(bool enabled)
    {
        await operations.WaitAsync();
        try
        {
            if (disposed || enabled == state.Enabled) return;
            if (enabled)
            {
                state = new(true, "Buscando dispositivos Bluetooth compatibles", []);
                await RefreshCore();
            }
            else
            {
                await DisconnectCore();
                state = Off;
            }
        }
        finally { operations.Release(); }
    }

    public async Task Refresh()
    {
        if (!state.Enabled || disposed || !await operations.WaitAsync(0)) return;
        try { if (state.Enabled && !disposed) await RefreshCore(); }
        finally { operations.Release(); }
    }

    public async Task Connect(string id)
    {
        await operations.WaitAsync();
        try
        {
            if (disposed || !state.Enabled || !state.Devices.Any(d => d.Id == id))
                throw new InvalidOperationException(L10n.Text("Selecciona un dispositivo Bluetooth compatible."));
            if (state.ConnectedId == id) return;
            await DisconnectCore();
#if WINDOWS
            var candidate = AudioPlaybackConnection.TryCreateFromId(id)
                ?? throw new InvalidOperationException(L10n.Text("Windows no pudo crear la conexión Bluetooth."));
            try
            {
                await candidate.StartAsync();
                var result = await candidate.OpenAsync();
                if (result.Status != AudioPlaybackConnectionOpenResultStatus.Success)
                    throw new InvalidOperationException($"{L10n.Text("No se pudo abrir la conexión Bluetooth.")} ({result.Status})");
                if (disposed) return;
                connection = candidate;
                state = state with { ConnectedId = id, Status = "Conexión de audio Bluetooth abierta" };
            }
            finally { if (!ReferenceEquals(candidate, connection)) candidate.Dispose(); }
#else
            await Profile(id, "ConnectProfile");
            state = state with { ConnectedId = id, Status = "Esperando audio Bluetooth del teléfono" };
#endif
        }
        finally { operations.Release(); }
    }

    public async Task Disconnect()
    {
        await operations.WaitAsync();
        try { if (!disposed) { await DisconnectCore(); if (state.Enabled) await RefreshCore(); } }
        finally { operations.Release(); }
    }

    async Task RefreshCore()
    {
        try
        {
#if WINDOWS
            var adapter = await BluetoothAdapter.GetDefaultAsync();
            if (adapter is null || !adapter.IsClassicSupported)
            {
                connection?.Dispose();
                connection = null;
                state = new(true, "No hay adaptador Bluetooth clásico compatible", []);
                return;
            }
            var devices = await DeviceInformation.FindAllAsync(AudioPlaybackConnection.GetDeviceSelector());
            if (disposed) return;
            if (connection != null && connection.State != AudioPlaybackConnectionState.Opened)
            {
                connection.Dispose();
                connection = null;
            }
            var list = devices.Select(d => new Device(d.Id, d.Name)).ToArray();
            state = new(true, connection != null ? "Conexión de audio Bluetooth abierta" :
                list.Length == 0 ? "Empareja un teléfono Bluetooth en los ajustes del sistema" : "Selecciona un teléfono Bluetooth",
                list, connection != null ? state.ConnectedId : "");
#else
            await RefreshLinux();
#endif
        }
        catch (Exception)
        {
            if (!disposed) state = state with { Status = "No se pudo consultar la recepción Bluetooth", Source = "", Track = null };
        }
    }

    async Task DisconnectCore()
    {
#if WINDOWS
        connection?.Dispose();
        connection = null;
        await Task.CompletedTask;
#else
        if (state.ConnectedId.Length > 0) await Profile(state.ConnectedId, "DisconnectProfile");
#endif
        state = state with { ConnectedId = "", Source = "", Track = null };
    }

#if !WINDOWS
    const string SinkUuid = "0000110b-0000-1000-8000-00805f9b34fb";
    const string SourceUuid = "0000110a-0000-1000-8000-00805f9b34fb";
    static JsonNode? Value(JsonNode? properties, string name) => properties?[name]?["data"];
    static bool HasUuid(JsonNode? props, string uuid) => Value(props, "UUIDs") is JsonArray list &&
        list.Any(item => string.Equals(item?.ToString(), uuid, StringComparison.OrdinalIgnoreCase));
    static async Task Profile(string id, string method)
    {
        var result = await Commands.Run("busctl", "--system", "--timeout=5s", "call", "org.bluez", id, "org.bluez.Device1", method, "s", SourceUuid);
        if (result.Code != 0 && method == "ConnectProfile")
            throw new InvalidOperationException(L10n.Text("BlueZ no pudo abrir el perfil de audio del teléfono."));
    }

    async Task RefreshLinux()
    {
        var response = await Commands.Run("busctl", "--system", "--timeout=3s", "--json=short", "call", "org.bluez", "/", "org.freedesktop.DBus.ObjectManager", "GetManagedObjects");
        if (response.Code != 0 || JsonNode.Parse(response.Text)?["data"] is not JsonArray data || data.FirstOrDefault() is not JsonObject objects)
        {
            state = new(true, "Servicio Bluetooth de Linux no disponible", []);
            return;
        }

        var adapters = objects.Where(pair=>pair.Value?["org.bluez.Adapter1"] != null).ToArray();
        if (adapters.Length == 0)
        {
            state = new(true, "No hay adaptador Bluetooth clásico compatible", []);
            return;
        }
        var sinks = adapters.Where(pair=>Value(pair.Value?["org.bluez.Adapter1"],"Powered")?.GetValue<bool>() == true &&
            HasUuid(pair.Value?["org.bluez.Adapter1"],SinkUuid)).Select(pair=>pair.Key + "/").ToArray();
        if (sinks.Length == 0)
        {
            state = new(true, "Activa Bluetooth y comprueba la recepción A2DP en el sistema", []);
            return;
        }
        var peers = objects.Where(pair=>sinks.Any(prefix=>pair.Key.StartsWith(prefix,StringComparison.Ordinal)) &&
            Value(pair.Value?["org.bluez.Device1"],"Paired")?.GetValue<bool>() == true &&
            HasUuid(pair.Value?["org.bluez.Device1"],SourceUuid)).ToArray();
        var devices = peers.Select(pair=>new Device(pair.Key,Value(pair.Value?["org.bluez.Device1"],"Alias")?.ToString() ?? "Bluetooth")).ToArray();
        var selected = peers.FirstOrDefault(pair=>pair.Key==state.ConnectedId);
        if (selected.Value == null)
        {
            state = new(true, devices.Length == 0 ? "Empareja un teléfono Bluetooth en los ajustes del sistema" : "Selecciona un teléfono Bluetooth",devices);
            return;
        }

        var address = Value(selected.Value["org.bluez.Device1"],"Address")?.ToString() ?? "";
        var captures = await Commands.Run("pactl","--format=json","list","sources");
        var sources = captures.Code==0 ? JsonNode.Parse(captures.Text) as JsonArray : null;
        var source = sources?.FirstOrDefault(src=>IsIncomingSource(src,address))?["name"]?.ToString() ?? "";
        Track? track = null;
        if (source.Length > 0 && objects.FirstOrDefault(p=>p.Key.StartsWith(selected.Key+"/",StringComparison.Ordinal) &&
            p.Value?["org.bluez.MediaPlayer1"] != null).Value?["org.bluez.MediaPlayer1"] is JsonObject player)
        {
            var info = Value(player,"Track");
            string Text(string key) => Value(info,key)?.ToString() ?? "";
            double Milliseconds(JsonNode? value) => double.TryParse(value?.ToString(),System.Globalization.CultureInfo.InvariantCulture,out double n) ? n/1000 : 0;
            if (Text("Title").Length > 0)
                track = new("Bluetooth",Text("Title"),Text("Artist"),Text("Album"),Milliseconds(Value(info,"Duration")),
                    Milliseconds(Value(player,"Position")),Value(player,"Status")?.ToString()=="playing");
        }
        if (!disposed) state = new(true, source.Length>0 ? "Audio Bluetooth disponible" : "Esperando audio Bluetooth del teléfono",
            devices, selected.Key, source, track);
    }

    static bool IsIncomingSource(JsonNode? source,string address)
    {
        if (address.Length != 17 || source?["name"]?.ToString() is not { } name) return false;
        string key=address.Replace(':','_');
        return (name.StartsWith("bluez_input."+key,StringComparison.OrdinalIgnoreCase) ||
                name.StartsWith("bluez_source."+key,StringComparison.OrdinalIgnoreCase)) &&
               !name.EndsWith(".monitor",StringComparison.OrdinalIgnoreCase);
    }
#endif

    public void Dispose()
    {
        disposed = true;
#if WINDOWS
        connection?.Dispose();
        connection = null;
#endif
    }
}
