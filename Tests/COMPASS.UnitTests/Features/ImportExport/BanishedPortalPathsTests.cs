using COMPASS.Common.Domain;
using COMPASS.Infra.IO;

namespace COMPASS.UnitTests.Features.ImportExport;

[TestFixture]
public class BanishedPortalPathsTests
{
    private const string RealPath = "/home/reader/Books/book.pdf";
    private const string AccessPath = "/run/user/1000/doc/abc/book.pdf";
    private const string ReimportAccessPath = "/run/user/1000/doc/def/book.pdf";

    [Test]
    public void BanishCodices_PortalFile_StoresRealPathAndPreservesAccessPath()
    {
        var collection = new CodexCollection("Test");
        var codex = CreateCodex(collection, new FileSnapshot { AccessPath = AccessPath, RealPath = RealPath });

        collection.BanishCodices([codex]);

        Assert.That(collection.Info.BanishedPaths, Is.EqualTo(new[] { RealPath }));
        Assert.That(codex.Sources.File?.AccessPath, Is.EqualTo(AccessPath));
    }

    [Test]
    public void BanishCodices_SameFileThroughDifferentDocumentGrant_MatchesBanishment()
    {
        var collection = new CodexCollection("Test");
        collection.BanishCodices([CreateCodex(collection, new FileSnapshot { AccessPath = AccessPath, RealPath = RealPath })]);
        var reimportedFile = new FileSnapshot { AccessPath = ReimportAccessPath, RealPath = RealPath };

        bool isBanished = PathUtils.MatchesAnyGlob(reimportedFile.RealPath, collection.Info.BanishedPaths);

        Assert.That(isBanished, Is.True);
    }

    [Test]
    public void BanishCodices_UrlOnly_StoresUrlWithoutEmptyPath()
    {
        var collection = new CodexCollection("Test");
        var codex = new Codex(collection) { Sources = new SourceSet { SourceURL = "https://example.com/book" } };

        collection.BanishCodices([codex]);

        Assert.That(collection.Info.BanishedPaths, Is.EqualTo(new[] { codex.Sources.SourceURL }));
    }

    [Test]
    public void BanishCodices_FileAndUrl_StoresBoth()
    {
        var collection = new CodexCollection("Test");
        var codex = CreateCodex(collection, new FileSnapshot { AccessPath = AccessPath, RealPath = RealPath });
        codex.Sources.SourceURL = "https://example.com/book";

        collection.BanishCodices([codex]);

        Assert.That(collection.Info.BanishedPaths, Is.EquivalentTo(new[] { RealPath, "https://example.com/book" }));
    }

    [Test]
    public void BanishCodices_NoSources_StoresNothing()
    {
        var collection = new CodexCollection("Test");

        collection.BanishCodices([new Codex(collection)]);

        Assert.That(collection.Info.BanishedPaths, Is.Empty);
    }

    private static Codex CreateCodex(CodexCollection collection, FileSnapshot file) =>
        new(collection) { Sources = new SourceSet { File = file } };
}
