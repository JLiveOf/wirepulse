using System.Numerics;
using SkiaSharp;

namespace WirePulse;

internal sealed class OrbTexture : IDisposable
{
    const int Density = 24, Columns = Density * 2;
    readonly OrbMesh mesh = new(Density);
    readonly Vector3[] projected;
    readonly SKPoint[] points = new SKPoint[Columns * Density * 6];
    readonly SKPoint[] texture = new SKPoint[Columns * Density * 6];
    readonly SKPaint paint = new() { IsAntialias = true };
    SKBitmap? bitmap;
    SKShader? shader;
    string path = "";

    public OrbTexture() => projected = new Vector3[mesh.Vertices.Length];

    public bool Draw(SKCanvas canvas, string asset, ReadOnlySpan<double> bands, double angle,
        double time, double radius, double x, double y, double deformation, bool full, double opacity)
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
        mesh.Project(projected, bands, angle, time, radius, x, y, deformation, full);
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
        paint.Color = SKColors.White.WithAlpha((byte)(255 * opacity));
        canvas.DrawVertices(vertices, SKBlendMode.Modulate, paint);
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
            texture[count++] = new(u * bitmap.Width / (float)Columns, v * bitmap.Height / (float)Density);
        }
    }

    int Index(int row, int col) => row == 0 ? 0 : row == Density ? projected.Length - 1 :
        1 + (row - 1) * Columns + col % Columns;

    public void Dispose()
    {
        paint.Dispose();
        shader?.Dispose();
        bitmap?.Dispose();
    }
}
