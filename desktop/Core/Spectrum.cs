using System.Diagnostics;
namespace WirePulse;

public readonly record struct SpectrumFrame(double[] Bands, double[] Low, double[] High, int SampleRate, int FftSize, double PeakHz, long Frames, double Age,double Beat=0,double Bpm=0,double BeatConfidence=0)
{
    internal double HitPulse {get;init;}
    internal double GridPulse {get;init;}
    internal double GridBpm {get;init;}
    internal double MotionPulse(bool useTempo) => Age<.8 ? (useTempo && GridBpm>0 ? GridPulse:HitPulse)*Math.Exp(-Age*7):0;
    internal bool FastAttack { get; init; }
    public double[]? LeftBands { get; init; }
    public double[]? RightBands { get; init; }
    internal double OnsetPulse(double maximumAge = .8) => Age < maximumAge ? Beat * Math.Exp(-Age * 7) : 0;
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
    internal event Action<double[]>? FramePublished;
    volatile bool estimateBpm=true;
    MusicAnalysis analysis;
    int analysisCountdown;
    internal MusicAnalysis Analysis { get { lock(sync) return analysis; } }
    public volatile bool BassPulses, TempoPulses, UseCiderBpm;
    internal Func<Track>? TempoTrack;
    readonly TempoGrid grid=new();
    readonly Centurion centurion=new();
    Track? previousTrack;
    double missingSong;
    bool tracking;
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
        if (rate == sampleRate) return; if (sampleRate < 8000 || sampleRate > 768000) throw new ArgumentOutOfRangeException(nameof(sampleRate)); rate = sampleRate;centurion.Reset();beat=new BeatTracker();grid.Reset(0); analysisCountdown=0; n = 8192; while (n < rate / 6d && n < 65536) n *= 2;
        left = new double[n]; right = new double[n]; window = new double[n]; re = new double[n]; im = new double[n]; power = new double[n / 2 + 1]; leftPower = new double[power.Length]; rightPower = new double[power.Length]; reverse = new int[n]; cos = new double[n / 2]; sin = new double[n / 2]; sum = 0; int bits = System.Numerics.BitOperations.Log2((uint)n);
        for (int i = 0; i < n; i++) { window[i] = .5 - .5 * Math.Cos(2 * Math.PI * i / n); sum += window[i]; int x = i, r = 0; for (int j = 0; j < bits; j++) { r = (r << 1) | (x & 1); x >>= 1; } reverse[i] = r; }
        for (int i = 0; i < n / 2; i++) { double angle = -2 * Math.PI * i / n; cos[i] = Math.Cos(angle); sin[i] = Math.Sin(angle); }
        cursor = hop = 0; starts = new int[64]; ends = new int[64]; ends[0] = 1; int boundary = 1;
        for (int b = 0; b < 63; b++) { int end = b == 62 ? n / 2 + 1 : Math.Max(boundary + 1, Math.Min(n / 2 + 1 - (62 - b), (int)Math.Round(Math.Pow(n / 2 + 1, (b + 1) / 63d)))); starts[b + 1] = boundary; ends[b + 1] = end; boundary = end; }
        low = new double[64]; high = new double[64]; for (int b = 0; b < 64; b++) { low[b] = b == 0 ? 0 : (starts[b] - .5) * rate / n; high[b] = Math.Min(rate / 2d, (ends[b] - .5) * rate / n); }
    }
    public void Push(float[] data, int samples, int channels, int sampleRate)
    {
        if(channels<1||samples<0||samples>data.Length)throw new ArgumentOutOfRangeException(nameof(samples));
        lock(input){
            Configure(sampleRate);int mask=n-1,hopSize=Math.Max(1,rate/60);
            for(int f=0;f<samples/channels;f++){
                float l=data[f*channels],r=channels>1?data[f*channels+1]:l;
                left[cursor]=float.IsFinite(l)?l:0;right[cursor]=float.IsFinite(r)?r:0;cursor=(cursor+1)&mask;
                if(++hop>=hopSize){hop=0;Analyze();}
            }
        }
    }
    void Analyze()
    {
        int mask = n - 1; for (int i = 0; i < n; i++) { int r = reverse[i], p = (cursor + i) & mask; re[r] = left[p] * window[i]; im[r] = right[p] * window[i]; }
        for (int len = 2; len <= n; len <<= 1) { int half = len / 2, stride = n / len; for (int i = 0; i < n; i += len) for (int j = 0; j < half; j++) { int a = i + j, b = a + half, k = j * stride; double wr = cos[k], wi = sin[k], tr = wr * re[b] - wi * im[b], ti = wr * im[b] + wi * re[b]; re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti; } }
        double edgeScale=1/sum,binScale=2/sum;
        int peak = 0; for (int k = 0; k <= n / 2; k++) { int mirror = (n - k) & mask; double lr = (re[k] + re[mirror]) * .5, li = (im[k] - im[mirror]) * .5, rr = (im[k] + im[mirror]) * .5, ri = (re[mirror] - re[k]) * .5, scale = k == 0 || k == n / 2 ? edgeScale : binScale; leftPower[k] = (lr * lr + li * li) * scale * scale; rightPower[k] = (rr * rr + ri * ri) * scale * scale; power[k] = (lr * lr + li * li + rr * rr + ri * ri) * scale * scale * .5; if (power[k] > power[peak]) peak = k; }
        var bands = new double[64];
        var leftBands = new double[64];
        var rightBands = new double[64];
        static double Band(double power, int bins) =>
            Math.Clamp((20 * Math.Log10(Math.Max(1e-7, Math.Sqrt(power / bins))) + 72) / 60, 0, 1);
        for (int b = 0; b < 64; b++)
        {
            double mixed = 0, l = 0, r = 0;
            for (int k = starts[b]; k < ends[b]; k++)
            {
                mixed += power[k];
                l += leftPower[k];
                r += rightPower[k];
            }
            int bins = ends[b] - starts[b];
            bands[b] = Band(mixed, bins);
            leftBands[b] = Band(l, bins);
            rightBands[b] = Band(r, bins);
        }
        if(OperatingSystem.IsWindows() && --analysisCountdown<=0){
            analysisCountdown=6;
            var metrics=MusicAnalysis.Measure(left,right,power,rate);
            lock(sync)analysis=metrics;
        }
        bool bassOnly=BassPulses;
        double energy=0;
        int first=bassOnly?starts[0]:0, end=bassOnly?Math.Min(power.Length,(int)(160d*n/rate)+1):power.Length;
        for(int k=first;k<end;k++)energy+=power[k];
        bool local=TempoPulses, useCider=UseCiderBpm, estimate=EstimateBpm;
        var song=(local || useCider || estimate)?TempoTrack?.Invoke():null;
        double dt=Math.Max(1,rate/60)/(double)rate;
        bool identified=song is {Title.Length:>0};
        missingSong=identified?0:missingSong+dt;
        if(identified && (previousTrack==null || previousTrack.Provider!=song!.Provider ||
            previousTrack.Title!=song.Title || previousTrack.Artist!=song.Artist ||
            (song.Provider=="Cider" && !PlaybackTempo.Same(previousTrack,song) &&
             (previousTrack.CiderId!=song.CiderId || previousTrack.Isrc!=song.Isrc))) ||
            !identified && previousTrack!=null && missingSong>6 || tracking!=estimate){
            grid.Reset(0);
            centurion.Reset();
            previousTrack=null;
        }
        tracking=estimate;
        if(identified)previousTrack=song;
        bool windows=OperatingSystem.IsWindows();
        var tempo=beat.Feed(bands,high,Math.Sqrt(energy),dt,estimate && !windows,bassOnly);
        if(windows && estimate){
            if(identified ? song!.Playing : previousTrack==null)centurion.Feed(bands,high,dt,identified);
            tempo=tempo with {Bpm=centurion.Bpm,Confidence=centurion.Confidence};
        }
        double ciderBpm=useCider && song!=null ? PlaybackTempo.FromCider(song):0;
        // Keep the silent clock in phase even when the visual switch is off.
        double bpm=ciderBpm>0 ? ciderBpm : tempo.Confidence>=.45 ? tempo.Bpm : 0;
        bool active=!identified || song!.Playing;
        double tick=grid.Step(tempo,dt,bpm,active && energy>=1e-8,active && ciderBpm==0 ? centurion.Phase : null);
        double hit=tempo.Pulse;
        if(local && bpm>0)tempo=tempo with {Pulse=tick};
        lock (sync) { last = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency; published = new(bands, low, high, rate, n, peak * (double)rate / n, ++frames, 0,tempo.Pulse,tempo.Bpm,tempo.Confidence) { HitPulse=hit,GridPulse=tick,GridBpm=bpm,LeftBands = leftBands, RightBands = rightBands }; }
        FramePublished?.Invoke(bands);
    }
    public SpectrumFrame Snapshot() { lock (sync) return published with { Bpm=EstimateBpm?published.Bpm:0, BeatConfidence=EstimateBpm?published.BeatConfidence:0, Age = Stopwatch.GetTimestamp() / (double)Stopwatch.Frequency - last }; }
}

// Unwindowed channel RMS and relative power from the existing linear FFT.
// Positive balance points right. The centroid is weighted by magnitude.
internal readonly record struct MusicAnalysis(double Rms,double Balance,double Bass,double Mid,double High,double Centroid)
{
    internal static MusicAnalysis Measure(double[] left,double[] right,double[] power,int rate)
    {
        double l=0,r=0,bass=0,mid=0,high=0,mass=0,moment=0;
        for(int i=0;i<left.Length;i++){l+=left[i]*left[i];r+=right[i]*right[i];}
        double rms=Math.Sqrt((l+r)/(2*left.Length));
        if(!double.IsFinite(rms)||rms<.0001)return default;
        double width=(double)rate/left.Length;
        for(int i=1;i<power.Length;i++){
            double hz=i*width;
            if(hz<20)continue;
            if(hz>20000)break;
            double p=power[i],mag=Math.Sqrt(p);
            if(hz<250)bass+=p;else if(hz<4000)mid+=p;else high+=p;
            mass+=mag;moment+=hz*mag;
        }
        double total=bass+mid+high;
        if(!(total>0)||!double.IsFinite(total))return default;
        return new(rms,(Math.Sqrt(r)-Math.Sqrt(l))/(Math.Sqrt(r)+Math.Sqrt(l)),bass/total,mid/total,high/total,moment/mass);
    }

    internal string Describe()
    {
        if(Rms==0)return L10n.Text("Silencio detectado");
        string side=Math.Abs(Balance)<.005 ? L10n.Text("Centro estéreo") :
            L10n.Text(Balance<0?"Canal izquierdo":"Canal derecho")+$" {Math.Abs(Balance):P0}";
        return $"RMS {20*Math.Log10(Rms):F1} dBFS · {L10n.Text("Balance estéreo")}   {side}\n"+
            $"{L10n.Text("Graves · medios · agudos")}   {Bass:P0} · {Mid:P0} · {High:P0}\n"+
            $"{L10n.Text("Centroide espectral")}   {Centroid:F0} Hz";
    }
}
