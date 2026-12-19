using DDSUnsplitter.Library;
using DDSUnsplitter.Library.Models;
using NUnit.Framework;

namespace DDSUnsplitter.Tests;

[TestFixture]
public class SnormConverterTests
{
    private const int DataOffset = 148; // "DDS " + 124-byte header + 20-byte DX10 header
    private static readonly byte[] EndMarker = "CExtCEnd"u8.ToArray();
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "SnormConverterTests_" + Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    // --- Block conversion ---

    [TestCase(-127, 0)]
    [TestCase(-128, 0)]
    [TestCase(0, 128)]
    [TestCase(127, 255)]
    [TestCase(-1, 126)]
    public void ConvertBlocks_Bc4_MapsEndpointsToUnorm(int snorm, int expected)
    {
        var block = Bc4Block((sbyte)snorm, (sbyte)snorm, 0x11);

        SnormConverter.ConvertBlocks(block, DxgiFormat.BC4_SNORM);

        Assert.That(block[0], Is.EqualTo(expected));
        Assert.That(block[1], Is.EqualTo(expected));
    }

    [Test]
    public void ConvertBlocks_Bc4_KeepsIndexBytes()
    {
        var block = Bc4Block(100, -50, 0xA5);

        SnormConverter.ConvertBlocks(block, DxgiFormat.BC4_SNORM);

        Assert.That(block[2..], Is.All.EqualTo(0xA5));
    }

    [Test]
    public void ConvertBlocks_Bc4_PreservesEightValueMode()
    {
        var block = Bc4Block(100, -50, 0);

        SnormConverter.ConvertBlocks(block, DxgiFormat.BC4_SNORM);

        Assert.That(block[0], Is.GreaterThan(block[1]));
    }

    [Test]
    public void ConvertBlocks_Bc4_EndpointsCollapsingToEqualKeepEveryPixelAtMinusOne()
    {
        // -127 > -128 selects the 8-value palette, where every entry decodes to -1.
        // Both map to 0, which selects the 6-value palette with 255 at index 7,
        // so the indices must be cleared to keep every pixel at -1.
        var block = Bc4Block(-127, -128, 0xFF);

        SnormConverter.ConvertBlocks(block, DxgiFormat.BC4_SNORM);

        Assert.That(block[..2], Is.All.EqualTo(0));
        Assert.That(block[2..], Is.All.EqualTo(0));
    }

    [Test]
    public void ConvertBlocks_Bc5_ConvertsBothChannels()
    {
        var block = Bc4Block(127, -127, 0x33).Concat(Bc4Block(0, 0, 0x44)).ToArray();

        SnormConverter.ConvertBlocks(block, DxgiFormat.BC5_SNORM);

        Assert.That(block[..2], Is.EqualTo(new byte[] { 255, 0 }));
        Assert.That(block[2..8], Is.All.EqualTo(0x33));
        Assert.That(block[8..10], Is.EqualTo(new byte[] { 128, 128 }));
        Assert.That(block[10..], Is.All.EqualTo(0x44));
    }

    // --- File conversion ---

    [Test]
    public void ConvertFile_Bc5Snorm_RewritesFormatAndEveryBlock()
    {
        var path = WriteDds("bc5.dds", DxgiFormat.BC5_SNORM, 8, 8, 2, block: 16, fill: 127);

        var converted = SnormConverter.ConvertFile(path);

        var bytes = File.ReadAllBytes(path);
        Assert.That(converted, Is.True);
        Assert.That(Format(bytes), Is.EqualTo(DxgiFormat.BC5_UNORM));
        // 8x8 + 4x4 mips = 5 blocks; every endpoint byte becomes 255
        for (var b = 0; b < 5; b++)
        {
            var at = DataOffset + b * 16;
            Assert.That(new[] { bytes[at], bytes[at + 1], bytes[at + 8], bytes[at + 9] }, Is.All.EqualTo(255));
        }
        Assert.That(bytes[^8..], Is.EqualTo(EndMarker));
    }

    [Test]
    public void ConvertFile_Bc4Snorm_BecomesBc4Unorm()
    {
        var path = WriteDds("bc4.dds", DxgiFormat.BC4_SNORM, 8, 8, 1, block: 8, fill: 0);

        Assert.That(SnormConverter.ConvertFile(path), Is.True);
        Assert.That(Format(File.ReadAllBytes(path)), Is.EqualTo(DxgiFormat.BC4_UNORM));
    }

    [Test]
    public void ConvertFile_UnormFile_IsLeftUntouched()
    {
        var path = WriteDds("unorm.dds", DxgiFormat.BC5_UNORM, 8, 8, 1, block: 16, fill: 127);
        var before = File.ReadAllBytes(path);

        Assert.That(SnormConverter.ConvertFile(path), Is.False);
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
    }

    [Test]
    public void ConvertFile_SecondRun_ChangesNothing()
    {
        var path = WriteDds("twice.dds", DxgiFormat.BC5_SNORM, 8, 8, 1, block: 16, fill: 50);
        SnormConverter.ConvertFile(path);
        var once = File.ReadAllBytes(path);

        Assert.That(SnormConverter.ConvertFile(path), Is.False);
        Assert.That(File.ReadAllBytes(path), Is.EqualTo(once));
    }

    [Test]
    public void ConvertFile_LegacyHeader_IsLeftUntouched()
    {
        var path = Path.Combine(_tempDir, "legacy.dds");
        var bytes = new byte[DataOffset + 64];
        "DDS "u8.CopyTo(bytes);
        "ATI2"u8.CopyTo(bytes.AsSpan(84));
        File.WriteAllBytes(path, bytes);

        Assert.That(SnormConverter.ConvertFile(path), Is.False);
    }

    // --- Combine ---

    [Test]
    public void Combine_AlreadyCombinedSnormFile_IsConverted()
    {
        var path = WriteDds("combined_ddna.dds", DxgiFormat.BC5_SNORM, 32, 32, 4, block: 16, fill: 127);

        DDSUnsplitter.Library.DDSUnsplitter.Combine(path);

        Assert.That(Format(File.ReadAllBytes(path)), Is.EqualTo(DxgiFormat.BC5_UNORM));
    }

    [Test]
    public void Combine_SplitSnormFile_OutputIsUnorm()
    {
        // 32x32 with 4 mips: the largest mip (64 blocks) lives in .dds.1,
        // the three small ones (16 + 4 + 1 blocks) follow the header.
        var header = DdsBytes(DxgiFormat.BC5_SNORM, 32, 32, 4, dataBytes: 21 * 16, fill: 127, endMarker: false);
        var path = Path.Combine(_tempDir, "split_ddna.dds");
        File.WriteAllBytes(path, header);
        File.WriteAllBytes(path + ".1", Enumerable.Repeat((byte)127, 64 * 16).ToArray());

        var output = DDSUnsplitter.Library.DDSUnsplitter.Combine(path);

        var bytes = File.ReadAllBytes(output);
        Assert.That(Format(bytes), Is.EqualTo(DxgiFormat.BC5_UNORM));
        Assert.That(bytes[DataOffset], Is.EqualTo(255));
        Assert.That(bytes.Length, Is.EqualTo(DataOffset + 85 * 16 + EndMarker.Length));
    }

    // --- Helpers ---

    private static byte[] Bc4Block(sbyte e0, sbyte e1, byte indices) =>
        [(byte)e0, (byte)e1, indices, indices, indices, indices, indices, indices];

    private static DxgiFormat Format(byte[] dds) => (DxgiFormat)BitConverter.ToUInt32(dds, 128);

    private string WriteDds(string name, DxgiFormat format, int width, int height, int mips, int block, byte fill)
    {
        var blocks = Enumerable.Range(0, mips).Sum(i => Math.Max(1, (width >> i) / 4) * Math.Max(1, (height >> i) / 4));
        var path = Path.Combine(_tempDir, name);
        File.WriteAllBytes(path, DdsBytes(format, width, height, mips, blocks * block, fill, endMarker: true));
        return path;
    }

    internal static byte[] DdsBytes(DxgiFormat format, int width, int height, int mips, int dataBytes, byte fill, bool endMarker)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("DDS "u8);
        w.Write(124);                       // header size
        w.Write(0x1 | 0x2 | 0x4 | 0x1000 | 0x20000); // caps, height, width, pixel format, mip count
        w.Write(height);
        w.Write(width);
        w.Write(0);                         // pitch / linear size
        w.Write(0);                         // depth
        w.Write(mips);
        for (var i = 0; i < 11; i++) w.Write(0);
        w.Write(32);                        // pixel format size
        w.Write(0x4);                       // FourCC
        w.Write("DX10"u8);
        for (var i = 0; i < 5; i++) w.Write(0);
        w.Write(0x1000);                    // caps: texture
        for (var i = 0; i < 4; i++) w.Write(0);
        w.Write((uint)format);
        w.Write(3);                         // 2D texture
        w.Write(0);
        w.Write(1);                         // array size
        w.Write(0);
        w.Write(Enumerable.Repeat(fill, dataBytes).ToArray());
        if (endMarker) w.Write(EndMarker);
        return ms.ToArray();
    }
}
