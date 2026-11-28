namespace COMPASS.Common.Features.Persistence.Repositories;

/// <summary>
/// Which of a collection's save files could not be read. The values are flags so a
/// single load can report several corrupted files at once.
/// </summary>
[Flags]
public enum CollectionLoadFailure
{
    None = 0,
    Tags = 1,
    Codices = 2,
    Info = 4
}

/// <summary>
/// The case where every save file of the collection was read.
/// </summary>
public sealed class CollectionLoaded;

/// <summary>
/// The case where at least one save file of the collection is corrupted.
/// </summary>
public sealed class CollectionLoadFailed(CollectionLoadFailure failures)
{
    public CollectionLoadFailure Failures { get; } = failures;

    /// <summary>
    /// A sentence naming the files that could not be read, suitable for showing to the user.
    /// Empty for <see cref="CollectionLoadFailure.None"/>.
    /// </summary>
    public string Message
    {
        get
        {
            List<string> unreadableFiles = [];
            if (Failures.HasFlag(CollectionLoadFailure.Tags)) unreadableFiles.Add("the tags file");
            if (Failures.HasFlag(CollectionLoadFailure.Codices)) unreadableFiles.Add("the items file");
            if (Failures.HasFlag(CollectionLoadFailure.Info)) unreadableFiles.Add("the settings file");

            if (unreadableFiles.Count == 0) return string.Empty;

            string fileList = unreadableFiles.Count == 1
                ? unreadableFiles[0]
                : $"{string.Join(", ", unreadableFiles[..^1])} and {unreadableFiles[^1]}";

            //The file list is phrased for the middle of a sentence, so the sentence capitalizes it
            string sentenceStart = char.ToUpper(fileList[0]) + fileList[1..];
            string verb = unreadableFiles.Count == 1 ? "seems" : "seem";

            return $"{sentenceStart} {verb} to be corrupted and could not be read.";
        }
    }
}

/// <summary>
/// The outcome of loading a collection from its storage: either everything was read, or
/// one or more save files are corrupted.
/// </summary>
public union CollectionLoadResult(CollectionLoaded, CollectionLoadFailed);
