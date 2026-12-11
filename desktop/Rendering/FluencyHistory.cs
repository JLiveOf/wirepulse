namespace WirePulse;

/// Samples the slowest continuously drawn display, normalized only for targets below 60 FPS.
internal sealed class FluencyHistory
{
    readonly Queue<double> samples = new();
    int? rating;
    public bool Variable { get; private set; }

    public int? Sample(double? fpsEquivalent)
    {
        if (fpsEquivalent is null)
        {
            samples.Clear();
            rating = null;
            Variable = false;
            return null;
        }
        samples.Enqueue(fpsEquivalent.Value);
        if (samples.Count > 5) samples.Dequeue();
        if (samples.Count < 3) return null;
        var ordered = samples.Order().ToArray();
        // Lower quartile: repeated dips count, a single low sample does not.
        double floor = ordered[1];
        Variable = ordered[^1] - ordered[0] >= Math.Max(8, ordered[ordered.Length / 2] * .18);
        int Classify(double fps) => fps >= 60 ? 4 : fps >= 45 ? 3 : fps >= 30 ? 2 : fps >= 20 ? 1 : 0;
        int next = Classify(floor);
        if (rating is int previous && previous != next)
        {
            double threshold = previous switch { 4 => 60, 3 => 45, 2 => 30, 1 => 20, _ => 0 };
            // Use a lower exit threshold so noise at a boundary does not change the emoji.
            if (next < previous && floor >= threshold - 2 && floor > 0) next = previous;
        }
        return rating = next;
    }
}
