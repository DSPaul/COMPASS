using COMPASS.Common.Features.Persistence.Repositories;

namespace COMPASS.UnitTests.Features.Persistence;

[TestFixture]
public class CollectionLoadFailedTests
{
    [Test]
    public void Message_WithOneUnreadableFile_NamesThatFileInSingular()
    {
        CollectionLoadFailed loadFailed = new(CollectionLoadFailure.Codices);

        string message = loadFailed.Message;

        Assert.That(message, Is.EqualTo("The items file seems to be corrupted and could not be read."));
    }

    [Test]
    public void Message_WithTwoUnreadableFiles_JoinsThemWithAnd()
    {
        CollectionLoadFailed loadFailed = new(CollectionLoadFailure.Tags | CollectionLoadFailure.Codices);

        string message = loadFailed.Message;

        Assert.That(message, Is.EqualTo("The tags file and the items file seem to be corrupted and could not be read."));
    }

    [Test]
    public void Message_WithThreeUnreadableFiles_ListsThemAll()
    {
        CollectionLoadFailed loadFailed = new(
            CollectionLoadFailure.Tags | CollectionLoadFailure.Codices | CollectionLoadFailure.Info);

        string message = loadFailed.Message;

        Assert.That(message, Is.EqualTo(
            "The tags file, the items file and the settings file seem to be corrupted and could not be read."));
    }

    [Test]
    public void Message_WithNoUnreadableFiles_IsEmpty()
    {
        CollectionLoadFailed loadFailed = new(CollectionLoadFailure.None);

        string message = loadFailed.Message;

        Assert.That(message, Is.Empty);
    }
}
