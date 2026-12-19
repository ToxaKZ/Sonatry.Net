using System.Security.Cryptography;
using System.Text;
using Sonatry.Data.Net;

namespace Sonatry.Storage.Sqlite;

internal sealed class NativeArchiveAudio(DataStore store, string directory)
{
    public IReadOnlyList<RetainedAudio> Get(Guid sessionId)
    {
        var result = new List<RetainedAudio>();
        foreach (var info in store.ListAudio(sessionId).EnumerateArray())
        {
            var trackId = info.GetProperty("trackId").GetString()!;
            var frames = info.GetProperty("frameCount").GetUInt64();
            if (frames == 0) continue;
            var bytes = info.GetProperty("byteLength").GetUInt64();
            if (bytes > uint.MaxValue - 36) throw new SonatryException("audio_export_too_large", "WAV download exceeds the RIFF size limit.");
            var hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(trackId)));
            var folder = Path.Combine(directory, sessionId.ToString());
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, hash + "-" + frames + ".wav");
            if (!File.Exists(path))
            {
                var temporary = path + "." + Guid.NewGuid() + ".tmp";
                try
                {
                    var channels = info.GetProperty("channels").GetInt32();
                    var rate = info.GetProperty("sampleRate").GetInt32();
                    using (var output = new BinaryWriter(File.Create(temporary), Encoding.ASCII))
                    {
                        output.Write("RIFF"u8); output.Write((uint)(36 + bytes)); output.Write("WAVEfmt "u8);
                        output.Write(16); output.Write((short)1); output.Write((short)channels); output.Write(rate);
                        output.Write(checked(rate * channels * 2)); output.Write((short)(channels * 2)); output.Write((short)16);
                        output.Write("data"u8); output.Write((uint)bytes);
                        var buffer = new byte[1024 * 1024 / (channels * 2) * channels * 2];
                        for (ulong start = 0; start < frames;)
                        {
                            var count = Math.Min((ulong)(buffer.Length / (channels * 2)), frames - start);
                            var receipt = store.ReadAudio(sessionId, trackId, start, count, buffer);
                            output.Write(buffer, 0, receipt.GetProperty("byteLength").GetInt32());
                            start += count;
                        }
                    }
                    File.Move(temporary, path, overwrite: true);
                }
                finally { File.Delete(temporary); }
            }
            result.Add(new(trackId, path));
        }
        return result;
    }
    public void DeleteExports(Guid sessionId)
    {
        var folder = Path.Combine(directory, sessionId.ToString());
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
