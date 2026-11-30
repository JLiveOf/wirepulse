using Avalonia;
using SkiaSharp;

namespace WirePulse;

internal static class KaitoTest
{
    internal static void Run()
    {
        foreach (int channel in new[] { 0, 1 })
        {
            var spectrum = new Spectrum();
            var pcm = new float[48_000];
            for (int sample = 0; sample < pcm.Length / 2; sample++)
                pcm[sample * 2 + channel] = (float)(.8 * Math.Sin(sample * Math.Tau * 1000 / 48_000));
            spectrum.Push(pcm, pcm.Length, 2, 48_000);
            var frame = spectrum.Snapshot();
            var active = frame.SelectChannel(channel == 0 ? "left" : "right");
            var silent = frame.SelectChannel(channel == 0 ? "right" : "left");
            Require(active.Bands.Max() > .3 && frame.Bands.Max() > .3 && silent.Bands.Max() < .005,
                "Stereo selector isolates both channels");
        }

        var pink=new Spectrum();
        var random=new Random(6429);
        var components=new double[14];
        var noise=new float[4800];
        var totals=new double[64];
        for(int block=0;block<70;block++){
            for(int i=0;i<noise.Length;i++){
                int index=block*noise.Length+i+1;
                int octave=Math.Min(components.Length-1,System.Numerics.BitOperations.TrailingZeroCount((uint)index));
                components[octave]=random.NextDouble()*2-1;
                noise[i]=(float)((components.Sum()+random.NextDouble()*2-1)*.04);
            }
            pink.Push(noise,noise.Length,1,48000);
            var bands=pink.Snapshot().Bands;
            if(block>=10)for(int i=0;i<bands.Length;i++)totals[i]+=bands[i]/60;
        }
        var regions=totals.Chunk(16).Select(part=>part.Average()).ToArray();
        Console.WriteLine("Pink noise heights "+string.Join(" ",regions.Select(x=>x.ToString("0.000",System.Globalization.CultureInfo.InvariantCulture))));
        Require(regions.Max()-regions.Min()<.08,"Pink-noise response is approximately flat between bass and treble");
        Require(Spectrum.VisualLevel(0,1,1/60d,.5)>.8&&Spectrum.VisualLevel(1,0,1/60d,.5)>.8,
            "Spectrum uses fast attack and slower decay");

        var bassDetector=new BeatTracker();
        var frequencies=Enumerable.Repeat(6000d,64).ToArray();frequencies[0]=80;
        var synthetic=new double[64];synthetic[34]=1;
        var treble=bassDetector.Feed(synthetic,frequencies,0,1/60d,false,true);
        synthetic[0]=1;
        var downbeat=bassDetector.Feed(synthetic,frequencies,.4,1/60d,false,true);
        Require(treble.Pulse==0&&downbeat.Pulse>0&&downbeat.Bpm==0,"Bass-only pulses ignore treble even when BPM estimation is disabled");

        var isolated=new Spectrum { EstimateBpm=false,BassPulses=true };
        Require(isolated.Snapshot().Bpm==0,"Disabling BPM clears published tempo");

        var pulseClock=new TempoPulse();
        var tempoFrame=pink.Snapshot() with{Age=0,Bpm=120,Beat=0};
        var idleTrack=new Track();
        var first=pulseClock.Read(idleTrack,tempoFrame,0);
        var offBeat=pulseClock.Read(idleTrack,tempoFrame with{Beat=1},.25);
        var nextBeat=pulseClock.Read(idleTrack,tempoFrame,.5);
        var noTempo=pulseClock.Read(idleTrack,tempoFrame with{Bpm=0,Beat=1},.75);
        Require(first.Pulse==1&&offBeat.Pulse<.1&&nextBeat.Pulse==1&&noTempo.Pulse==0,
            "Visual pulses follow BPM without triggering on audio onsets");

        var selectedAudio=tempoFrame with{Beat=.8,LeftBands=new double[64],RightBands=new double[64]};
        selectedAudio.RightBands![0]=.6;
        Require(MediaService.SoundPulse(selectedAudio,"both")==.8&&MediaService.SoundPulse(selectedAudio,"left")==0&&
            MediaService.SoundPulse(selectedAudio,"right")==.6&&MediaService.SoundPulse(selectedAudio with{Age=1},"both")==0,
            "Sound-based pulses respect stereo selection and stop on stale audio");
        Require(new SceneItem{Kind="orb"}.SupportsPulse&&!new SceneItem{Kind="clock"}.SupportsPulse,
            "Pulse mode is exposed only for objects that can react");

        var cider = new Track("Cider", "Fixture", Position: 9) { CiderId = "test" };
        var desktop = new Track("Cider", "Fixture", Position: 11, Playing: true);
        var selected = MediaService.ChooseTrack(cider, desktop);
        Require(selected is { CiderId: "test", Playing: true, Position: 11 },
            "Automatic selection retains Cider lyrics identity");
        var browser = new Track("YouTube Music", "Other track", Playing: true);
        Require(MediaService.ChooseTrack(cider, browser) == browser,
            "A playing browser takes priority over paused Cider");
        Require(!new SceneItem { Kind = "background", BackgroundMode = "cover" }.ShowsStyle("bgdensity") &&
            !new SceneItem { Kind = "orb", OrbMode = "image" }.ShowsStyle("wirecolor") &&
            !new SceneItem { Kind = "spectrum", SpectrumMode = "minimal" }.ShowsStyle("segmented"),
            "Inspector filters controls by element mode");

        var wordData = System.Text.Json.Nodes.JsonNode.Parse("""
            [{"text":"Vuelve","start":1,"end":1.5},{"text":"vuelve","start":1.5,"end":2},{"text":"hoy","start":2.1,"end":3}]
            """)!.AsArray();
        var words = MediaService.ParseWords("Vuelve, vuelve hoy", wordData);
        Require(words.SequenceEqual(new LyricWord[] { new(0, 6, 1, 1.5), new(8, 6, 1.5, 2), new(15, 3, 2.1, 3) }),
            "Word timings align to the actual line, including repeated words and punctuation");
        Require(!new SceneItem { Kind = "orb", OrbMode = "image" }.ShowsStyle("deformation") &&
            new SceneItem { Kind = "orb", OrbMode = "original" }.ShowsStyle("deformation"),
            "Only the original orb offers vertex deformation");

        Require(MediaService.Provider("308046B0AF4A39CB") == "Firefox" &&
            MediaService.Provider("308046B0AF4A39CB", "https://www.youtube.com/watch?v=fixture") == "YouTube" &&
            MediaService.Provider("ABCD0123ABCD4567") == "Audio del sistema",
            "Media cards identify Firefox and hide unknown opaque session identifiers");

        var spotify = new Track("Spotify", "Rock & Roll", "The Artist", Duration: 180, Position: 8);
        using var mock = new HttpClient(new LrclibFixture(
            """{"trackName":"Rock & Roll","artistName":"The Artist","duration":180,"syncedLyrics":"[00:02.10]First\n[00:07.00]Second\n[00:09.00]\n[00:12.00]Third"}"""));
        var song = MediaService.FetchLrclibLyrics(mock, "", spotify, default).GetAwaiter().GetResult();
        Require(song.Timed && MediaService.DisplayLyrics(spotify, song) is
            { Current: "Second", Previous: "First", Next: "Third", Credit: "LRCLIB" } &&
            MediaService.DisplayLyrics(spotify with { Position = 10 }, song).Gap,
            "Spotify matches LRCLIB synchronized lyrics without an API key");
        using var wrongDuration = new HttpClient(new LrclibFixture(
            """{"trackName":"Rock & Roll","artistName":"The Artist","duration":150,"plainLyrics":"Wrong version"}""",
            "fixture-app"));
        Require(MediaService.FetchLrclibLyrics(wrongDuration, "fixture-app", spotify, default)
            .GetAwaiter().GetResult().Lines.Length == 0, "LRCLIB rejects mismatched recordings");

        var gradient = new GradientSpec(true) { Stops = [new(1, "#0000ff"), new(.5, "#00ff00"), new(0, "#ff0000")] };
        gradient = gradient.Clean();
        using (var bitmap = new SKBitmap(101, 3))
        using (var canvas = new SKCanvas(bitmap))
        using (var shader = gradient.Shader(SKColors.White, 100, 3))
        using (var paint = new SKPaint { Shader = shader })
        {
            canvas.DrawPaint(paint);
            Require(bitmap.GetPixel(50, 1).Green > 245, "Gradient shader honors the middle stop");
        }
        Require(ClockText.Format(new DateTime(2026, 1, 1, 15, 5, 9), true,
            System.Globalization.CultureInfo.InvariantCulture, seconds: true) == "15:05:09", "Clock seconds are optional");

        var size = new Size(1024, 768);
        var document = new SceneDocument
        {
            Items = [SceneDocument.New("orb", size, new Settings()),
                new SceneItem { Kind = "mesh", X = 0, Y = 0, Width = 1, Height = 1 }]
        };
        document.Sanitize();
        Require(document.Items[0] is { Kind: "background", BackgroundMode: "mesh" } &&
            document.Items[0].Bounds(size) == new Rect(size), "Full-screen mesh migrates behind other elements");

        var oldBackdrop = new Settings().Preview();
        oldBackdrop.Values["backgroundimage"] = System.Text.Json.Nodes.JsonValue.Create("fixture.mp4");
        oldBackdrop.Values["dim"] = System.Text.Json.Nodes.JsonValue.Create(31d);
        var migrated = SceneDocument.Migrate(oldBackdrop, size);
        Require(migrated.Items[0] is { Kind: "background", BackgroundMode: "media", Asset: "fixture.mp4", MediaDim: 31 }
            && oldBackdrop.Text("backgroundimage") == "fixture.mp4",
            "Legacy photos and videos migrate behind the existing objects without editing live settings");

        string path = Path.Combine(Path.GetTempPath(), $"wirepulse-texture-{Guid.NewGuid():N}.png");
        try
        {
            using var source = new SKBitmap(16, 16);
            for (int y = 0; y < 16; y++)
            for (int x = 0; x < 16; x++)
                source.SetPixel(x, y, y < 8 ? (x < 8 ? SKColors.Red : SKColors.Green) : SKColors.Blue);
            using (var png = source.Encode(SKEncodedImageFormat.Png, 100))
            using (var file = File.Create(path))
                png.SaveTo(file);
            using var destination = new SKBitmap(128, 128);
            using var canvas = new SKCanvas(destination);
            using var texture = new OrbTexture();
            Require(texture.Draw(canvas, path, -Math.PI / 2, 45, 64, 64, .35) &&
                destination.GetPixel(51, 40).Red > 240 && destination.GetPixel(77, 40).Green > 110 &&
                destination.GetPixel(64, 82).Blue > 240 &&
                Math.Abs(destination.GetPixel(51, 40).Alpha - 89) <= 1 &&
                destination.GetPixel(0, 0).Alpha == 0,
                "Image texture is upright, unmirrored and composited at the selected opacity");
        }
        finally { File.Delete(path); }
    }

    sealed class LrclibFixture(string track, string? appId = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            var sentId = request.Headers.TryGetValues("Lrclib-App-Id", out var ids) ? ids.Single() : null;
            Require(uri.Scheme == "https" && uri.Host == "lrclib.net" && uri.Query.Contains("track_name=Rock%20%26%20Roll") &&
                request.Headers.UserAgent.ToString().StartsWith("WirePulse/") && sentId == appId &&
                !request.Headers.Contains("Lrclib-Api-Key"), "LRCLIB request identifies the desktop client");
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StringContent(uri.AbsolutePath == "/api/search" ? "[" + track + "]" : track)
            });
        }
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }
}
