using System.IO.MemoryMappedFiles;

namespace WirePulse.WindowsSettings;

sealed class SettingsMeterReader : IDisposable
{
    readonly MemoryMappedFile mapping;
    readonly MemoryMappedViewAccessor view;
    readonly float[] scratch = new float[64];
    long timestamp;
    public float[] Bands { get; } = new float[64];

    public SettingsMeterReader(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        mapping = MemoryMappedFile.CreateFromFile(file, null, 0, MemoryMappedFileAccess.Read,
            HandleInheritability.None, leaveOpen: true);
        view = mapping.CreateViewAccessor(0, 272, MemoryMappedFileAccess.Read);
    }

    public bool Read()
    {
        int sequence = view.ReadInt32(0);
        if ((sequence & 1) == 0)
        {
            Thread.MemoryBarrier();
            long stamp = view.ReadInt64(8);
            view.ReadArray(16, scratch, 0, scratch.Length);
            Thread.MemoryBarrier();
            if (sequence == view.ReadInt32(0))
            {
                timestamp = stamp;
                scratch.CopyTo(Bands, 0);
            }
        }
        return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - timestamp < 400;
    }

    public void Dispose()
    {
        view.Dispose();
        mapping.Dispose();
    }
}
