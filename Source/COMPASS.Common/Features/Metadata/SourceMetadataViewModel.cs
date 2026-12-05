using Avalonia.Media.Imaging;
using ImageMagick;
using COMPASS.Common.Domain;

namespace COMPASS.Common.Features.Metadata;

public class SourceMetadataViewModel : IDisposable
{    
    private readonly SourceMetadata _sourceMetadata;
    
    public SourceMetadataViewModel(SourceMetadata sourceMetadata)
    {
        _sourceMetadata = sourceMetadata;
        Cover = sourceMetadata.Cover?.ToWriteableBitmap();
    }
    public string Title => _sourceMetadata.Title;
    public string AuthorsAsString => string.Join(", ", _sourceMetadata.Authors);
    public string Publisher => _sourceMetadata.Publisher;
    public string Description => _sourceMetadata.Description;
    public DateTime? ReleaseDate => _sourceMetadata.ReleaseDate;
    public int PageCount => _sourceMetadata.PageCount;
    public string Version => _sourceMetadata.Version;
    
    public IList<Tag> Tags => _sourceMetadata.Tags;
    public Bitmap? Cover { get; private set; }

    //Make this a method rather than a property to avoid binding to it
    public SourceMetadata GetSourceMetadata() =>  _sourceMetadata;
    
    public void Dispose()
    {
        // The dialog's Image may still hold this bitmap during teardown.
        Cover = null;
    }

    public void DeepDispose()
    {
        //We didn't create the _sourceMetadata so should dispose it by default
        _sourceMetadata.Dispose();
        Dispose();
    }
}
