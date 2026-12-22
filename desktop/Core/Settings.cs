using System.Text.Json;
using System.Text.Json.Nodes;
namespace WirePulse;

public sealed record ControlSpec(string Key, string Title, string Kind, JsonNode? Value, string Group, double Min, double Max, double Step);
public sealed class Settings
{
    public static readonly string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WirePulse");
    static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy=JsonNamingPolicy.CamelCase, WriteIndented = true };
    internal static readonly IReadOnlyList<ControlSpec> ControlSpecs = JsonSerializer.Deserialize<List<ControlSpec>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Assets", "controls.json")), Json)!;
    public IReadOnlyList<ControlSpec> Specs => ControlSpecs;
    public Dictionary<string, JsonNode?> Values { get; set; } = [];
    public string MediaSource { get; set; } = "Automático";
    public bool TopCentered { get; set; } = true;
    public double TopMargin { get; set; } = 4.8;
    public string CiderUrl { get; set; } = "http://127.0.0.1:10767";
    public bool FocusMusicAudio { get; set; }
    public bool UseCiderBpm { get; set; }
    public bool TempoPulses { get; set; }
    public bool SmartReactions {get;set;}=true;
    public bool BassPulses { get; set; }
    public bool EstimateBpm { get; set; } = true;
    public string LrclibAppId { get; set; } = "";
    string ciderToken = "", linuxSavedToken = "";
    bool linuxTokenStored, linuxLegacyToken, linuxTokenChanged;
    public string CiderToken
    {
        get => ciderToken;
        set { ciderToken = value; linuxTokenChanged = true; }
    }
    public SceneDocument? Scene{get;set;}
    public bool EditorSnap{get;set;}=true;
    public bool Ephemeral{get;set;}
    public string WindowsEngine{get;set;}=RenderEngines.Default;
    public string WindowsRenderer {get;set;}=GraphicsBackend.Default;
    public string RenderProfile { get; set; } = "Automático";
    public bool SuspendMaximized {get;set;}=true;
    public bool SuspendFullscreen { get; set; } = true;
    public string BackgroundStyle{get;set;}="Estrellas";
    public string ClockFont{get;set;}="System";
    public Dictionary<string,GradientSpec> Gradients{get;set;}=[];
    public GradientSpec Gradient(string key)=>Gradients.GetValueOrDefault(key)??new();
    public bool StartupAsked { get; set; }
    public bool Paused { get; set; }
    public bool IndependentDisplays { get; set; }
    internal string TimePulseFolder=>Path.Combine(Folder,"TimePulse",Path.GetFileName(file));
    internal string DesignTitle="";
    internal bool Sharing;
    readonly string file;
    public bool HasSaved => File.Exists(Path.Combine(Folder, file));
    public event Action? Changed;
    public Settings(string? profile = null, Settings? template = null) { file = profile == null ? "settings.json" : "display-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(profile)))[..16] + ".json"; Reset(false); if (template != null) { Gradients=template.Gradients.ToDictionary(p=>p.Key,p=>p.Value with{});Values = template.Values.ToDictionary(x => x.Key, x => x.Value?.DeepClone()); TopCentered = template.TopCentered; TopMargin = template.TopMargin; Scene=template.Scene?.Clone();EditorSnap=template.EditorSnap;RenderProfile = template.RenderProfile; SuspendFullscreen = template.SuspendFullscreen;SuspendMaximized=template.SuspendMaximized;BackgroundStyle=template.BackgroundStyle;ClockFont=template.ClockFont; } try { var n = ReadPreferences();Gradients=n["gradients"]?.Deserialize<Dictionary<string,GradientSpec>>(Json)??Gradients;Scene=n["scene"]?.Deserialize<SceneDocument>(Json);Scene?.Sanitize();DesignTitle=n["designTitle"]?.ToString()??TimePulse.LegacyTitle(n["activeDesign"]?.ToString());EditorSnap=n["editorSnap"]?.GetValue<bool>()??true;WindowsEngine=RenderEngines.Normalize(n["windowsEngine"]?.GetValue<string>()??WindowsEngine);WindowsRenderer=GraphicsBackend.Normalize(n["windowsRenderer"]?.GetValue<string>()); BackgroundStyle=n["backgroundStyle"]?.GetValue<string>()??BackgroundStyle;ClockFont=n["clockFont"]?.GetValue<string>()??ClockFont;StartupAsked = n["startupAsked"]?.GetValue<bool>() ?? false; SuspendMaximized=n["suspendMaximized"]?.GetValue<bool>()??true; SuspendFullscreen = n["suspendFullscreen"]?.GetValue<bool>() ?? true; RenderProfile = n["renderProfile"]?.GetValue<string>() ?? "Automático"; IndependentDisplays = n["independentDisplays"]?.GetValue<bool>() ?? false; foreach (var kv in n["values"]!.AsObject()) if (Values.ContainsKey(kv.Key)) Values[kv.Key] = kv.Value?.DeepClone(); MediaSource = n["mediaSource"]?.GetValue<string>() ?? "Automático"; TopCentered = n["topCentered"]?.GetValue<bool>() ?? true; TopMargin = n["topMargin"]?.GetValue<double>() ?? 4.8; CiderUrl = n["ciderUrl"]?.GetValue<string>() ?? CiderUrl; FocusMusicAudio = n["focusMusicAudio"]?.GetValue<bool>() ?? false; UseCiderBpm = n["useCiderBpm"]?.GetValue<bool>() ?? false; TempoPulses = n["tempoPulses"]?.GetValue<bool>() ?? false; SmartReactions=n["smartReactions"]?.GetValue<bool>()??true; BassPulses = n["bassPulses"]?.GetValue<bool>() ?? false; EstimateBpm = n["estimateBpm"]?.GetValue<bool>() ?? true; LrclibAppId = n["lrclibAppId"]?.GetValue<string>() ?? ""; ciderToken = ReadCiderToken(n);MigrateCiderToken(n); } catch { } Sanitize(); Scene?.MigrateLegacyBackdrop(this); }
    void Sanitize() { Gradients=Gradients.Take(32).ToDictionary(p=>p.Key,p=>p.Value?.Clean()??new()); foreach (var spec in Specs) { var value = Values[spec.Key] as JsonValue; bool valid = false; if (spec.Kind == "slider" && value != null && value.TryGetValue<double>(out var number) && double.IsFinite(number)) { Values[spec.Key] = JsonValue.Create(Math.Clamp(number, spec.Min, spec.Max)); valid = true; } else if (spec.Kind is "bool" or "toggle") valid = value != null && (value.TryGetValue<bool>(out _) || value.TryGetValue<double>(out _)); else if (value != null && value.TryGetValue<string>(out var text)) valid = spec.Kind != "color" || Avalonia.Media.Color.TryParse(text, out _); if (!valid) Values[spec.Key] = spec.Value?.DeepClone(); } if(BackgroundStyle is not("Estrellas" or "Malla" or "Neko Rain" or "Aurora"))BackgroundStyle="Estrellas";TopMargin = double.IsFinite(TopMargin) ? Math.Clamp(TopMargin, 0, 80) : 4.8; if (RenderProfile is not ("Automático" or "Calidad" or "Ligero")) RenderProfile = "Automático"; }
    public double N(string key) => Values[key] is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
    public bool On(string key) => Values[key] is JsonValue v && v.TryGetValue<bool>(out var b) ? b : N(key) > .5;
    public string Text(string key) => Values[key]?.GetValue<string>() ?? "";
    public void Set(string key, object value) { Values[key] = JsonSerializer.SerializeToNode(value); Save(); }
    public void ResetPreferences(string category)
    {
        foreach (var spec in Specs.Where(spec => spec.Group == category && !EditorWindow.LayoutKeys.Contains(spec.Key)))
            Values[spec.Key] = spec.Value?.DeepClone();
        switch (category)
        {
            case "Audio":
                SmartReactions=true; FocusMusicAudio = UseCiderBpm = TempoPulses = BassPulses = false;
                EstimateBpm = true;
                break;
            case "Conexiones de terceros":
                CiderUrl = "http://127.0.0.1:10767";
                CiderToken = LrclibAppId = "";
                break;
            case "Rendimiento":
                Paused = false;
                SuspendMaximized = SuspendFullscreen = true;
                RenderProfile = "Automático";
                WindowsRenderer = GraphicsBackend.Default;
                WindowsEngine = RenderEngines.Default;
                break;
        }
        Save();
    }

    public void Reset(bool save = true) { DesignTitle="";Values = Specs.ToDictionary(x => x.Key, x => x.Value?.DeepClone()); Scene=null;Gradients=[];TopCentered = true; TopMargin = 4.8;BackgroundStyle="Estrellas";ClockFont="System"; if (save) { Scene=SceneDocument.CreateDefault(); Save(); } }
    public Settings Preview(){var copy=new Settings("preview-"+Guid.NewGuid(),this){Ephemeral=true,Sharing=Sharing,ClockFont=ClockFont,BackgroundStyle=BackgroundStyle,Scene=Scene?.Clone()};return copy;}
    string ReadCiderToken(JsonNode node)
    {
        if(OperatingSystem.IsWindows()&&node["ciderTokenProtected"]?.GetValue<string>() is { } protectedToken)
            return WindowsCiderToken.Unprotect(protectedToken);
        var legacy = node["ciderToken"]?.GetValue<string>()??"";
        if (!OperatingSystem.IsLinux()) return legacy;
        linuxLegacyToken = legacy.Length > 0;
        linuxTokenStored = node["ciderTokenInSecretService"]?.GetValue<bool>() == true;
        if (linuxLegacyToken) {
            var path = Path.Combine(Folder, file);
            try { File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            return legacy;
        }
        if (linuxTokenStored) linuxSavedToken = LinuxCiderToken.Read(file) ?? "";
        return linuxSavedToken;
    }
    void MigrateCiderToken(JsonNode node)
    {
        if(node is not JsonObject preferences || CiderToken.Length==0 || preferences["ciderToken"] is not JsonValue)return;
        if(OperatingSystem.IsWindows()){
            preferences["ciderTokenProtected"]=WindowsCiderToken.Protect(CiderToken);
        }else if(OperatingSystem.IsLinux()){
            LinuxCiderToken.Write(file,CiderToken);
            preferences["ciderTokenInSecretService"]=true;
        }else return;
        preferences.Remove("ciderToken");
        WritePreferences(file,preferences.ToJsonString(Json));
        if(OperatingSystem.IsLinux()){
            linuxTokenStored=true;
            linuxLegacyToken=false;
            linuxSavedToken=CiderToken;
        }
    }

    bool SaveLinuxToken()
    {
        if (!OperatingSystem.IsLinux()) return false;
        if (linuxLegacyToken || linuxTokenChanged && (CiderToken != linuxSavedToken || linuxTokenStored && CiderToken.Length == 0)) {
            if (CiderToken.Length > 0 || linuxTokenStored) LinuxCiderToken.Write(file, CiderToken);
            linuxSavedToken = CiderToken;
            linuxTokenStored = CiderToken.Length > 0;
        }
        linuxTokenChanged = false;
        return linuxTokenStored;
    }

    internal void ClearExternalCiderToken()
    {
        if (OperatingSystem.IsLinux() && linuxTokenStored) LinuxCiderToken.Write(file, "");
    }

    const long ConfigLimit=16*1024*1024;
    static JsonObject? ReadDocument(string path)
    {
        try {
            using var stream=File.OpenRead(path);
            if(stream.Length>ConfigLimit)return null;
            return JsonNode.Parse(stream) is JsonObject node && node["values"] is JsonObject ? node:null;
        }catch(Exception e) when (e is IOException or UnauthorizedAccessException or JsonException){return null;}
    }

    JsonObject ReadPreferences()
    {
        string path=Path.Combine(Folder,file);
        return ReadDocument(path)??ReadDocument(path+".bak")??throw new InvalidDataException("No se pudieron leer los ajustes.");
    }

    const string EditorGuidePreference = "editor-guide.json";
    internal static bool EditorGuideHidden
    {
        get => ReadDocument(Path.Combine(Folder,EditorGuidePreference))?["hidden"]?.GetValue<bool>() == true;
        set
        {
            Directory.CreateDirectory(Folder);
            WritePreferences(EditorGuidePreference, JsonSerializer.Serialize(new { hidden=value }));
        }
    }

    static void WritePreferences(string file,string json)
    {
        string target=Path.Combine(Folder,file);
        // Keep only a valid previous document, and never copy a legacy token into a backup.
        if (ReadDocument(target) is { } previous && previous["ciderToken"] is not JsonValue)
            WriteAtomic(target+".bak",previous.ToJsonString(Json));
        WriteAtomic(target,json);
    }

    static void WriteAtomic(string target,string json)
    {
        string temporary=target+".tmp-"+Guid.NewGuid().ToString("N");
        var options=new FileStreamOptions{Mode=FileMode.CreateNew,Access=FileAccess.Write,Share=FileShare.None};
        if(!OperatingSystem.IsWindows())options.UnixCreateMode=UnixFileMode.UserRead|UnixFileMode.UserWrite;
        try{
            using(var stream=new FileStream(temporary,options)){
                using var output=new StreamWriter(stream,leaveOpen:true);
                output.Write(json);
                output.Flush();
                stream.Flush(flushToDisk:true);
            }
            File.Move(temporary,target,true);
        }finally{if(File.Exists(temporary))File.Delete(temporary);}
    }
    public void Save() { if(Ephemeral){Changed?.Invoke();return;}Directory.CreateDirectory(Folder); bool secretService=SaveLinuxToken(); WritePreferences(file, JsonSerializer.Serialize(new { gradients=Gradients,windowsEngine=WindowsEngine,scene=Scene,designTitle=DesignTitle,editorSnap=EditorSnap,windowsRenderer=WindowsRenderer,backgroundStyle=BackgroundStyle,clockFont=ClockFont,startupAsked = StartupAsked, suspendFullscreen = SuspendFullscreen,suspendMaximized=SuspendMaximized, renderProfile = RenderProfile, independentDisplays = IndependentDisplays, values = Values, mediaSource = MediaSource, topCentered = TopCentered, topMargin = TopMargin, ciderUrl = CiderUrl, ciderTokenInSecretService=secretService, ciderTokenProtected=OperatingSystem.IsWindows()?WindowsCiderToken.Protect(CiderToken):null, focusMusicAudio = FocusMusicAudio, estimateBpm = EstimateBpm, useCiderBpm = UseCiderBpm, tempoPulses = TempoPulses, smartReactions=SmartReactions,bassPulses = BassPulses, lrclibAppId = LrclibAppId }, Json)); linuxLegacyToken=false; Changed?.Invoke(); }
}
