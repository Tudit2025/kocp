using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;

namespace Kocp.Networking.Scenes
{
    public static class NetworkWire
    {
        const int MaximumBytes = 2 * 1024 * 1024;
        public static byte[] Encode<T>(T state)
        {
            byte[] raw = Encoding.UTF8.GetBytes(JsonUtility.ToJson(state));
            if (raw.Length > MaximumBytes) throw new InvalidOperationException("Network snapshot exceeds the protocol budget.");
            using var output = new MemoryStream();
            using (var zip = new DeflateStream(output, System.IO.Compression.CompressionLevel.Fastest, true)) zip.Write(raw, 0, raw.Length);
            return output.ToArray();
        }
        public static T Decode<T>(byte[] payload)
        {
            if (payload == null || payload.Length > MaximumBytes) throw new ArgumentException("Invalid network snapshot size.");
            using var input = new MemoryStream(payload); using var zip = new DeflateStream(input, CompressionMode.Decompress);
            using var output = new MemoryStream(); var buffer = new byte[4096]; int count;
            while ((count = zip.Read(buffer, 0, buffer.Length)) > 0)
            { if (output.Length + count > MaximumBytes) throw new ArgumentException("Expanded snapshot exceeds the protocol budget."); output.Write(buffer, 0, count); }
            return JsonUtility.FromJson<T>(Encoding.UTF8.GetString(output.ToArray()));
        }
    }
}
