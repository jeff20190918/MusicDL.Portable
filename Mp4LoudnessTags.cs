using System.Buffers.Binary;
using System.Text;

namespace MusicDL.Portable;

internal static class Mp4LoudnessTags
{
    private sealed record Box(string Type, int Offset, int Length, int Header);

    private static List<Box> Boxes(byte[] data, int start, int end)
    {
        List<Box> boxes = [];
        for (var offset = start; offset < end;)
        {
            if (end - offset < 8) throw new IOException("M4A 容器結構不完整。");
            var length = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(offset, 4));
            var type = Encoding.Latin1.GetString(data, offset + 4, 4);
            var header = 8;
            ulong size = length;
            if (length == 1)
            {
                if (end - offset < 16) throw new IOException("M4A 容器大小無效。");
                size = BinaryPrimitives.ReadUInt64BigEndian(data.AsSpan(offset + 8, 8));
                header = 16;
            }
            else if (length == 0) size = (ulong)(end - offset);
            if (size < (ulong)header || size > (ulong)(end - offset))
                throw new IOException("M4A 容器大小無效。");
            boxes.Add(new(type, offset, (int)size, header));
            offset += (int)size;
        }
        return boxes;
    }

    private static byte[] Make(string type, params byte[][] parts)
    {
        var length = checked(8 + parts.Sum(part => part.Length));
        var result = new byte[length];
        BinaryPrimitives.WriteUInt32BigEndian(result, (uint)length);
        Encoding.Latin1.GetBytes(type).CopyTo(result, 4);
        var offset = 8;
        foreach (var part in parts) { part.CopyTo(result, offset); offset += part.Length; }
        return result;
    }

    private static byte[] Slice(byte[] data, Box box) => data.AsSpan(box.Offset, box.Length).ToArray();

    private static byte[] FreeForm(string name, string value) => Make("----",
        Make("mean", new byte[4], Encoding.UTF8.GetBytes("com.apple.iTunes")),
        Make("name", new byte[4], Encoding.UTF8.GetBytes(name)),
        Make("data", [0, 0, 0, 1, 0, 0, 0, 0], Encoding.UTF8.GetBytes(value)));

    private static byte[] Update(byte[] data, string parent, string[] path, int level,
        IReadOnlyDictionary<string, string> tags)
    {
        var prefix = parent == "meta" ? 4 : 0;
        if (data.Length < 8 + prefix) throw new IOException("M4A 標籤結構無效。");
        var children = Boxes(data, 8 + prefix, data.Length);
        List<byte[]> parts = [];
        if (prefix != 0) parts.Add(data.AsSpan(8, prefix).ToArray());
        if (parent == "ilst")
        {
            foreach (var child in children)
            {
                var remove = false;
                if (child.Type == "----")
                {
                    var item = Slice(data, child);
                    foreach (var field in Boxes(item, 8, item.Length))
                        if (field.Type == "name" && field.Length >= field.Header + 4)
                        {
                            var name = Encoding.UTF8.GetString(item, field.Offset + field.Header + 4, field.Length - field.Header - 4);
                            remove = tags.Keys.Any(key => key.Equals(name, StringComparison.OrdinalIgnoreCase));
                        }
                }
                if (!remove) parts.Add(Slice(data, child));
            }
            parts.AddRange(tags.Select(tag => FreeForm(tag.Key, tag.Value)));
            return Make(parent, parts.ToArray());
        }
        var found = false;
        foreach (var child in children)
        {
            if (!found && child.Type == path[level])
            {
                parts.Add(Update(Slice(data, child), child.Type, path, level + 1, tags));
                found = true;
            }
            else parts.Add(Slice(data, child));
        }
        if (!found)
        {
            var empty = path[level] == "meta" ? Make("meta", new byte[4],
                Make("hdlr", new byte[8], Encoding.ASCII.GetBytes("mdir"), new byte[13])) : Make(path[level]);
            parts.Add(Update(empty, path[level], path, level + 1, tags));
        }
        return Make(parent, parts.ToArray());
    }

    public static async Task WriteAsync(string source, string destination, IReadOnlyDictionary<string, string> tags, CancellationToken token)
    {
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, true);
        // Keep media offsets unchanged by replacing the old moov with free and appending the new moov.
        long offset = 0, moovOffset = -1;
        int moovLength = 0;
        var header = new byte[16];
        while (offset < input.Length)
        {
            input.Position = offset;
            await input.ReadExactlyAsync(header.AsMemory(0, 8), token).ConfigureAwait(false);
            var size32 = BinaryPrimitives.ReadUInt32BigEndian(header);
            var type = Encoding.Latin1.GetString(header, 4, 4);
            ulong size = size32;
            if (size32 == 1)
            {
                await input.ReadExactlyAsync(header.AsMemory(8, 8), token).ConfigureAwait(false);
                size = BinaryPrimitives.ReadUInt64BigEndian(header.AsSpan(8));
            }
            if (size < (size32 == 1 ? 16UL : 8UL) || size > (ulong)(input.Length - offset) || type == "moof")
                throw new IOException("不支援此 M4A 容器結構，已保留原檔。");
            if (type == "moov")
            {
                if (moovOffset >= 0 || size > 128 * 1024 * 1024) throw new IOException("M4A 索引無效。");
                moovOffset = offset;
                moovLength = (int)size;
            }
            offset += (long)size;
        }
        if (moovOffset < 0) throw new IOException("找不到 M4A 索引。");
        input.Position = moovOffset;
        var moov = new byte[moovLength];
        await input.ReadExactlyAsync(moov, token).ConfigureAwait(false);
        if (BinaryPrimitives.ReadUInt32BigEndian(moov) == 1)
            moov = Make("moov", moov.AsSpan(16).ToArray());
        if (Boxes(moov, 8, moov.Length).Any(box => box.Type == "mvex"))
            throw new IOException("不支援分段 M4A，已保留原檔。");
        var updated = Update(moov, "moov", ["udta", "meta", "ilst"], 0, tags);
        input.Position = 0;
        using var output = new FileStream(destination, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, true);
        await input.CopyToAsync(output, token).ConfigureAwait(false);
        output.Position = moovOffset + 4;
        await output.WriteAsync(Encoding.ASCII.GetBytes("free"), token).ConfigureAwait(false);
        output.Position = output.Length;
        await output.WriteAsync(updated, token).ConfigureAwait(false);
    }
}
