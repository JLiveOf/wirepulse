using System.Diagnostics;
namespace WirePulse;

public sealed class RenderStatistics
{
    long requests, attempts, unavailable;
    public long Requests => Interlocked.Read(ref requests);
    public long Attempts => Interlocked.Read(ref attempts);
    public long Unavailable => Interlocked.Read(ref unavailable);
    internal void RecordRequest() => Interlocked.Increment(ref requests);
    internal void RecordAttempt() => Interlocked.Increment(ref attempts);
    internal void RecordUnavailable() => Interlocked.Increment(ref unavailable);

    long frames; double sampleStart = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency, lastFps, averageMs, lastFrame; long sampleFrames; readonly object gate = new();
    public long Frames => Interlocked.Read(ref frames);
    public double Fps { get { lock (gate) return Stopwatch.GetTimestamp()/(double)Stopwatch.Frequency-lastFrame>1.5?0:lastFps; } }
    public double DrawMs { get { lock (gate) return averageMs; } }
    public string Backend { get; internal set; } = "Esperando primer fotograma";
    // Optional CPU-side cadence only. A draw callback does not prove scan-out.
    readonly double[]? intervals = Environment.GetEnvironmentVariable("WIREPULSE_FRAME_DIAGNOSTICS")=="1" ? new double[512] : null;
    int intervalIndex,intervalCount;
    void Sample(double now){
        if(intervals==null||lastFrame==0)return;
        if(now-lastFrame>1.5){intervalCount=intervalIndex=0;return;}
        intervals[intervalIndex]=(now-lastFrame)*1000;
        intervalIndex=(intervalIndex+1)%intervals.Length;
        intervalCount=Math.Min(intervalCount+1,intervals.Length);
    }
    public object? IntervalReport(){
        if(intervals==null)return null;
        double[] samples;
        lock(gate){if(intervalCount==0)return null;samples=intervals[..intervalCount];}
        Array.Sort(samples);
        double At(double q)=>samples[(int)Math.Ceiling(q*samples.Length)-1];
        return new{count=samples.Length,p50=At(.50),p95=At(.95),p99=At(.99)};
    }
    public void Record(double milliseconds) { Interlocked.Increment(ref frames); lock (gate) { averageMs = averageMs == 0 ? milliseconds : averageMs * .95 + milliseconds * .05; double now = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; Sample(now);lastFrame=now; if (now - sampleStart >= 1) { lastFps = (Frames - sampleFrames) / (now - sampleStart); sampleFrames = Frames; sampleStart = now; } } }
}
