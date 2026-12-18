using System;
using System.IO;
using System.IO.Compression;

/// <summary>
/// Turns the pictures of the game into the raw bytes the tests read (no Unity needed).
/// map.bin: RGB of the map, the top row first. All other .bin files: alpha only, the BOTTOM row first.
/// .size files: "width height".
/// </summary>
static class MakeData
{
    static int Main(string[] args)
    {
        string art = args[0], to = args[1];
        Directory.CreateDirectory(to);

        byte[] map = Load(Path.Combine(art, "map_background.png"), out int w, out int h, out int ch);
        var rgb = new byte[w * h * 3];
        for (int i = 0; i < w * h; i++) Array.Copy(map, i * ch, rgb, i * 3, 3);
        File.WriteAllBytes(Path.Combine(to, "map.bin"), rgb);

        foreach (string n in new[] { "tree", "house_closed", "house_open", "animal_mouse", "animal_squirrel",
                                     "animal_hedgehog", "animal_hare", "resource_icons", "flint_mountains" })
            Alpha(art, to, n, n, true);
        for (int i = 1; i <= 5; i++) Alpha(art, to, "bridge_" + i, "bridge" + i, false);
        foreach (string side in new[] { "side", "front", "back" })
        {
            Alpha(art, to, "beaver_" + side, side, false);
            Alpha(art, to, "beaver_carry_" + side, "carry_" + side, false);
        }
        return 0;
    }

    static void Alpha(string art, string to, string picture, string name, bool size)
    {
        byte[] pixels = Load(Path.Combine(art, picture + ".png"), out int w, out int h, out int ch);
        if (ch != 4) throw new InvalidDataException(picture + " has no alpha");
        var alpha = new byte[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                alpha[(h - 1 - y) * w + x] = pixels[(y * w + x) * 4 + 3];
        File.WriteAllBytes(Path.Combine(to, name + ".bin"), alpha);
        if (size) File.WriteAllText(Path.Combine(to, name + ".size"), w + " " + h);
    }

    // A PNG with 8 bits a channel, RGB or RGBA, not interlaced (all pictures of the game). The top row first.
    static byte[] Load(string path, out int width, out int height, out int channels)
    {
        byte[] file = File.ReadAllBytes(path);
        var data = new MemoryStream();
        width = height = channels = 0;
        for (int at = 8; at + 8 <= file.Length;)
        {
            int length = Number(file, at);
            string type = System.Text.Encoding.ASCII.GetString(file, at + 4, 4);
            if (type == "IHDR")
            {
                width = Number(file, at + 8);
                height = Number(file, at + 12);
                int depth = file[at + 16], colour = file[at + 17], interlace = file[at + 20];
                channels = colour == 2 ? 3 : colour == 6 ? 4 : 0;
                if (depth != 8 || channels == 0 || interlace != 0) throw new InvalidDataException("unsupported PNG: " + path);
            }
            else if (type == "IDAT") data.Write(file, at + 8, length);
            at += length + 12;
        }

        data.Position = 2; // over the zlib header
        int stride = width * channels;
        var raw = new byte[height * (stride + 1)];
        using (var inflate = new DeflateStream(data, CompressionMode.Decompress))
        {
            for (int done = 0; done < raw.Length;)
            {
                int read = inflate.Read(raw, done, raw.Length - done);
                if (read <= 0) throw new InvalidDataException("PNG ends too soon: " + path);
                done += read;
            }
        }

        var pixels = new byte[height * stride];
        for (int y = 0; y < height; y++)
        {
            int filter = raw[y * (stride + 1)];
            for (int i = 0; i < stride; i++)
            {
                int left = i >= channels ? pixels[y * stride + i - channels] : 0;
                int up = y > 0 ? pixels[(y - 1) * stride + i] : 0;
                int corner = y > 0 && i >= channels ? pixels[(y - 1) * stride + i - channels] : 0;
                int guess = filter == 1 ? left : filter == 2 ? up : filter == 3 ? (left + up) / 2 : filter == 4 ? Paeth(left, up, corner) : 0;
                pixels[y * stride + i] = (byte)(raw[y * (stride + 1) + 1 + i] + guess);
            }
        }
        return pixels;
    }

    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    static int Number(byte[] b, int at) => b[at] << 24 | b[at + 1] << 16 | b[at + 2] << 8 | b[at + 3];
}
