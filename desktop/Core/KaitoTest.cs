using Avalonia;
using SkiaSharp;

namespace WirePulse;

internal static class KaitoTest
{
    internal static void Run()
    {
        using(var input=new MemoryStream(new byte[65]))
        using(var output=new MemoryStream()){
            bool rejected=false;
            try{BoundedCopy.Copy(input,output,64);}
            catch(InvalidDataException){rejected=true;}
            Require(rejected&&output.Length<=64,"Stream payload limits are enforced before writing");
        }
        if(OperatingSystem.IsWindows()){
            const string sample="wirepulse-cider-fixture";
            string encoded=WindowsCiderToken.Protect(sample);
            Require(encoded!=sample&&WindowsCiderToken.Unprotect(encoded)==sample,"Cider token DPAPI round trip");
        }
        var defaults = SceneDocument.CreateDefault();
        Require(defaults.Items.Select(item => item.Kind).SequenceEqual(
            new[] { "background", "spectrum", "card", "clock", "lyrics", "spectrum" })
            && defaults.Items[0].BackgroundMode == "desktop"
            && defaults.Items.All(item => item.Asset.Length == 0 && !item.Style.ContainsKey("backgroundimage")),
            "The shared default layout uses the system wallpaper and contains no local assets");

        var bounds = new PixelRect(0, 0, 1920, 1080);
        var work = new PixelRect(0, 0, 1920, 1040);
        var fullscreenWindow = new LinuxCoverage.Window(bounds, Fullscreen: true, Maximized: true, Work: work);
        var maximizedWindow = new LinuxCoverage.Window(work, Fullscreen: false, Maximized: true, Work: work);
        Require(LinuxCoverage.Reason(bounds, false, true, [fullscreenWindow]) == ""
            && LinuxCoverage.Reason(bounds, true, false, [fullscreenWindow]) == "pantalla completa"
            && LinuxCoverage.Reason(bounds, true, false, [maximizedWindow]) == ""
            && LinuxCoverage.Reason(bounds, false, true, [maximizedWindow]) == "ventana maximizada",
            "Linux fullscreen and maximized pause preferences are independent");

        foreach (int channel in new[] { 0, 1 })
        {
            var spectrum = new Spectrum();
            var pcm = new float[48_000];
            for (int sample = 0; sample < pcm.Length / 2; sample++)
                pcm[sample * 2 + channel] = (float)(.8 * Math.Sin(sample * Math.Tau * 1000 / 48_000));
            spectrum.Push(pcm, pcm.Length, 2, 48_000);
            var frame = spectrum.Snapshot();
            var stats=spectrum.Analysis;
            if(OperatingSystem.IsWindows())Require(stats.Mid>.99 && Math.Abs(stats.Centroid-1000)<15 && Math.Abs(stats.Rms-.4)<.005 && stats.Balance==channel*2-1,"Stereo RMS, balance, midrange and centroid");
            Require(frame.FftSize==8192&&frame.Low[0]==0&&Math.Abs(frame.High[^1]-24_000)<.001,
                "Spectrum keeps the beta 6 FFT size and full frequency range");
            var active = frame.SelectChannel(channel == 0 ? "left" : "right");
            var silent = frame.SelectChannel(channel == 0 ? "right" : "left");
            Require(active.Bands.Max() > .3 && frame.Bands.Max() > .3 && silent.Bands.Max() < .005,
                "Stereo selector isolates both channels");
        }

        Require(PlaybackTempo.Key("12A")=="C♯m · Camelot 12A" && PlaybackTempo.Key("8B")=="C · Camelot 8B" && PlaybackTempo.Key(null)=="" && PlaybackTempo.Key("13A")=="","Camelot validation");
        var sky=new SceneItem{Kind="background",BackgroundMode="neko"};
        sky.Style["bgspeed"]=15d;sky.Style["bgbase"]="#123456";
        sky.SelectBackground("aurora");
        Require(sky.Style["bgwave"]!.GetValue<double>()==1.35 && sky.Gradients["bgcolor"].Angle==171,"Aurora initial gradient and wave");
        Require(!sky.Style.ContainsKey("bgbase"),"Aurora does not inherit particle base");
        sky.Style["bgbase"]="#123abc";sky.Style["bgspeed"]=42d;sky.SelectBackground("mesh");
        Require(sky.Style["bgspeed"]!.GetValue<double>()==20 && !sky.Gradients.ContainsKey("bgcolor"),"Mesh starts with independent defaults");
        sky.Style["bgbase"]="#998877";sky.Style["bgcolor"]="#ABCDEF";
        sky.SelectBackground("neko");
        Require(sky.Style["bgbase"]!.GetValue<string>()=="#123456" && !sky.Style.ContainsKey("bgcolor"),"Independent Neko palette");
        Require(sky.Style["bgspeed"]!.GetValue<double>()==15,"Neko speed restored");
        sky.Style["bgcollision"]=true;sky.Style["bgreact"]=false;sky.Style["bgdensity"]=77d;
        sky.SelectBackground("stars");
        Require(sky.Style["bgreact"]!.GetValue<bool>() && !sky.Style["bgcollision"]!.GetValue<bool>(),"Stars defaults");
        sky.Style["bgdensity"]=29d;
        sky=System.Text.Json.JsonSerializer.Deserialize<SceneItem>(System.Text.Json.JsonSerializer.Serialize(sky))!;
        sky.SelectBackground("neko");
        Require(sky.Style["bgdensity"]!.GetValue<double>()==77 && sky.Style["bgcollision"]!.GetValue<bool>() && !sky.Style["bgreact"]!.GetValue<bool>(),"Neko controls after reload");
        sky.SelectBackground("stars");
        Require(sky.Style["bgdensity"]!.GetValue<double>()==29,"Stars density after reload");
        sky.SelectBackground("aurora");
        Require(sky.Gradients["bgcolor"].Animated && sky.Style["bgspeed"]!.GetValue<double>()==42 && sky.Style["bgbase"]!.GetValue<string>()=="#123abc","Aurora edits and base retained");
        sky.RestoreDials([]);
        Require(sky.Style["bgspeed"]!.GetValue<double>()==28,"Aurora defaults restored");
        if(OperatingSystem.IsWindows()){
            var ciderSong=new Track("Cider",Title:"Test",Playing:true){Bpm=120,CiderId="A"};
            var missing=ciderSong with {Bpm=0,Position=12,Rate=1.5};
            var library=ciderSong with {CiderId="i.foo",Isrc="USABC2600001"};
            Require(PlaybackTempo.Retain(library,missing with {CiderId="123",Isrc=library.Isrc}).Bpm==120 &&
                PlaybackTempo.Retain(library,missing with {Isrc="USABC2600002"}).Bpm==0,"Cider crossfade aliases and distinct recordings");
            var retained=PlaybackTempo.Retain(ciderSong,missing);
            Require(retained.Bpm==120 && retained.Position==12 && PlaybackTempo.FromCider(retained)==180,"Cider retains raw tempo with fresh playback");
            Require(PlaybackTempo.Retain(missing,ciderSong).Bpm==120 && PlaybackTempo.Retain(retained,ciderSong with {Bpm=127}).Bpm==127,"Late and revised Cider tempo");
            Require(PlaybackTempo.Retain(ciderSong,missing with {CiderId="B"}).Bpm==0 && PlaybackTempo.Retain(ciderSong,missing with {Provider="Spotify"}).Bpm==0,"Cider tempo isolated by song and source");
            Require(PlaybackTempo.FromCider(PlaybackTempo.Retain(ciderSong,missing with {Playing=false}))==0,"Retained tempo respects pause");
            var detector=new Spectrum{TempoTrack=()=>ciderSong,EstimateBpm=false};
            var samples=new float[800];
            double MeasurePulse(int frame){
                for(int i=0;i<800;i++)samples[i]=(float)((frame<15?0:frame==15?.95:.01)*Math.Sin((frame*800+i)*Math.Tau*120/48000));
                detector.Push(samples,samples.Length,1,48000);
                return detector.Snapshot().Beat;
            }
            detector.UseCiderBpm=true;
            detector.TempoPulses=true;
            double peak=0;
            for(int i=0;i<55;i++){double value=MeasurePulse(i);if(i>=43)peak=Math.Max(peak,value);}
            Require(peak>.95,"Cider pulse without local BPM estimation");
            detector.UseCiderBpm=false;
            Require(MeasurePulse(55)<.5,"Cider opt-out restores traditional pulse");
        }
        var separate=default(SpectrumFrame) with {HitPulse=.24,GridPulse=.86,GridBpm=160};
        Require(separate.MotionPulse(false)==.24 && separate.MotionPulse(true)==.86 &&
            (separate with {GridBpm=0}).MotionPulse(true)==.24 && (separate with {Age=1}).MotionPulse(true)==0,"Independent background signals");
        var mode=new SceneItem{Kind="background",BackgroundMode="neko"};
        mode.Style["bgbpm"]=true;
        mode.SelectBackground("stars");
        Require(mode.Style["bgbpm"]!.GetValue<bool>()==false,"Stars keep audio hits");
        mode.SelectBackground("neko");
        Require(mode.Style["bgbpm"]!.GetValue<bool>(),"Neko keeps tempo");
        var grid=new TempoGrid();
        var hit=new BeatFrame(.7,120,.8,1);
        Require(grid.Step(hit with {Count=0},1d/60,120,true)==0 && grid.Step(hit,1d/60,120,true)==1,"Tempo waits for onset");
        for(int i=1;i<30;i++)Require(grid.Step(hit,1d/60,120,true)<1,"No duplicate pulse");
        Require(grid.Step(hit,1d/60,120,true)>.99 && grid.Step(hit,1d/60,120,false)==0 && grid.Step(hit,1d/60,120,true)==0,"Tempo grid and silence");
        var bassDetector=new BeatTracker();
        var frequencies=Enumerable.Repeat(6000d,64).ToArray();frequencies[0]=80;
        var synthetic=new double[64];synthetic[34]=1;
        var treble=bassDetector.Feed(synthetic,frequencies,0,1/60d,false,true);
        synthetic[0]=1;
        var downbeat=bassDetector.Feed(synthetic,frequencies,.4,1/60d,false,true);
        Require(treble.Pulse==0&&downbeat.Pulse>0&&downbeat.Bpm==0,"Bass-only pulses ignore treble even when BPM estimation is disabled");

        var isolated=new Spectrum { EstimateBpm=false,BassPulses=true };
        Require(isolated.Snapshot().Bpm==0,"Disabling BPM clears published tempo");

        var onset = new SpectrumFrame(new double[64], new double[64], new double[64], 48000, 8192, 0, 1, .2, Beat:.8);
        Require(Math.Abs(onset.OnsetPulse() - .8 * Math.Exp(-.2 * 7)) < 1e-12 &&
            (onset with { Age = .8 }).OnsetPulse() == 0 &&
            (onset with { Beat = 0, Bpm = 120 }).OnsetPulse() == 0,
            "Stable onset envelope decays, expires and stays silent with BPM alone");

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
        var plain = new MediaService.LyricResult([new(0, 0, "Entire unsynchronized lyric", [])], false, false);
        Require(MediaService.DisplayLyrics(spotify, plain) is
            { Previous: "", Next: "", HasContext: false } display &&
            display.Current == L10n.Text("Estos lyrics no tienen seguimiento"),
            "Unsynchronized lyrics show a concise status instead of their full text");
        using var wrongDuration = new HttpClient(new LrclibFixture(
            """{"trackName":"Rock & Roll","artistName":"The Artist","duration":150,"plainLyrics":"Wrong version"}""",
            "fixture-app"));
        Require(MediaService.FetchLrclibLyrics(wrongDuration, "fixture-app", spotify, default)
            .GetAwaiter().GetResult().Lines.Length == 0, "LRCLIB rejects mismatched recordings");

        var gradient = new GradientSpec(true) { Stops = [new(1, "#0000ff"), new(.5, "#00ff00"), new(0, "#ff0000")] };
        gradient = gradient.Clean();
        var moving = gradient with { Animated = true, Speed = 2 };
        Require(moving.AngleAt(1) == 60 && (moving with { Reverse = true }).AngleAt(1) == -60
            && moving.AngleAt(6) == 0 && gradient.AngleAt(1) == 0,
            "Gradient speed and reverse use a continuous rotation; legacy gradients stay static");
        var linear = moving with { LinearMotion = true, Angle = 45 };
        Require(linear.AngleAt(.75) == 45 && linear.OffsetAt(.75) == .5
            && linear.OffsetAt(1.5) == 1 && linear.OffsetAt(2.25) == 1.5
            && (linear with { Reverse = true }).OffsetAt(.75) == 1.5
            && linear.OffsetAt(3) == 0,
            "Linear gradient advances in one direction and wraps every complete palette period");
        var reset = new SceneItem { X = .7, Asset = "image.gif", Opacity = .3, Rotation = 42,
            Gradients = new() { ["color"] = moving with { Angle = 80 } } };
        reset.RestoreDials([]);
        Require(reset.X == .7 && reset.Asset == "image.gif" && reset.Opacity == 1 && reset.Rotation == 0
            && reset.Gradients["color"] is { Animated: true, Speed: 1, Angle: 0 }
            && reset.Gradients["color"].Stops == moving.Stops,
            "Reset dials preserves the asset, position and gradient palette");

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

#if WINDOWS
        Require(WindowsMedia.NormalizeArtistAlbum("Apple Music", "Vaundy — replica", "") == ("Vaundy", "replica")
            && WindowsMedia.NormalizeArtistAlbum("Apple Music", "Artist — Duo", "Album") == ("Artist — Duo", "Album")
            && WindowsMedia.NormalizeArtistAlbum("Spotify", "Artist — Duo", "") == ("Artist — Duo", ""),
            "Windows Apple Music metadata separates the artist and album before lyrics lookup");
        var whole = new Track("Apple Music", Duration: 180, Position: 20, Playing: true);
        Require(whole.At(whole.SampledAt) == 20, "Whole seconds must not introduce a fixed lead");
#endif

        var size = new Size(1024, 768);
        var document = new SceneDocument
        {
            Items = [SceneDocument.New("orb", size, new Settings()),
                new SceneItem { Kind = "mesh", X = 0, Y = 0, Width = 1, Height = 1 }]
        };
        document.Sanitize();
        Require(document.Items[0] is { Kind: "background", BackgroundMode: "mesh" } &&
            document.Items[0].Bounds(size) == new Rect(size), "Full-screen mesh migrates behind other elements");

        document.Items.Insert(1, new SceneItem { Kind = "background", BackgroundMode = "cover" });
        document.Items.Insert(2, new SceneItem { Kind = "background", Visible = false });
        document.Sanitize();
        Require(document.Items.Count == 2 && document.Items[0].BackgroundMode == "cover",
            "Sanitizing a scene keeps only its top visible background and preserves other elements");

        var resetSettings = new Settings().Preview();
        resetSettings.Scene = document;
        resetSettings.FocusMusicAudio = true;
        resetSettings.CiderToken = "fixture";
        resetSettings.RenderProfile = "Ligero";
        resetSettings.ResetPreferences("Audio");
        Require(!resetSettings.FocusMusicAudio && resetSettings.CiderToken == "fixture"
            && resetSettings.RenderProfile == "Ligero" && ReferenceEquals(resetSettings.Scene, document),
            "Resetting Audio leaves other pages and the layout intact");
        resetSettings.ResetPreferences("Conexiones de terceros");
        resetSettings.ResetPreferences("Rendimiento");
        Require(resetSettings.CiderToken == "" && resetSettings.RenderProfile == "Automático"
            && ReferenceEquals(resetSettings.Scene, document),
            "Resetting settings preserves the scene");

        var oldBackdrop = new Settings().Preview();
        oldBackdrop.Values["backgroundimage"] = System.Text.Json.Nodes.JsonValue.Create("fixture.mp4");
        oldBackdrop.Values["dim"] = System.Text.Json.Nodes.JsonValue.Create(31d);
        var migrated = SceneDocument.Migrate(oldBackdrop, size);
        Require(migrated.Items.Count(i => i.IsBackground) == 1 && migrated.Items[0] is { Kind: "background", BackgroundMode: "media", Asset: "fixture.mp4", MediaDim: 31 }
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
