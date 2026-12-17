using DDSUnsplitter.Library.Models;

namespace DDSUnsplitter.Library;

/// <summary>
/// Rewrites BC4/BC5 SNORM textures as UNORM without re-encoding. Many tools (Blender included)
/// can't read SNORM; CryEngine uses BC5_SNORM for normal maps (e.g. KCD2 _ddna).
/// Only the two endpoint bytes of each BC4 half-block change, mapping -1..1 to 0..255;
/// the per-pixel indices stay, so the result decodes to the same values within 1/255.
/// </summary>
public static class SnormConverter
{
    private const int DataOffset = 148;   // "DDS " + 124-byte header + 20-byte DX10 header
    private const int FormatOffset = 128;
    private const uint CubeMapFlag = 0x200;

    /// <summary>Converts the blocks in place; <paramref name="format"/> is the SNORM format they're in.</summary>
    public static void ConvertBlocks(Span<byte> blocks, DxgiFormat format)
    {
        var blockSize = format == DxgiFormat.BC5_SNORM ? 16 : 8;
        for (var b = 0; b + blockSize <= blocks.Length; b += blockSize)
            for (var half = b; half < b + blockSize; half += 8)
                ConvertHalfBlock(blocks.Slice(half, 8));
    }

    /// <summary>Converts a BC4/BC5 SNORM .dds (DX10 header) to UNORM in place. Returns false if it wasn't SNORM.</summary>
    public static bool ConvertFile(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < DataOffset || !bytes.AsSpan(84, 4).SequenceEqual("DX10"u8))
            return false;

        var format = (DxgiFormat)BitConverter.ToUInt32(bytes, FormatOffset);
        var unorm = format switch
        {
            DxgiFormat.BC4_SNORM => DxgiFormat.BC4_UNORM,
            DxgiFormat.BC5_SNORM => DxgiFormat.BC5_UNORM,
            _ => (DxgiFormat?)null
        };
        if (unorm is null)
            return false;

        var dataLength = Math.Min(DataLength(bytes, format), bytes.Length - DataOffset);
        ConvertBlocks(bytes.AsSpan(DataOffset, dataLength), format);
        BitConverter.TryWriteBytes(bytes.AsSpan(FormatOffset, 4), (uint)unorm);
        File.WriteAllBytes(path, bytes);
        return true;
    }

    private static void ConvertHalfBlock(Span<byte> half)
    {
        var e0 = (sbyte)half[0];
        var e1 = (sbyte)half[1];
        half[0] = ToUnorm(e0);
        half[1] = ToUnorm(e1);

        // -127/-128 both decode to -1 and both map to 0, which would flip the block from the
        // 8-value palette (all -1) to the 6-value one (index 7 = +1). Point every pixel at e0.
        if (e0 > e1 && half[0] == half[1])
            half[2..].Clear();
    }

    // SNORM byte s decodes to max(s, -127) / 127; UNORM u decodes to u / 255.
    private static byte ToUnorm(sbyte s) =>
        (byte)Math.Round((Math.Max((int)s, -127) + 127) * 255 / 254.0, MidpointRounding.AwayFromZero);

    private static int DataLength(byte[] bytes, DxgiFormat format)
    {
        var height = BitConverter.ToInt32(bytes, 12);
        var width = BitConverter.ToInt32(bytes, 16);
        var mips = Math.Max(1, BitConverter.ToInt32(bytes, 28));
        var faces = (BitConverter.ToUInt32(bytes, 112) & CubeMapFlag) != 0 ? 6 : 1;
        var blockSize = format == DxgiFormat.BC5_SNORM ? 16 : 8;

        var blocks = 0;
        for (var i = 0; i < mips; i++)
            blocks += ((Math.Max(1, width >> i) + 3) / 4) * ((Math.Max(1, height >> i) + 3) / 4);
        return blocks * blockSize * faces;
    }
}
