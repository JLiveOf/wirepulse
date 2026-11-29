using System.Diagnostics;
namespace WirePulse;

public readonly record struct SpectrumFrame(double[] Bands, double[] Low, double[] High, int SampleRate, int FftSize, double PeakHz, long Frames, double Age,double Beat=0,double Bpm=0,double BeatConfidence=0)
{
    public double[]? LeftBands { get; init; }
    public double[]? RightBands { get; init; }
    public SpectrumFrame SelectChannel(string channel) => channel switch
    {
        "left" when LeftBands != null => this with { Bands = LeftBands, Beat = 0 },
        "right" when RightBands != null => this with { Bands = RightBands, Beat = 0 },
        _ => this
    };
}

/// One complex FFT packs two real channels; reconstruction preserves stereo power, including antiphase.
public sealed class Spectrum
{
    internal const double MinFrequency=20, MaxFrequency=16000, MinDb=-70, MaxDb=0, TiltStrength=2.1;
    internal const double AttackFactor=.85, DecayFactor=.85;
    internal static double VisualLevel(double previous,double target,double seconds,double smoothing)
    {
        double frames=seconds*60;
        if(target>previous)return target+(previous-target)*Math.Pow(1-AttackFactor,frames);
        double retained=previous*Math.Pow(Math.Pow(DecayFactor,.5+1-smoothing),frames);
        return Math.Max(target,retained);
    }
    volatile bool estimateBpm=true;
    public volatile bool BassPulses;
    public bool EstimateBpm { get=>estimateBpm; set=>estimateBpm=value; }
    readonly object input = new();
    public void Reset()
    {
        lock(input)
        {
            rate=0;
            lock(sync){last=0;published=new(new double[64],new double[64],new double[64],0,0,0,frames,999);}
        }
    }

    readonly object sync = new();BeatTracker beat=new(); int n, rate, cursor, hop; double[] left = [], right = [], window = [], re = [], im = [], power = [], leftPower = [], rightPower = [], cos = [], sin = [], low = [], high = []; int[] reverse = [], starts = [], ends = []; double sum, last; long frames;
    SpectrumFrame published = new(new double[64], new double[64], new double[64], 0, 0, 0, 0, 999);
    public void Configure(int sampleRate)
    {
        if (rate == sampleRate) return; if (sampleRate < 8000 || sampleRate > 768000) throw new ArgumentOutOfRangeException(nameof(sampleRate)); rate = sampleRate;beat=new BeatTracker(); n = 4096; while (n < rate / 12d && n < 65536) n *= 2;
        left = new double[n]; right = new double[n]; window = new double[n]; re = new double[n]; im = new double[n]; power = new double[n / 2 + 1]; leftPower = new double[power.Length]; rightPower = new double[power.Length]; reverse = new int[n]; cos = new double[n / 2]; sin = new double[n / 2]; sum = 0; int bits = System.Numerics.BitOperations.Log2((uint)n);
        for (int i = 0; i < n; i++) { window[i] = .5 - .5 * Math.Cos(2 * Math.PI * i / n); sum += window[i]; int x = i, r = 0; for (int j = 0; j < bits; j++) { r = (r << 1) | (x & 1); x >>= 1; } reverse[i] = r; }
        for (int i = 0; i < n / 2; i++) { double angle = -2 * Math.PI * i / n; cos[i] = Math.Cos(angle); sin[i] = Math.Sin(angle); }
        cursor=hop=0;starts=new int[64];ends=new int[64];low=new double[64];high=new double[64];
        double max=Math.Min(MaxFrequency,rate/2d), ratio=max/MinFrequency;
        int first=Math.Max(1,(int)Math.Ceiling(MinFrequency*n/rate)),lastBin=(int)Math.Floor(max*n/rate);
        for(int b=0;b<64;b++){
            low[b]=MinFrequency*Math.Pow(ratio,b/64d);
            high[b]=MinFrequency*Math.Pow(ratio,(b+1)/64d);
            starts[b]=Math.Clamp((int)Math.Round(low[b]*n/rate),first,lastBin);
            ends[b]=Math.Clamp((int)Math.Round(high[b]*n/rate)+1,starts[b]+1,lastBin+1);
        }
    }
    public void Push(float[] data, int samples, int channels, int sampleRate)
    {
        if(channels<1||samples<0||samples>data.Length)throw new ArgumentOutOfRangeException(nameof(samples));
        lock(input){
            Configure(sampleRate);int mask=n-1;
            for(int f=0;f<samples/channels;f++){
                float l=data[f*channels],r=channels>1?data[f*channels+1]:l;
                left[cursor]=float.IsFinite(l)?l:0;right[cursor]=float.IsFinite(r)?r:0;cursor=(cursor+1)&mask;
                if(++hop>=Math.Max(1,rate/60)){hop=0;Analyze();}
            }
        }
    }
    void Analyze()
    {
        int mask = n - 1; for (int i = 0; i < n; i++) { int r = reverse[i], p = (cursor + i) & mask; re[r] = left[p] * window[i]; im[r] = right[p] * window[i]; }
        for (int len = 2; len <= n; len <<= 1) { int half = len / 2, stride = n / len; for (int i = 0; i < n; i += len) for (int j = 0; j < half; j++) { int a = i + j, b = a + half, k = j * stride; double wr = cos[k], wi = sin[k], tr = wr * re[b] - wi * im[b], ti = wr * im[b] + wi * re[b]; re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti; } }
        int peak = 0; for (int k = 0; k <= n / 2; k++) { int mirror = (n - k) & mask; double lr = (re[k] + re[mirror]) * .5, li = (im[k] - im[mirror]) * .5, rr = (im[k] + im[mirror]) * .5, ri = (re[mirror] - re[k]) * .5, scale = (k == 0 || k == n / 2 ? 1 : 2) / sum; leftPower[k] = (lr * lr + li * li) * scale * scale; rightPower[k] = (rr * rr + ri * ri) * scale * scale; power[k] = (lr * lr + li * li + rr * rr + ri * ri) * scale * scale * .5; if (power[k] > power[peak]) peak = k; }
        var bands = new double[64];
        var leftBands = new double[64];
        var rightBands = new double[64];
        static double Band(double power,double tilt) =>
            Math.Clamp((10*Math.Log10(Math.Max(1e-12,power))+tilt-MinDb)/(MaxDb-MinDb),0,1);
        for(int b=0;b<64;b++){
            double mixed=0,l=0,r=0;
            for(int k=starts[b];k<ends[b];k++){
                mixed=Math.Max(mixed,power[k]);l=Math.Max(l,leftPower[k]);r=Math.Max(r,rightPower[k]);
            }
            // Apply the compensation in dB so quiet treble is visible without pinning it to full height.
            double tilt=TiltStrength*Math.Log2(Math.Sqrt(low[b]*high[b])/500);
            bands[b]=Band(mixed,tilt);leftBands[b]=Band(l,tilt);rightBands[b]=Band(r,tilt);
        }
        bool bassOnly=BassPulses;
        double energy=0;
        int first=bassOnly?starts[0]:0, end=bassOnly?Math.Min(power.Length,(int)(160d*n/rate)+1):power.Length;
        for(int k=first;k<end;k++)energy+=power[k];
        var tempo=beat.Feed(bands,high,Math.Sqrt(energy),Math.Max(1,rate/60)/(double)rate,EstimateBpm,bassOnly);
        lock (sync) { last = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; published = new(bands, low, high, rate, n, peak * (double)rate / n, ++frames, 0,tempo.Pulse,tempo.Bpm,tempo.Confidence) { LeftBands = leftBands, RightBands = rightBands }; }
    }
    public SpectrumFrame Snapshot() { lock (sync) return published with { Bpm=EstimateBpm?published.Bpm:0, BeatConfidence=EstimateBpm?published.BeatConfidence:0, Age = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency - last }; }
}
