using Avalonia;
using Avalonia.Media.Imaging;
using System.Diagnostics;
using WirePulse;

static class LyricsRenderLab
{
    internal static void Run(bool legacy)
    {
        const int count=1800;
        var lines=Enumerable.Range(0,240).Select(i=>{
            var t=i*.151;
            return new MediaService.LyricLine(t,t+.151,$"One two three {i}",
                [new(0,3,t,t+.04),new(4,3,t+.045,t+.075),new(8,5,t+.09,t+.145)]);
        }).ToArray();
        var song=new MediaService.LyricResult(lines,true,false);
        var frames=Enumerable.Range(0,count).Select(i=>new Track(Duration:40,Position:i/60d)).ToArray();
        var view=new LyricsVisual();
        view.Configure(new SceneItem{Kind="lyrics"});
        var size=new Size(650,150);
        view.Measure(size);view.Arrange(new Rect(size));
        using var bitmap=new RenderTargetBitmap(new PixelSize(650,150));
        using var process=Process.GetCurrentProcess();
        var times=new double[count];
        for(int pass=0;pass<4;pass++)
        {
            LyricsDisplay row=default;
            double sample=-1;
            var cpu=process.TotalProcessorTime;
            long bytes=GC.GetAllocatedBytesForCurrentThread();
            for(int i=0;i<count;i++)
            {
                var start=Stopwatch.GetTimestamp();
                var frame=frames[i];double t=frame.Position;
                if(!legacy || t-sample>=.075) {row=MediaService.DisplayLyrics(frame,song) with {Playing=true};sample=t;}
                view.Advance(row,t,1d/60,false);
                bitmap.Render(view);
                times[i]=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            var allocated=(GC.GetAllocatedBytesForCurrentThread()-bytes)/(double)count;
            var used=(process.TotalProcessorTime-cpu).TotalMilliseconds;
            if(pass==3 && !legacy)
            {
                var bins=Enumerable.Range(0,count).GroupBy(i=>(int)(1000*(frames[i].Position%.151)/17));
                foreach(var bin in bins.OrderBy(b=>b.Key))
                    Console.WriteLine($"phase_ms={bin.Key*17} mean_ms={bin.Average(i=>times[i]):F3}");
            }
            Array.Sort(times);process.Refresh();
            Console.WriteLine($"pass={pass} ns_mean={times.Average()*1e6:F0} ms_p95={times[1709]:F3} ms_p99={times[1781]:F3} cpu_ms={used:F1} B/frame={allocated:F0} rss={process.WorkingSet64} over_budget={times.Count(t=>t>1000d/60)}");
        }
    }
}
