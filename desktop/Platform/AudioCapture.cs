using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
#if WINDOWS
using NAudio.CoreAudioApi;
using NAudio.Wave;
#endif
namespace WirePulse;

public sealed partial class AudioCapture(Spectrum spectrum, bool focus = false, Func<string>? provider = null, Func<string>? bluetoothSource = null) : IDisposable
{
    int disposedCapture;readonly CancellationTokenSource stop = new(); public string Status { get; private set; } = "Conectando audio del sistema"; Task? worker;
    public bool Focused => focus;
    public void Start() => worker = Task.Run(focus ? RunFocused : Run);
    static string MusicApp(string name)
    {
        name=name.ToLowerInvariant();
        if(name.Contains("spotify"))return "Spotify";
        if(name.Contains("cider"))return "Cider";
        if(name.Contains("applemusic")||name.Contains("apple music"))return "Apple Music";
        if(name.Contains("firefox"))return "Firefox";
        if(name.Contains("chromium")||name.Contains("chrome"))return "Chrome";
        if(name.Contains("msedge")||name.Contains("microsoft edge"))return "Edge";
        if(name.Contains("brave"))return "Brave";
        if(name.Contains("vivaldi"))return "Vivaldi";
        if(name.Contains("opera"))return "Opera";
        if(name.Contains("librewolf"))return "LibreWolf";
        return "";
    }
    int Preference(string name) => name == provider?.Invoke() ? 2 : name is "Cider" or "Spotify" or "Apple Music" ? 1 : 0;
#if WINDOWS
 WasapiLoopbackCapture? capture;string endpoint="";int windowsDisposed;
 void StopEndpoint(){
  var previous=capture;capture=null;endpoint="";previous?.Dispose();
 }
 void StartEndpoint(MMDevice device,Func<bool>? allowed=null){
     var previous=capture;capture=null;previous?.Dispose();
     var next=new WasapiLoopbackCapture(device);capture=next;endpoint=device.ID;
     var format=next.WaveFormat;float[] converted=[];
     // Initialize diagnostics even when WASAPI sends no buffers during silence.
     var silence=new float[Math.Max(1,format.SampleRate/60)*format.Channels];
     spectrum.Push(silence,silence.Length,format.Channels,format.SampleRate);
     next.DataAvailable+=(_,e)=>{
      // A late callback from the previous endpoint must never use the new format.
      if(!ReferenceEquals(capture,next)||stop.IsCancellationRequested)return;
      if(allowed!=null&&!allowed()){
       spectrum.Push(silence,silence.Length,format.Channels,format.SampleRate);
       return;
      }
      int bytes=format.BitsPerSample/8;if(bytes<1)return;int count=e.BytesRecorded/bytes;
      if(converted.Length<count)converted=new float[count];
      bool floating=format.Encoding==WaveFormatEncoding.IeeeFloat||(format is WaveFormatExtensible ext&&ext.SubFormat==new Guid("00000003-0000-0010-8000-00aa00389b71"));
      for(int i=0;i<count;i++){int p=i*bytes;converted[i]=floating&&bytes==4?BitConverter.ToSingle(e.Buffer,p):bytes switch{1=>(e.Buffer[p]-128)/128f,2=>BitConverter.ToInt16(e.Buffer,p)/32768f,3=>((e.Buffer[p]|e.Buffer[p+1]<<8|e.Buffer[p+2]<<16)<<8>>8)/8388608f,4=>BitConverter.ToInt32(e.Buffer,p)/2147483648f,_=>0};}
      spectrum.Push(converted,count,format.Channels,format.SampleRate);
     };
     next.RecordingStopped+=(_,e)=>{if(ReferenceEquals(capture,next)){Status=e.Exception==null?"Reconectando audio del sistema":"Audio desconectado: "+e.Exception.Message;endpoint="";}};
     next.StartRecording();Status=$"WASAPI loopback · {format.SampleRate} Hz";
 }
 async Task Run(){
  using var enumerator=new MMDeviceEnumerator();
  while(!stop.IsCancellationRequested){
   try{
    using var device=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia);
    if(endpoint!=device.ID||capture==null){
     StartEndpoint(device);
    }
   }catch(Exception e){Status=e.Message;endpoint="";}
   try{await Task.Delay(2000,stop.Token);}catch(OperationCanceledException){break;}
  }
  var last=capture;capture=null;last?.Dispose();
 }
#else
    Process? process; string sink = "", focusedStream=""; CancellationTokenSource? captureStop;Task? readTask;
    Task RunFocused()=>Run();
    async Task Run()
    {
        while (!stop.IsCancellationRequested)
        {
            try
            {
                var info = await Commands.Run("pactl", "--format=json", "info"); if (info.Code != 0) throw new Exception("Instala pulseaudio-utils y comprueba PulseAudio/PipeWire."); var name = JsonNode.Parse(info.Text)?["default_sink_name"]?.GetValue<string>(); if (string.IsNullOrWhiteSpace(name)) throw new Exception("No se encuentra la salida de audio predeterminada."); string stream="";
                string incoming=bluetoothSource?.Invoke()??"";
                if(incoming.Length>0) Status="Audio Bluetooth";
                else if(focus){
                    var inputs=await Commands.Run("pactl","--format=json","list","sink-inputs");
                    var sources=await Commands.Run("pactl","--format=json","list","sinks");
                    var selected=(JsonNode.Parse(inputs.Code==0?inputs.Text:"[]") as JsonArray??new())
                        .OfType<JsonObject>().Where(i=>i["corked"]?.ToString()!="true")
                        .Select(i=>(Index:i["index"]?.ToString()??"",Sink:i["sink"]?.ToString(), App:MusicApp(
                            i["properties"]?["application.process.binary"]?.ToString()+" "+
                            i["properties"]?["application.name"]?.ToString())))
                        .Where(i=>i.App.Length>0&&i.Index.Length>0)
                        .OrderByDescending(i=>Preference(i.App)).ThenByDescending(i=>i.Index==focusedStream).FirstOrDefault();
                    if(string.IsNullOrEmpty(selected.Index)){
                        await StopRecorder();sink="";focusedStream="";Status="Esperando audio de una app de música";
                        await Task.Delay(900,stop.Token);continue;
                    }
                    var output=(JsonNode.Parse(sources.Code==0?sources.Text:"[]") as JsonArray??new()).OfType<JsonObject>()
                        .FirstOrDefault(i=>i["index"]?.ToString()==selected.Sink);
                    name=output?["name"]?.ToString()??name;stream=selected.Index;
                    Status=$"Escuchando {selected.App}";
                }
                string inputDevice = incoming.Length>0 ? incoming : name+".monitor";
                if (sink != inputDevice || focusedStream!=stream || process == null || process.HasExited)
                {
                    await StopRecorder();if(stop.IsCancellationRequested)break;
                    if(focus)spectrum.Reset();focusedStream=stream;
                    sink = inputDevice; int rate = 48000; var list = await Commands.Run("pactl", "--format=json", "list", incoming.Length>0?"sources":"sinks"); if (list.Code == 0 && JsonNode.Parse(list.Text) is JsonArray entries) { foreach (var entry in entries) { if (entry?["name"]?.GetValue<string>() != (incoming.Length>0?incoming:name)) continue; var spec = entry["sample_specification"]?.GetValue<string>() ?? ""; var match = System.Text.RegularExpressions.Regex.Match(spec, @"(\d+)Hz"); if (match.Success) rate = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture); } }
                    captureStop = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); process = new Process { StartInfo = new() { FileName = "parec", RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false } }; foreach (var a in new[] { "--device=" + inputDevice, "--format=float32le", "--rate=" + rate, "--channels=2", "--raw", "--latency-msec=25", "--process-time-msec=10", "--client-name=WirePulse" }) process.StartInfo.ArgumentList.Add(a); if(stream.Length>0)process.StartInfo.ArgumentList.Add("--monitor-stream="+stream);process.Start(); _ = process.StandardError.ReadToEndAsync(); readTask = Read(process, rate, captureStop.Token); if(!focus && incoming.Length==0)Status = $"Monitor {name} · {rate} Hz";
                }
            }
            catch (Exception e) { Status = e.Message; sink = ""; }
            try { await Task.Delay(focus?900:2000, stop.Token); } catch { break; }
        }
        await StopRecorder();
    }
    async Task StopRecorder()
    {
        if(process==null)return;
        captureStop?.Cancel();try{process.Kill(true);}catch(InvalidOperationException){}
        if(readTask!=null)try{await readTask;}catch(OperationCanceledException){}
        process.Dispose();process=null;captureStop?.Dispose();captureStop=null;readTask=null;
        if(focus)spectrum.Reset();
    }
    async Task Read(Process p, int rate, CancellationToken token) { try { var bytes = new byte[8192]; var floats = new float[2048]; int offset = 0; while (!token.IsCancellationRequested) { int n = await p.StandardOutput.BaseStream.ReadAsync(bytes.AsMemory(offset, bytes.Length - offset), token); if (n == 0) break; int total = offset + n, aligned = total - total % 8; Buffer.BlockCopy(bytes, 0, floats, 0, aligned); spectrum.Push(floats, aligned / 4, 2, rate); offset = total - aligned; if (offset > 0) Buffer.BlockCopy(bytes, aligned, bytes, 0, offset); } } catch (OperationCanceledException) { } catch (Exception e) { Status = e.Message; } }
#endif
    public void Dispose()
    {
        if(Interlocked.Exchange(ref disposedCapture,1)!=0)return;
#if WINDOWS
        if(Interlocked.Exchange(ref windowsDisposed,1)!=0)return;
#endif
        stop.Cancel();
#if !WINDOWS
        try { process?.Kill(true); } catch { }
#endif
        try { worker?.Wait(TimeSpan.FromSeconds(3)); } catch { }
        stop.Dispose();
    }
}
