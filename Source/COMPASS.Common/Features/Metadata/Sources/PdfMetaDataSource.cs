using COMPASS.Common.Features.ISBN;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Preferences;
using COMPASS.Infra.Text;
using ImageMagick;
using System.Diagnostics;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Logging;
using COMPASS.Common.Domain;

namespace COMPASS.Common.Features.Metadata.Sources
{
    public class PdfMetadataSource : MetadataSource
    {
        public PdfMetadataSource(ILogger logger, IPreferencesService preferencesService) :
            base(logger, preferencesService)
        { }

        public override MetadataSourceType Type => MetadataSourceType.PDF;
        public override bool IsValidSource(SourceSet sources) => FileFormatUtils.IsPDFFile(sources.File?.AccessPath);

        public override async Task<SourceMetadata> GetMetadata(SourceSet sources, IList<Tag> availableTags, CancellationToken cancellationToken = default)
        {
            Debug.Assert(IsValidSource(sources), "Codex without pdf found in pdf source");

            SourceMetadata metaData = new();
            
            if(sources.File == null)
            {
                return metaData;
            }

            try
            {
                await Task.Run(() =>
                {
                    //using filestream is way more perfomant than calling PdfDocument.Open() directly with the path which would read the entire pdf immediatly
                    using var fileStream = new FileStream(sources.File.AccessPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                    using PdfDocument pdfDoc = PdfDocument.Open(fileStream, new ParsingOptions()
                    {
                        Logger = new PdfLogger(Logger),
                    });

                    metaData.Title = pdfDoc.Information.Title ?? string.Empty;
                    if (pdfDoc.Information.Author is not null)
                    {
                        metaData.Authors = [pdfDoc.Information.Author];
                    }
                    metaData.PageCount = pdfDoc.NumberOfPages;

                    // If it already has an ISBN, no need to check again
                    if (!string.IsNullOrEmpty(sources.ISBN)) return;

                    //Search for an ISBN in first 5 pages
                    for (int pageNum = 1; pageNum <= Math.Min(5, pdfDoc.NumberOfPages); pageNum++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        Page page = pdfDoc.GetPage(pageNum);
                        //strip text of spaces
                        string pageContent = RegexConstants.Whitespace().Replace(ContentOrderTextExtractor.GetText(page), "");
                        //search ISBN
                        string isbn = Patterns.ISBN().Match(pageContent).Value;
                        if (!string.IsNullOrEmpty(isbn))
                        {
                            sources.ISBN = isbn;
                            break;
                        }
                    }
                }, cancellationToken);
            }

            catch (Exception ex)
            {
                //in case pdf is corrupt: PdfDocument.Open will throw error
                //in those cases: import the pdf without opening it
                Logger.Error($"Failed to read metadata from {sources.File.Name}", ex);
                Logger.Warn($"Failed to read metadata from {metaData.Title}");
            }

            return metaData;
        }

        public override Task<IMagickImage<byte>?> FetchCover(SourceSet sources, CancellationToken cancellationToken = default)
        {
            //return false if the file doesn't exist
            if (!FileFormatUtils.IsPDFFile(sources.File?.AccessPath) ||
                !File.Exists(sources.File?.AccessPath))
            {
                return Task.FromResult<IMagickImage<byte>?>(null);
            }

            try //reading an image can throw exception if file can not be opened/read
            {
                using var pdfStream = new FileStream(sources.File.AccessPath, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var imageStream = new MemoryStream();
#pragma warning disable CA1416
                PDFtoImage.Conversion.SavePng(imageStream, pdfStream, options: ReadOptions);
#pragma warning restore CA1416
                imageStream.Position = 0;
                return Task.FromResult<IMagickImage<byte>?>(new MagickImage(imageStream));
            }
            catch (Exception ex)
            {
                string logMsg = $"Failed to generate cover from {sources.File.Name}";
                Logger.Error(logMsg, ex);
                return Task.FromResult<IMagickImage<byte>?>(null);
            }
        }

        private static PDFtoImage.RenderOptions? _readOptions;
        private static PDFtoImage.RenderOptions ReadOptions => _readOptions ??=
            new PDFtoImage.RenderOptions(
                BackgroundColor: SkiaSharp.SKColor.Parse("#FFFFFF"), //some pdf's are transparent, expecting a white page underneath
                Width: 850,
                WithAspectRatio: true);

        private class PdfLogger(ILogger logger) : ILog
        {
            public void Debug(string message) { } //Too much stuff I don't care about, don't log it
            public void Debug(string message, Exception ex) => logger.Debug(message, ex);
            public void Warn(string message) => logger.Warn(message);
            public void Error(string message) => logger.Error(message, new Exception());
            public void Error(string message, Exception ex) => logger.Error(message, ex);
        }
    }
}
