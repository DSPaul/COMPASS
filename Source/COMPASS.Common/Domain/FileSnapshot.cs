using CommunityToolkit.Mvvm.ComponentModel;
using COMPASS.Infra.DependencyInjection;
using COMPASS.Infra.IO;

namespace COMPASS.Common.Domain
{
    public class FileSnapshot : ObservableObject
    {
        private static IPathResolver _pathResolver => ServiceResolver.Resolve<IPathResolver>();

        public FileSnapshot()
        {
            
        }

        public FileSnapshot(string path)
        {
            AccessPath = path;
            RealPath = _pathResolver.GetRealPath(path);
        }

        /// <summary>
        /// The path that should be used to access the file
        /// </summary>
        public string AccessPath { get; set => SetProperty(ref field, value); } = "";

        /// <summary>
        /// The actual path on disk, might differ from <see cref="AccessPath"/> in sandboxed environments
        /// </summary>
        public string RealPath { get; set => SetProperty(ref field, value); } = "";

        public string Name => Path.GetFileName(RealPath);

        public string Extension => Path.GetExtension(RealPath);
    }
}
