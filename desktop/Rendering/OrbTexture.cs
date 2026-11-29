using System.Numerics;
using SkiaSharp;

namespace WirePulse;

internal sealed class OrbTexture : IDisposable
{
    const int Density = 24, Columns = Density * 2;
    static readonly double[] StillBands = new double[64];
    readonly OrbMesh mesh = new(Density);
    readonly Vector3[] projected;
    readonly SKPoint[] points = new SKPoint[Columns * Density * 6];
    readonly SKPoint[] texture = new SKPoint[Columns * Density * 6];
    readonly SKPaint alpha = new();
    readonly SKPaint paint = new() { IsAntialias = true };
    SKBitmap? bitmap;
    SKShader? shader;
    string path = "";

    public OrbTexture() => projected = new Vector3[mesh.Vertices.Length];

    public bool Draw(SKCanvas canvas, string asset, double angle, double radius, double x, double y, double opacity = 1)
    {
        if (path != asset)
        {
            path = asset;
            paint.Shader = null;
            shader?.Dispose();
            bitmap?.Dispose();
            try { bitmap = SKBitmap.Decode(asset); }
            catch (Exception) { bitmap = null; }
            shader = bitmap?.ToShader(SKShaderTileMode.Clamp, SKShaderTileMode.Clamp,
                new SKSamplingOptions(SKFilterMode.Linear));
            paint.Shader = shader;
        }

        if (bitmap == null || radius < 1) return false;
        mesh.Project(projected, StillBands, angle, 0, radius, x, y, 0, full: true);
        int count = 0;
        for (int row = 0; row < Density; row++)
        for (int col = 0; col < Columns; col++)
        {
            int a = Index(row, col), b = Index(row, col + 1);
            int c = Index(row + 1, col), d = Index(row + 1, col + 1);
            if (row != 0) Add(a, b, c, col, row, col + 1, row, col, row + 1);
            if (row != Density - 1) Add(b, d, c, col + 1, row, col + 1, row + 1, col, row + 1);
        }
        if (count == 0) return true;
        using var vertices = SKVertices.CreateCopy(SKVertexMode.Triangles, points[..count], texture[..count], null);
        paint.Color = SKColors.White;
        if (opacity < 1)
        {
            alpha.Color = SKColors.White.WithAlpha((byte)Math.Round(Math.Clamp(opacity, 0, 1) * 255));
            canvas.SaveLayer(alpha);
        }
        canvas.DrawVertices(vertices, SKBlendMode.Modulate, paint);
        if (opacity < 1) canvas.Restore();
        return true;

        void Add(int ia, int ib, int ic, int ua, int va, int ub, int vb, int uc, int vc)
        {
            var a = projected[ia];
            var b = projected[ib];
            var c = projected[ic];
            if (a.Z + b.Z + c.Z <= 0 ||
                (b.X-a.X)*(c.Y-a.Y)-(b.Y-a.Y)*(c.X-a.X) <= 0) return;
            Push(a, ua, va);
            Push(b, ub, vb);
            Push(c, uc, vc);
        }
        void Push(Vector3 point, int u, int v)
        {
            points[count] = new(point.X, point.Y);
            texture[count++] = new((Columns - u) * bitmap.Width / (float)Columns, (Density - v) * bitmap.Height / (float)Density);
        }
    }

    int Index(int row, int col) => row == 0 ? 0 : row == Density ? projected.Length - 1 :
        1 + (row - 1) * Columns + col % Columns;

    public void Dispose()
    {
        paint.Dispose();
        alpha.Dispose();
        shader?.Dispose();
        bitmap?.Dispose();
    }
}
