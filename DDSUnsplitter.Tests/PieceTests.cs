using DDSUnsplitter.Library.Models;
using NUnit.Framework;

namespace DDSUnsplitter.Tests;

/// <summary>The order of a texture's pieces, missing headers, and deleting the pieces afterwards.</summary>
[TestFixture]
public class PieceTests
{
    private const int DataOffset = 148;
    private string _tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "DDSUnsplitterTests_" + Path.GetRandomFileName());
        Directory.CreateDirectory(_tempDir);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_tempDir, true);

    [Test]
    public void Combine_TenPieces_OrdersThemByNumber()
    {
        // 4096 x 4 in BC4: ten mips in files (.10 the largest), the last three in the header file
        WriteSplit("big", 4096, 13, pieces: 10);

        var data = File.ReadAllBytes(Library.DDSUnsplitter.Combine(PathOf("big.dds")));

        Assert.That(data[DataOffset], Is.EqualTo(10));
        Assert.That(data[DataOffset + 1024 * 8], Is.EqualTo(9));
    }

    [Test]
    public void Combine_PiecesWithoutHeader_SaysWhereItMayBe()
    {
        File.WriteAllBytes(PathOf("stone.dds.1"), new byte[8]);

        var e = Assert.Throws<FileNotFoundException>(() => Library.DDSUnsplitter.Combine(PathOf("stone.dds")));

        Assert.That(e!.Message, Does.Contain("stone.dds").And.Contain(".pak").And.Contain("IPL_"));
    }

    [Test]
    public void Combine_NoSuchTexture_DoesNotMentionPaks()
    {
        var e = Assert.Throws<FileNotFoundException>(() => Library.DDSUnsplitter.Combine(PathOf("nothing.dds")));

        Assert.That(e!.Message, Does.Contain("nothing.dds").And.Not.Contain(".pak"));
    }

    [Test]
    public void DeletePieces_AfterCombining_LeavesOnlyTheTexture()
    {
        WriteSplit("wall", 64, 7, pieces: 4);
        WriteSplit("wall_b", 64, 7, pieces: 4);
        Library.DDSUnsplitter.Combine(PathOf("wall.dds"));

        Library.DDSUnsplitter.DeletePieces(PathOf("wall.dds"));

        Assert.That(Names("wall.dds*"), Is.EqualTo(new[] { "wall.dds" }));
        Assert.That(Names("wall_b.dds*"), Has.Length.EqualTo(5), "Another texture's files");
    }

    [Test]
    public void DeletePieces_WithGloss_LeavesBothTextures()
    {
        CopySample("gloss10_ddna.dds");
        Library.DDSUnsplitter.Combine(PathOf("gloss10_ddna.dds"));

        Library.DDSUnsplitter.DeletePieces(PathOf("gloss10_ddna.dds"));

        Assert.That(Names("*"), Is.EquivalentTo(new[] { "gloss10_ddna.dds", "gloss10_ddna_gloss.dds" }));
    }

    [Test]
    public void DeletePieces_NotCombined_DeletesNothing()
    {
        WriteSplit("wall", 64, 7, pieces: 4);

        Assert.Throws<InvalidOperationException>(() => Library.DDSUnsplitter.DeletePieces(PathOf("wall.dds")));

        Assert.That(Names("*"), Has.Length.EqualTo(5));
    }

    [Test]
    public void DeletePieces_GlossNotCombined_DeletesNothing()
    {
        CopySample("gloss10_ddna.dds");
        Library.DDSUnsplitter.Combine(PathOf("gloss10_ddna.dds"));
        File.Delete(PathOf("gloss10_ddna_gloss.dds"));
        var before = Names("*");

        Assert.Throws<InvalidOperationException>(() => Library.DDSUnsplitter.DeletePieces(PathOf("gloss10_ddna.dds")));

        Assert.That(Names("*"), Is.EqualTo(before));
    }

    [Test]
    public void DeletePieces_HeaderWithoutMipCount_DeletesNothing()
    {
        // Its size can't be checked, so it can't be known to be complete
        File.WriteAllBytes(PathOf("odd.dds"), SnormConverterTests.DdsBytes(DxgiFormat.BC4_UNORM, 64, 4, 0, 8, 0, endMarker: false));
        File.WriteAllBytes(PathOf("odd.dds.1"), new byte[8]);

        Assert.Throws<InvalidOperationException>(() => Library.DDSUnsplitter.DeletePieces(PathOf("odd.dds")));

        Assert.That(File.Exists(PathOf("odd.dds.1")));
    }

    private string PathOf(string name) => Path.Combine(_tempDir, name);

    private string[] Names(string pattern) =>
        Directory.GetFiles(_tempDir, pattern).Select(f => Path.GetFileName(f)!).Order().ToArray();

    private void CopySample(string name)
    {
        var samples = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestFiles");
        foreach (var file in Directory.GetFiles(samples, name + "*"))
            File.Copy(file, PathOf(Path.GetFileName(file)));
    }

    /// <summary>A width x 4 BC4 texture whose piece .N is filled with the byte N, the largest mip last.</summary>
    private void WriteSplit(string name, int width, int mips, int pieces)
    {
        File.WriteAllBytes(PathOf(name + ".dds"),
            SnormConverterTests.DdsBytes(DxgiFormat.BC4_UNORM, width, 4, mips, (mips - pieces) * 8, 0, endMarker: false));
        for (var piece = 1; piece <= pieces; piece++)
        {
            var blocks = Math.Max(1, (width >> (pieces - piece)) / 4);
            File.WriteAllBytes(PathOf($"{name}.dds.{piece}"), Enumerable.Repeat((byte)piece, blocks * 8).ToArray());
        }
    }
}
