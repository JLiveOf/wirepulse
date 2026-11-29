#if WINDOWS
using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NAudio.Wave;

namespace WirePulse;

public sealed partial class AudioCapture
{
    async Task RunFocused()
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 20348))
        {
            Status = "La escucha por aplicación requiere Windows 11 o una versión compatible de Windows.";
            return;
        }

        using var devices = new MMDeviceEnumerator();
        ProcessLoopback? loopback = null;
        int selected = 0, activeRate = 0;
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
                        var candidates = new List<(int Pid, string Name, int Priority, string Endpoint)>();
                        var endpoints = devices.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
                        foreach (var endpoint in endpoints)
                        {
                            using (endpoint)
                            {
                                var sessions = endpoint.AudioSessionManager.Sessions;
                                for (int i = 0; i < sessions.Count; i++)
                                {
                                    using var session = sessions[i];
                                    if (session.State != AudioSessionState.AudioSessionStateActive || session.GetProcessID == 0) continue;
                                    try
                                    {
                                        using var app = Process.GetProcessById((int)session.GetProcessID);
                                        string name = MusicApp(app.ProcessName);
                                        if (name.Length > 0) candidates.Add((app.Id, name, Preference(name), endpoint.ID));
                                    }
                                    catch (ArgumentException) { }
                                }
                            }
                        }

                        var next = candidates.OrderByDescending(x => x.Priority)
                            .ThenByDescending(x => x.Pid == selected).FirstOrDefault();
                        int rate = 0;
                        if (next.Pid != 0)
                        {
                            using var endpoint = devices.GetDevice(next.Endpoint);
                            using var endpointClient = endpoint.AudioClient;
                            rate = endpointClient.MixFormat.SampleRate;
                        }
                        if (selected != next.Pid || rate != activeRate || (next.Pid != 0 && loopback == null))
                        {
                            loopback?.Dispose(); loopback = null;
                            spectrum.Reset();
                            selected = next.Pid; activeRate = rate;
                            if (selected != 0) loopback = await ProcessLoopback.Open(selected, rate, stop.Token);
                        }
                        Status = loopback == null ? "Esperando audio de una app de música" : $"Escuchando {next.Name}";
                    }
                    loopback?.Read(spectrum);
                    await Task.Delay(loopback == null ? 150 : 10, stop.Token);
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

    public sealed class ProcessLoopback(AudioClient client, int rate) : IDisposable
    {
        const int Channels = 2;
        float[] samples = [];
        AudioCaptureClient? reader;
        bool started;

        public static async Task<ProcessLoopback> Open(int process, int rate, CancellationToken token)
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
                var capture = new ProcessLoopback(new AudioClient((IAudioClient)native), rate);
                try
                {
                    token.ThrowIfCancellationRequested();
                    capture.client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback | AudioClientStreamFlags.AutoConvertPcm | AudioClientStreamFlags.SrcDefaultQuality,
                        500_000, 0, WaveFormat.CreateIeeeFloatWaveFormat(rate, Channels), Guid.Empty);
                    capture.reader = capture.client.AudioCaptureClient;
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

        public void Read(Spectrum spectrum)
        {
            if (reader == null) return;
            while (reader.GetNextPacketSize() > 0)
            {
                nint buffer = reader.GetBuffer(out int frames, out AudioClientBufferFlags flags);
                try
                {
                    int length = frames * Channels;
                    if (samples.Length < length) samples = new float[length];
                    if ((flags & AudioClientBufferFlags.Silent) != 0) Array.Clear(samples, 0, length);
                    else Marshal.Copy(buffer, samples, 0, length);
                    spectrum.Push(samples, length, Channels, rate);
                }
                finally { reader.ReleaseBuffer(frames); }
            }
        }

        public void Dispose()
        {
            if (started) { try { client.Stop(); } catch (COMException) { } }
            client.Dispose();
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
