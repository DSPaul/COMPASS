using COMPASS.Common.Domain;

namespace COMPASS.UnitTests.Domain;

[TestFixture]
public class SourceSetTests
{
    [TestCase("google.com", "https://google.com")]
    [TestCase("google.com/page", "https://google.com/page")]
    [TestCase("www.foo.com/x", "https://www.foo.com/x")]
    [TestCase("WWW.FOO.COM", "https://WWW.FOO.COM")]
    [TestCase("localhost:8080/x", "https://localhost:8080/x")]
    public void SourceURL_BareDomain_GetsHttpsPrefix(string input, string expected)
    {
        var sources = new SourceSet { SourceURL = input };

        Assert.That(sources.SourceURL, Is.EqualTo(expected));
    }

    [TestCase("https://example.com/x")]
    [TestCase("http://intranet.local/x")]
    [TestCase("file:///C:/pages/x.html")]
    [TestCase("ftp://example.com/x")]
    public void SourceURL_WithScheme_LeftAlone(string input)
    {
        var sources = new SourceSet { SourceURL = input };

        Assert.That(sources.SourceURL, Is.EqualTo(input));
    }

    [TestCase(@"C:\books\x.pdf")]
    [TestCase("not a url")]
    [TestCase("")]
    public void SourceURL_NonUrl_LeftAlone(string input)
    {
        var sources = new SourceSet { SourceURL = input };

        Assert.That(sources.SourceURL, Is.EqualTo(input));
    }

    private const string RealPath = "/home/reader/Books/book.pdf";
    private const string AccessPath = "/run/user/1000/doc/abc/book.pdf";

    private static FileSnapshot PortalFile() => new() { AccessPath = AccessPath, RealPath = RealPath };

    [Test]
    public void HasOfflineSource_PortalFile_ReturnsTrue()
    {
        var sources = new SourceSet { File = PortalFile() };

        bool hasOfflineSource = sources.HasOfflineSource();

        Assert.That(hasOfflineSource, Is.True);
    }

    [Test]
    public void HasOfflineSource_NoFile_ReturnsFalse()
    {
        var sources = new SourceSet();

        bool hasOfflineSource = sources.HasOfflineSource();

        Assert.That(hasOfflineSource, Is.False);
    }

    [TestCase("")]
    [TestCase("   ")]
    public void HasOfflineSource_BlankAccessPath_ReturnsFalse(string accessPath)
    {
        var sources = new SourceSet { File = new FileSnapshot { AccessPath = accessPath, RealPath = RealPath } };

        bool hasOfflineSource = sources.HasOfflineSource();

        Assert.That(hasOfflineSource, Is.False);
    }

    [Test]
    public void Copy_PortalFile_KeepsBothPathsInIndependentSnapshot()
    {
        var sources = new SourceSet { File = PortalFile() };

        SourceSet copy = sources.Copy();
        sources.File!.RealPath = "/elsewhere/book.pdf";

        Assert.That(copy.File, Is.Not.SameAs(sources.File));
        Assert.That(copy.File?.AccessPath, Is.EqualTo(AccessPath));
        Assert.That(copy.File?.RealPath, Is.EqualTo(RealPath));
    }

    [Test]
    public void Copy_NoFile_StaysWithoutFile()
    {
        var sources = new SourceSet { SourceURL = "https://example.com/book" };

        SourceSet copy = sources.Copy();

        Assert.That(copy.File, Is.Null);
    }

    [Test]
    public void ToString_PortalFile_UsesRealFileName()
    {
        var sources = new SourceSet { File = new FileSnapshot { AccessPath = "/run/user/1000/doc/abc/x", RealPath = RealPath } };

        string description = sources.ToString();

        Assert.That(description, Is.EqualTo("File: 'book.pdf'"));
    }
}
