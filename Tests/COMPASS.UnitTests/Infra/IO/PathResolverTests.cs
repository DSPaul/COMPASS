using COMPASS.Infra.IO;

namespace COMPASS.UnitTests.Infra.IO;

[TestFixture]
public class PathResolverTests
{
    [TestCase("")]
    [TestCase("relative/book.pdf")]
    [TestCase("/home/reader/Books/book.pdf")]
    [TestCase("/run/user/1000/doc/abc/book.pdf")]
    public void GetRealPath_DefaultResolver_ReturnsAccessPathUnchanged(string accessPath)
    {
        var pathResolver = new PathResolver();

        string realPath = pathResolver.GetRealPath(accessPath);

        Assert.That(realPath, Is.EqualTo(accessPath));
    }
}
