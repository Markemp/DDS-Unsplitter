using DDSUnsplitter.Library.Models;
using NUnit.Framework;

namespace DDSUnsplitter.Tests;

/// <summary>
/// Unsplit CryEngine textures can carry a second texture after their mips: "CExt" "AttC", its byte
/// length, then a complete DDS (KCD2's material atlas _ddna files keep their gloss there as BC4).
/// </summary>
[TestFixture]
public class AttachedAlphaTests
{
    private const int DataOffset = 148;
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "AttachedAlphaTests_" + Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, true);
    }

    [Test]
    public void Combine_UnsplitDdnaWithAttachedGloss_KeepsEveryMip()
    {
        var path = WriteDdnaWithAttachedGloss("atlas_ddna.dds", out var mainLength, out _);

        DDSUnsplitter.Library.DDSUnsplitter.Combine(path);

        var bytes = File.ReadAllBytes(path);
        Assert.That((DxgiFormat)BitConverter.ToUInt32(bytes, 128), Is.EqualTo(DxgiFormat.BC5_UNORM));
        Assert.That(bytes.Length, Is.GreaterThanOrEqualTo(mainLength));
        Assert.That(File.Exists(path + ".0"), Is.False, "an unsplit file isn't treated as a split header");
    }

    [Test]
    public void Combine_UnsplitDdnaWithAttachedGloss_WritesTheGloss()
    {
        var path = WriteDdnaWithAttachedGloss("atlas_ddna.dds", out _, out var gloss);

        DDSUnsplitter.Library.DDSUnsplitter.Combine(path);

        var glossPath = Path.Combine(_tempDir, "atlas_ddna_gloss.dds");
        Assert.That(File.Exists(glossPath), Is.True);
        Assert.That(File.ReadAllBytes(glossPath), Is.EqualTo(gloss));
    }

    [Test]
    public void Combine_SecondRun_ChangesNothing()
    {
        var path = WriteDdnaWithAttachedGloss("atlas_ddna.dds", out _, out _);
        DDSUnsplitter.Library.DDSUnsplitter.Combine(path);
        var once = File.ReadAllBytes(path);
        var glossOnce = File.ReadAllBytes(Path.Combine(_tempDir, "atlas_ddna_gloss.dds"));

        DDSUnsplitter.Library.DDSUnsplitter.Combine(path);

        Assert.That(File.ReadAllBytes(path), Is.EqualTo(once));
        Assert.That(File.ReadAllBytes(Path.Combine(_tempDir, "atlas_ddna_gloss.dds")), Is.EqualTo(glossOnce));
    }

    [Test]
    public void Combine_UnsplitFileWithoutAttachment_WritesNoGloss()
    {
        var path = Path.Combine(_tempDir, "plain_ddna.dds");
        File.WriteAllBytes(path, SnormConverterTests.DdsBytes(DxgiFormat.BC5_SNORM, 32, 32, 4, 85 * 16, 127, endMarker: true));

        DDSUnsplitter.Library.DDSUnsplitter.Combine(path);

        Assert.That(File.Exists(Path.Combine(_tempDir, "plain_ddna_gloss.dds")), Is.False);
    }

    /// <summary>A 32x32 BC5 SNORM normal map (4 mips, 85 blocks) with a 32x32 BC4 gloss attached.</summary>
    private string WriteDdnaWithAttachedGloss(string name, out int mainLength, out byte[] gloss)
    {
        var main = SnormConverterTests.DdsBytes(DxgiFormat.BC5_SNORM, 32, 32, 4, 85 * 16, 127, endMarker: false);
        gloss = SnormConverterTests.DdsBytes(DxgiFormat.BC4_UNORM, 32, 32, 4, 85 * 8, 200, endMarker: true);
        mainLength = main.Length;

        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write(main);
        w.Write("CExtAttC"u8);
        w.Write(gloss.Length);
        w.Write(gloss);
        w.Write("CEnd"u8);
        var path = Path.Combine(_tempDir, name);
        File.WriteAllBytes(path, ms.ToArray());
        return path;
    }
}
