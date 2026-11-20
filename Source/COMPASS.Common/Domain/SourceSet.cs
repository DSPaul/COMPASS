using CommunityToolkit.Mvvm.ComponentModel;
using System.Diagnostics.CodeAnalysis;

namespace COMPASS.Common.Domain
{
    public class SourceSet : ObservableObject
    {
        public SourceSet Copy() => new()
        {
            SourceURL = SourceURL,
            File = File is null ? null : new FileSnapshot()
            {
                AccessPath = File.AccessPath,
                RealPath = File.RealPath
            },
            ISBN = ISBN
        };


        private string _sourceURL = "";
        public string SourceURL
        {
            get => _sourceURL;
            set
            {
                //Accept bare domains ("google.com", "www.foo.com/x", "localhost:8080/x") by assuming https. 
                if (!string.IsNullOrWhiteSpace(value)
                    && !value.Contains("://")
                    && !value.Any(char.IsWhiteSpace)
                    && !value.Contains('\\'))
                {
                    value = "https://" + value;
                }
                SetProperty(ref _sourceURL, value);
            }
        }

        public FileSnapshot? File { get; set => SetProperty(ref field, value) ; }

        private string _isbn = "";
        public string ISBN
        {
            get => _isbn;
            set => SetProperty(ref _isbn, value);
        }

        [MemberNotNullWhen(true, nameof(File))]
        public bool HasOfflineSource() => File is not null && !String.IsNullOrWhiteSpace(File.AccessPath);

        public bool HasOnlineSource() => !String.IsNullOrWhiteSpace(SourceURL);

        public string? FileType
        {
            get
            {
                if (HasOfflineSource())
                {
                    return System.IO.Path.GetExtension(File.AccessPath);
                }

                else if (HasOnlineSource())
                {
                    // online sources can also point to file 
                    // either hosted on cloud service like Google Drive 
                    // or services like homebrewery are always .pdf
                    // skip this for now though
                    return "webpage";
                }

                else
                {
                    return null;
                }
            }
        }

        public override string ToString()
        {
            List<string> sources = new();

            if (HasOfflineSource())
            {
                sources.Add($"File: '{File.Name}'");
            }
            else if (HasOnlineSource())
            {
                sources.Add($"site: '{SourceURL}'");
            }
            else if (!String.IsNullOrEmpty(ISBN))
            {
                sources.Add($"ISBN: '{ISBN}'");
            }

            if (sources.Any())
            {
                return string.Join(", ", sources);
            }
            else
            {
                return "Empty source set";
            }
        }
    }
}
