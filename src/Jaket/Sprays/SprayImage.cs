namespace Jaket.Sprays;

using UnityEngine;

using Jaket.IO;

/// <summary> Represents a titled image stored in memory. </summary>
public class SprayImage
{
    /// <summary> If an image is bigger, it won't be loaded to memory. </summary>
    public const int MAX_IMAGE_SIZE = 512 * 1024;
    /// <summary> Maximum allowed pixel dimension on either axis. </summary>
    public const int MAX_IMAGE_DIM = 2048;
    /// <summary> Maximum allowed pixel count (width * height). </summary>
    public const ulong MAX_IMAGE_PIXELS = 4UL * 1024UL * 1024UL;
    /// <summary> List of supported image extensions. </summary>
    public const string SUPPORTED = "*.png#*.jpg#*.jpeg";

    /// <summary> Name of the image and its path. </summary>
    public readonly string Name, Path;

    /// <summary> Short version of the file name. </summary>
    public string Short => Name.Length < 27 ? Name : $"{Name[..23]}...";
    /// <summary> Whether the image fits the maximum size. </summary>
    public bool Valid => Files.Exists(Path) && Files.Size(Path) <= MAX_IMAGE_SIZE;

    private byte[] data;
    public byte[] Data
    {
        get
        {
            if (data != null) return data;
            if (!Valid) return null;
            return data = Files.ReadBytes(Path);
        }
    }

    private Sprite sprite;
    public Sprite Sprite => sprite != null ? sprite : (sprite = MakeSprite(Data));

    /// <summary> Reads and validates image header dimensions for PNG or JPEG before decoding. </summary>
    private static bool TryValidateHeader(byte[] data)
    {
        if (data == null || data.Length < 10 || data.Length > MAX_IMAGE_SIZE) return false;

        // PNG signature + IHDR chunk
        if (data.Length >= 24 &&
            data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47 &&
            data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A &&
            data[12] == 0x49 && data[13] == 0x48 && data[14] == 0x44 && data[15] == 0x52)
        {
            uint width  = ((uint)data[16] << 24) | ((uint)data[17] << 16) | ((uint)data[18] << 8) | data[19];
            uint height = ((uint)data[20] << 24) | ((uint)data[21] << 16) | ((uint)data[22] << 8) | data[23];
            return width > 0 && height > 0 && width <= MAX_IMAGE_DIM && height <= MAX_IMAGE_DIM && (ulong)width * height <= MAX_IMAGE_PIXELS;
        }

        // JPEG SOI signature + SOF marker scan
        if (data[0] == 0xFF && data[1] == 0xD8)
        {
            int i = 2;
            while (i < data.Length)
            {
                if (data[i] != 0xFF) return false;
                while (i < data.Length && data[i] == 0xFF) i++;
                if (i >= data.Length) return false;

                byte marker = data[i++];
                if (marker == 0xD9 || marker == 0xDA) return false; // EOI or SOS before SOF
                if (marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7)) continue; // standalone marker

                if (i + 2 > data.Length) return false;
                int segLen = (data[i] << 8) | data[i + 1];
                if (segLen < 2 || i + segLen > data.Length) return false;

                bool isSof = marker >= 0xC0 && marker <= 0xCF && marker != 0xC4 && marker != 0xC8 && marker != 0xCC;
                if (isSof)
                {
                    if (segLen < 7) return false;
                    uint height = ((uint)data[i + 3] << 8) | data[i + 4];
                    uint width  = ((uint)data[i + 5] << 8) | data[i + 6];
                    return width > 0 && height > 0 && width <= MAX_IMAGE_DIM && height <= MAX_IMAGE_DIM && (ulong)width * height <= MAX_IMAGE_PIXELS;
                }

                i += segLen;
            }
        }

        return false;
    }

    /// <summary> Creates a sprite from the given data. </summary>
    public static Sprite MakeSprite(byte[] data)
    {
        if (!TryValidateHeader(data)) return null;

        Texture2D tex = new(2, 2) { filterMode = FilterMode.Point };
        if (!tex.LoadImage(data) || tex.width <= 0 || tex.height <= 0 || tex.width > MAX_IMAGE_DIM || tex.height > MAX_IMAGE_DIM)
        {
            UnityEngine.Object.Destroy(tex);
            return null;
        }
        return Sprite.Create(tex, new(0f, 0f, tex.width, tex.height), Vector2.zero, 256f);
    }

    /// <summary> Releases the generated Unity texture and sprite resources. </summary>
    public void Dispose()
    {
        if (sprite != null)
        {
            if (sprite.texture != null) UnityEngine.Object.Destroy(sprite.texture);
            UnityEngine.Object.Destroy(sprite);
            sprite = null;
        }
    }

    public SprayImage(string path)
    {
        Name = Files.Name(path);
        Path = path;
    }

    public SprayImage(byte[] data)
    {
        Name = Path = "NETWORK";
        this.data = data;
    }
}
