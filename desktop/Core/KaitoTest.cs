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

        var size = new Size(1024, 768);
        var document = new SceneDocument
        {
            Items = [SceneDocument.New("orb", size, new Settings()),
                new SceneItem { Kind = "mesh", X = 0, Y = 0, Width = 1, Height = 1 }]
        };
        document.Sanitize();
        Require(document.Items[0] is { Kind: "background", BackgroundMode: "mesh" } &&
            document.Items[0].Bounds(size) == new Rect(size), "Full-screen mesh migrates behind other elements");

        string path = Path.Combine(Path.GetTempPath(), $"wirepulse-texture-{Guid.NewGuid():N}.png");
        try
        {
            using var source = new SKBitmap(16, 16);
            source.Erase(new SKColor(225, 40, 100));
            using (var png = source.Encode(SKEncodedImageFormat.Png, 100))
            using (var file = File.Create(path))
                png.SaveTo(file);
            using var destination = new SKBitmap(128, 128);
            using var canvas = new SKCanvas(destination);
            using var texture = new OrbTexture();
            Require(texture.Draw(canvas, path, .5, 45, 64, 64) &&
                destination.GetPixel(64, 64).Red > 200 && destination.GetPixel(0, 0).Alpha == 0,
                "Image texture draws onto the curved orb silhouette");
        }
        finally { File.Delete(path); }
    }

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
        Console.WriteLine("PASS " + message);
    }
}
