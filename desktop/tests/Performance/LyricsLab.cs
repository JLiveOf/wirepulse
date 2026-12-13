using System.Diagnostics;
using System.Text.Json;
using WirePulse;

static class LyricsLab
{
    internal static void Run(bool legacy)
    {
        if(!legacy) { Discontinuities(); LateResponse(); }
        foreach (var period in new[]{3.0,.301,.151,.047})
        {
            var lines=Enumerable.Range(0,240).Select(i=>{
                double t=.007+i*period;
                return new MediaService.LyricLine(t,t+period,"a b",
                    [new(0,1,t,t+.012),new(2,1,t+.021,t+.039)]);
            }).ToArray();
            var song=new MediaService.LyricResult(lines,true,false);
            var errors=new List<double>();
            var words=new List<double>();
            var frames=Enumerable.Range(0,(int)Math.Ceiling(60*period*240)+4)
                .Select(i=>new Track(Duration:240*period+.007,Position:i/60d)).ToArray();
            long wrong=0,missed=0;
            int last=-1,word=-1;
            double sample=-1;
            LyricsDisplay row=default;
            foreach(var frame in frames)
            {
                double t=frame.Position;
                if(!legacy || t-sample>=.075){row=MediaService.DisplayLyrics(frame,song);sample=t;}
                int expected=Array.FindLastIndex(lines,l=>l.Start<=t);
                if(row.LineId!=expected) wrong++;
                if(row.LineId<0)continue;
                if(last!=row.LineId)
                {
                    missed+=row.LineId-last-1;last=row.LineId;
                    errors.Add(1000*(t-lines[last].Start));
                }
                foreach(var w in row.Words ?? [])
                {
                    int id=last*2+w.Offset/2;
                    if(id<=word || t<w.Start)continue;
                    word=id; words.Add(1000*(t-w.Start));
                }
            }
            Console.WriteLine(JsonSerializer.Serialize(new{period,wrong,missed,line=Stats(errors),word=Stats(words)}));
            if(!legacy && (wrong!=0 || missed!=0 || errors.Max()>=1000d/60+.000001 ||
                words.Count!=480 || words.Max()>=1000d/60+.000001))throw new Exception("Stale lyric frame");
            if(period!=.151)continue;
            for(int trial=0;trial<4;trial++)
            {
                var process=Process.GetCurrentProcess();
                var cpu=process.TotalProcessorTime;
                var start=Stopwatch.GetTimestamp();
                long bytes=GC.GetAllocatedBytesForCurrentThread();
                int count=0,sum=0;
                for(int rep=0;rep<100;rep++){
                    sample=-1;
                    foreach(var frame in frames){
                        var t=frame.Position;
                        if(!legacy || t-sample>=.075){row=MediaService.DisplayLyrics(frame,song);sample=t;}
                        sum+=row.LineId;count++;
                    }
                }
                var perFrame=(GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)count;
                var ns=Stopwatch.GetElapsedTime(start).TotalNanoseconds/count;
                Console.WriteLine($"frames={count} checksum={sum} ns/frame={ns:F1} B/frame={perFrame:F1} cpu_ms={(process.TotalProcessorTime-cpu).TotalMilliseconds:F1} rss={process.WorkingSet64}");
                process.Dispose();
            }
        }
    }

    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception(label);
    }

    sealed class FakeLyrics : HttpMessageHandler
    {
        public readonly TaskCompletionSource<HttpResponseMessage> First = new();
        public readonly TaskCompletionSource<HttpResponseMessage> Second = new();
        public int Count;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage message,CancellationToken cancel)
            => ++Count switch { 1=>First.Task, 2=>Second.Task, _=>throw new Exception("extra request") };
        public static HttpResponseMessage Reply(string title)=>new(System.Net.HttpStatusCode.OK)
        {
            Content=new StringContent(JsonSerializer.Serialize(new{trackName=title,artistName="Test",
                duration=120,syncedLyrics="[offset:+200]\n[00:01,25]a\n[00:02.00]b\n[00:02.00]c\n[00:03.00]\n[00:05.00]"+title}))
        };
    }

    static void LateResponse()
    {
        using var fake=new FakeLyrics();
        using var client=new HttpClient(fake);
        var media=new MediaService(new Settings("lyrics-lab-"+Guid.NewGuid()).Preview()){LyricsClient=client};
        var a=new Track("Spotify","First","Test",Duration:120);
        var b=a with {Title="Second",Provider="Apple Music"};
        media.Lyrics(a,0,0);
        media.Lyrics(b,1,1);
        Check(fake.Count==2,"track change did not replace request");
        fake.Second.SetResult(FakeLyrics.Reply(b.Title));
        Check(SpinWait.SpinUntil(()=>media.Lyrics(b,7,1.01).Current=="Second",2000),"late result not visible");
        fake.First.SetResult(FakeLyrics.Reply(a.Title));
        Check(media.Lyrics(b,7,2).Current=="Second","stale response");
        Check(media.Lyrics(b,1.45,3).Current=="a" && media.Lyrics(b,2.2,4).Current=="c" &&
              media.Lyrics(b,4,5).Gap && media.Lyrics(b,0,6).Gap,"LRC offset/seek");
        Console.WriteLine("PASS late provider replies and LRC offsets");
    }

    static void Discontinuities()
    {
        var t=new Track("Cider",Duration:120,Position:7,Playing:true){SampledAt=0,Rate=1.5};
        Check(t.At(2*Stopwatch.Frequency)==10 && (t with {Playing=false}).At(2*Stopwatch.Frequency)==7,"rate/pause");
        var data=new MediaService.LyricResult([
            new(1,1.15,"a",[new(0,1,1,1.012)]),new(1.15,1.25,"b",[]),
            new(3,4,"c",[]),new(3,4,"d",[new(0,1,3,4)]),new(20,21,"e",[])],true,false);
        Check(!MediaService.DisplayLyrics(t with {HasPlaybackPosition=false},data,3).HasContext,"no position");
        Check(MediaService.DisplayLyrics(t,data with {Instrumental=true},3).Hideable,"instrumental");
        Check(!MediaService.DisplayLyrics(t,data with {Timed=false},3).HasContext,"unsynced");
        double[] clock=[0,1,1.006,1.15,1.25,2.9,3,3.75,3.75,20.5,1.01,0,20,90];
        string[] wanted=["","a","a","b","","","d","d","d","e","a","","e",""];
        for(int i=0;i<clock.Length;i++)
        {
            var row=MediaService.DisplayLyrics(t,data,clock[i]);
            Check(row.Current==wanted[i],"seek/gap/late");
            if(i==2 || i==7) Check(Math.Abs(row.Words![0].Progress(clock[i])-(i==2?.5:.75))<1e-8,"word");
        }
        Check(LyricsVisual.Phase(1,1,1.047)==1 && LyricsVisual.Phase(1.061,1,1.151)==1,"short cue");
        Check(LyricsVisual.Phase(1.42,1,4)>.99999,"normal cue");
        Console.WriteLine("PASS seek, gaps, rate, pause, restart, duplicate timestamps, unavailable position and resumed words");
    }

    static object Stats(List<double> values)
    {
        double drift=values[^1]-values[0];
        values.Sort();
        double Q(double p)=>values[(int)Math.Ceiling(p*values.Count)-1];
        return new{count=values.Count,mean=values.Average(),p50=Q(.5),p95=Q(.95),p99=Q(.99),max=Q(1),drift};
    }
}
