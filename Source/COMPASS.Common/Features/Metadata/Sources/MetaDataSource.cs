using COMPASS.Common.Features.Settings;
using COMPASS.Infra.IO;
using COMPASS.Infra.Logging;
using COMPASS.Infra.Preferences;
using ImageMagick;
using COMPASS.Common.Domain;

namespace COMPASS.Common.Features.Metadata.Sources
{
    public abstract class MetadataSource
    {
        protected MetadataSource(ILogger logger, IPreferencesService preferencesService)
        {
            Logger = logger;
            Preferences = preferencesService;
        }

        protected ILogger Logger { get; }
        protected IPreferencesService Preferences { get; }

        #region Import Logic

        public abstract MetadataSourceType Type { get; }

        public abstract bool IsValidSource(SourceSet sources);

        /// <param name="sources">The sources to get metadata for</param>
        /// <param name="availableTags">Tags that sources can choose from</param>
        /// <param name="cancellationToken">A token to cancel the operation</param>
        /// <returns></returns>
        public abstract Task<SourceMetadata> GetMetadata(SourceSet sources, IList<Tag> availableTags, CancellationToken cancellationToken = default);

        public abstract Task<IMagickImage<byte>?> FetchCover(SourceSet sources, CancellationToken cancellationToken = default);
        #endregion

        protected virtual List<Tag> GetMatchingTags(SourceSet sources, IList<Tag> availableTags)
        {
            var autoLinkEnabled = Preferences.GetPreferences<Preferences>().AutoLinkFolderTagSameName;
            List<Tag> matchingTags = new();

            // Tags based on file path
            foreach (Tag tag in availableTags)
            {
                List<string> globs = [..tag.LinkedGlobs];

                if(autoLinkEnabled)
                {
                    globs.AddRange($"**/{tag.Name}/**");
                }

                if (sources.HasOfflineSource() && PathUtils.MatchesAnyGlob(sources.File?.RealPath, globs))
                {
                    matchingTags.Add(tag);
                }

                if (PathUtils.MatchesAnyGlob(sources.SourceURL, globs))
                {
                    matchingTags.Add(tag);
                }
            }

            return matchingTags;
        }
    }
}
