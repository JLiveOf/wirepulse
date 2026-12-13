#if WINDOWS
using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace WirePulse;

public sealed partial class AudioCapture
{
    // A2DP Sink is rendered by Audiosrv, whose process loopback can be silent.
    // Only use the output carrying the connected phone, while its session is audible.
    static bool IsSink(string label) =>
        label.EndsWith(" A2DP SNK)",StringComparison.OrdinalIgnoreCase) ||
        label.EndsWith(" A2DP SNK",StringComparison.OrdinalIgnoreCase);

    async Task MonitorPhone(MMDevice device,string phone,string sinkLabel)
    {
        int audible=0;
        var manager=device.AudioSessionManager;
        try
        {
            StartEndpoint(device,()=>Volatile.Read(ref audible)!=0 && bluetoothSource?.Invoke()==phone);
            Status=L10n.Text("Bluetooth · salida compartida filtrada por actividad");
            while (!stop.IsCancellationRequested && endpoint.Length>0 && bluetoothSource?.Invoke()==phone)
            {
                bool found=false,playing=false,other=false;
                manager.RefreshSessions();
                var sessions=manager.Sessions;
                for(int i=0;i<sessions.Count;i++)
                {
                    using var session=sessions[i];
                    if(session.State!=AudioSessionState.AudioSessionStateActive)continue;
                    bool signal=session.AudioMeterInformation.MasterPeakValue>0.00005f;
                    if(session.DisplayName==sinkLabel){found=true;playing|=signal;}
                    // WASAPI lists our own loopback reader as another active session.
                    else if(session.GetProcessID!=Environment.ProcessId)other|=signal;
                }
                Volatile.Write(ref audible,playing&&!other?1:0);
                if(!found)break;
                await Task.Delay(45,stop.Token);
            }
        }
        finally { Volatile.Write(ref audible,0);StopEndpoint();spectrum.Reset(); }
    }

    async Task RunFocused()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
        {
            Status = "La escucha por aplicación requiere Windows 11 o una versión compatible de Windows.";
            return;
        }

        using var devices = new MMDeviceEnumerator();
        ProcessLoopback? loopback = null;
        int selected = 0;
        long inspect = 0;
        try
        {
            while (!stop.IsCancellationRequested)
            {
                try
                {
                    long now = Stopwatch.GetTimestamp();
                    if (now >= inspect)
                    {
                        inspect = now + Stopwatch.Frequency;
                        var sinks=new List<(string Endpoint,string Label)>();
                        var phone = bluetoothSource?.Invoke() ?? "";
                        var candidates = new List<(int Pid, string Name, int Priority)>();
                        var endpoints = devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                        foreach (var endpoint in endpoints)
                        {
                            using (endpoint)
                            {
                                var sessions = endpoint.AudioSessionManager.Sessions;
                                for (int i = 0; i < sessions.Count; i++)
                                {
                                    using var session = sessions[i];
                                    if (session.State != AudioSessionState.AudioSessionStateActive) continue;
                                    if (phone.Length>0 && IsSink(session.DisplayName) && session.GetProcessID!=0)
                                    {
                                        try
                                        {
                                            using var host=Process.GetProcessById((int)session.GetProcessID);
                                            if(host.ProcessName.Equals("svchost",StringComparison.OrdinalIgnoreCase))
                                                sinks.Add((endpoint.ID,session.DisplayName));
                                        }
                                        catch(ArgumentException) { }
                                    }
                                    if (session.GetProcessID == 0) continue;
                                    try
                                    {
                                        using var app = Process.GetProcessById((int)session.GetProcessID);
                                        string processName = app.ProcessName;
                                        if (phone.Length > 0 && !processName.Equals("svchost", StringComparison.OrdinalIgnoreCase)
                                            && !processName.Equals("audiodg", StringComparison.OrdinalIgnoreCase)
                                            && string.Equals(session.DisplayName, phone, StringComparison.OrdinalIgnoreCase))
                                        {
                                            candidates.Add((app.Id, phone, 3));
                                            continue;
                                        }
                                        string name = MusicApp(processName);
                                        if (name.Length == 0 && processName.Equals("AMPLibraryAgent", StringComparison.OrdinalIgnoreCase))
                                            name = "Apple Music";
                                        if (name.Length > 0) candidates.Add((app.Id, name, Preference(name)));
                                    }
                                    catch (ArgumentException) { }
                                }
                            }
                        }

                        var next = candidates.OrderByDescending(x => x.Priority)
                            .ThenByDescending(x => x.Pid == selected).FirstOrDefault();
                        // Windows can retain an older pairing name in the endpoint label.
                        // Never guess between multiple active A2DP sessions.
                        var sink=sinks.Count==1?sinks[0]:sinks.FirstOrDefault(x=>
                            x.Label.Contains(phone+" A2DP SNK",StringComparison.OrdinalIgnoreCase));
                        if(sink.Endpoint!=null && next.Priority<3)
                        {
                            loopback?.Dispose();loopback=null;selected=0;
                            spectrum.Reset();
                            using var output=devices.GetDevice(sink.Endpoint);
                            await MonitorPhone(output,phone,sink.Label);
                            inspect=0;
                            continue;
                        }
                        if (selected != next.Pid || (next.Pid != 0 && loopback == null))
                        {
                            loopback?.Dispose(); loopback = null;
                            spectrum.Reset();
                            selected = next.Pid;
                            if (selected != 0) loopback = await ProcessLoopback.Open(selected, stop.Token);
                        }
                        Status = loopback != null ? $"Escuchando {next.Name}" :
                            phone.Length > 0 ? L10n.Text("Sin sesión Bluetooth aislable. Esperando una app de música.") :
                            "Esperando audio de una app de música";
                    }
                    loopback?.Read(spectrum);
                    if (loopback == null) await Task.Delay(150, stop.Token);
                    else loopback.WaitForSamples(stop.Token);
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
                catch (Exception e)
                {
                    loopback?.Dispose(); loopback = null; selected = 0; spectrum.Reset();
                    Status = "No se pudo capturar el audio de la aplicación: " + e.Message;
                    await Task.Delay(1000, stop.Token);
                }
            }
        }
        finally { loopback?.Dispose(); }
    }

    public sealed class ProcessLoopback(AudioClient client) : IDisposable
    {
        const int Rate = 44100, Channels = 2;
        short[] pcm = [];
        float[] samples = [];
        readonly AutoResetEvent sampleReady = new(false);
        AudioCaptureClient? reader;
        bool started;

        public static async Task<ProcessLoopback> Open(int process, CancellationToken token)
        {
            var callback = new Activation();
            var parameters = new ActivationParameters { Type = 1, Process = (uint)process };
            nint data = Marshal.AllocCoTaskMem(Marshal.SizeOf<ActivationParameters>());
            nint operation = 0;
            try
            {
                Marshal.StructureToPtr(parameters, data, false);
                var variant = new BlobVariant { Type = 65, Length = (uint)Marshal.SizeOf<ActivationParameters>(), Data = data };
                Guid iid = typeof(IAudioClient).GUID;
                Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync("VAD\\Process_Loopback", ref iid,
                    ref variant, callback, out operation));
                var native = await callback.Result.Task.ConfigureAwait(false);
                var capture = new ProcessLoopback(new AudioClient((IAudioClient)native));
                try
                {
                    token.ThrowIfCancellationRequested();
                    capture.client.Initialize(AudioClientShareMode.Shared,
                        AudioClientStreamFlags.Loopback | AudioClientStreamFlags.EventCallback | AudioClientStreamFlags.AutoConvertPcm,
                        0, 0, new WaveFormat(Rate, 16, Channels), Guid.Empty);
                    capture.reader = capture.client.AudioCaptureClient;
                    capture.client.SetEventHandle(capture.sampleReady.SafeWaitHandle.DangerousGetHandle());
                    capture.client.Start();
                    capture.started = true;
                    return capture;
                }
                catch { capture.Dispose(); throw; }
            }
            finally
            {
                if (operation != 0) Marshal.Release(operation);
                Marshal.FreeCoTaskMem(data);
            }
        }

        // An explicit field keeps the activated client alive throughout capture.
        readonly AudioClient client = client;

        public void WaitForSamples(CancellationToken token)
        {
            // Keep a timeout for device/session changes even if the stream goes silent.
            sampleReady.WaitOne(15);
            token.ThrowIfCancellationRequested();
        }

        public void Read(Spectrum spectrum)
        {
            if (reader == null) return;
            while (reader.GetNextPacketSize() > 0)
            {
                nint buffer = reader.GetBuffer(out int frames, out AudioClientBufferFlags flags);
                try
                {
                    int length = frames * Channels;
                    if (samples.Length < length) { samples = new float[length]; pcm = new short[length]; }
                    if ((flags & AudioClientBufferFlags.Silent) != 0) Array.Clear(samples, 0, length);
                    else
                    {
                        Marshal.Copy(buffer, pcm, 0, length);
                        for (int i = 0; i < length; i++) samples[i] = pcm[i] / 32768f;
                    }
                    spectrum.Push(samples, length, Channels, Rate);
                }
                finally { reader.ReleaseBuffer(frames); }
            }
        }

        public void Dispose()
        {
            if (started) { try { client.Stop(); } catch (COMException) { } }
            client.Dispose();
            sampleReady.Dispose();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct ActivationParameters { public int Type; public uint Process; public int Mode; }
        [StructLayout(LayoutKind.Sequential)]
        struct BlobVariant { public ushort Type; ushort Reserved1, Reserved2, Reserved3; public uint Length; public nint Data; }

        [ComImport, Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IActivationOperation
        {
            [PreserveSig] int GetActivateResult(out int result, [MarshalAs(UnmanagedType.IUnknown)] out object instance);
        }
        [ComVisible(true), Guid("41D949AB-9862-444A-80F6-C261334DA5EB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IActivationHandler
        {
            [PreserveSig] int ActivateCompleted(nint operation);
        }
        [ComVisible(true), Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IAgileObject { }

        [ComVisible(true), ClassInterface(ClassInterfaceType.None)]
        public sealed class Activation : IActivationHandler, IAgileObject
        {
            internal readonly TaskCompletionSource<object> Result = new(TaskCreationOptions.RunContinuationsAsynchronously);
            public int ActivateCompleted(nint operation)
            {
                object? wrapper = null;
                try
                {
                    wrapper = Marshal.GetObjectForIUnknown(operation);
                    Marshal.ThrowExceptionForHR(((IActivationOperation)wrapper).GetActivateResult(out int hr, out var instance));
                    Marshal.ThrowExceptionForHR(hr);
                    Result.TrySetResult(instance);
                }
                catch (Exception e) { Result.TrySetException(e); }
                finally { if (wrapper != null) Marshal.ReleaseComObject(wrapper); }
                return 0;
            }
        }
        [DllImport("Mmdevapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int ActivateAudioInterfaceAsync(string device, ref Guid iid, ref BlobVariant parameters,
            [MarshalAs(UnmanagedType.Interface)] IActivationHandler callback, out nint operation);
    }
}
#endif
