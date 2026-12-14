using Boom.Pipeline;

namespace Boom.Tests;

[TestClass]
public sealed class TextureTests
{
    private static readonly byte[] ABGR = [255, 7, 6, 5], RGBA = [5, 6, 7, 255];
    private static readonly byte[] ENCODED = [2, 7, 3, 67, 2], EXPECTED = [7, 3, 7, 3, 7, 3, 7, 3];
    private static readonly byte[] INVALID = [67, 2];

    [TestMethod]
    public void UntilesAndReversesAbgrChannels()
    {
        const int SIDE = 8, CHANNELS = 4, PIXEL = 2, LINE = SIDE * CHANNELS;
        var data = new byte[SIDE * LINE];
        ABGR.CopyTo(data, PIXEL * CHANNELS);
        var rgba = TextureData.Untile(data, SIDE);
        CollectionAssert.AreEqual(RGBA, rgba[LINE..(LINE + CHANNELS)]);
    }

    [TestMethod]
    public void ExpandsOverlappingMatches()
    {
        const int SIZE = 8;
        CollectionAssert.AreEqual(EXPECTED, new TextureStream(ENCODED).Expand(SIZE));
    }

    [TestMethod]
    public void RejectsBackReferencesBeforeTheOutput()
    {
        const int SIZE = 6;
        Assert.ThrowsExactly<InvalidDataException>(() => new TextureStream(INVALID).Expand(SIZE));
    }
}
