namespace WirePulse;

internal static class BoundedCopy
{
    internal static long Copy(Stream input, Stream output, long limit)
    {
        byte[] buffer = new byte[65536];
        long total = 0;
        int count;
        while ((count = input.Read(buffer)) != 0)
        {
            if (count > limit - total) throw new InvalidDataException("El archivo supera el límite de tamaño.");
            output.Write(buffer, 0, count);
            total += count;
        }
        return total;
    }

    internal static async Task CopyAsync(Stream input, Stream output, long limit, CancellationToken cancellation)
    {
        byte[] buffer = new byte[65536];
        long total = 0;
        int count;
        while ((count = await input.ReadAsync(buffer, cancellation)) != 0)
        {
            if (count > limit - total) throw new InvalidDataException("El archivo supera el límite de tamaño.");
            await output.WriteAsync(buffer.AsMemory(0, count), cancellation);
            total += count;
        }
    }
}
