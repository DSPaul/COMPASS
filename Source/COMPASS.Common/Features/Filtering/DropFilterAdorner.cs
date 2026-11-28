using Avalonia;
using Avalonia.Controls.Primitives;

namespace COMPASS.Common.Features.Filtering
{
    public partial class DropFilterAdorner : TemplatedControl
    {
        public static readonly StyledProperty<string> FormatProperty =
            AvaloniaProperty.Register<DropFilterAdorner, string>(nameof(Format), defaultValue: "Drop {0} here");

        public string Format
        {
            get => GetValue(FormatProperty);
            set
            {
                SetValue(FormatProperty, value);
                var parts = value.Split("{0}");
                Prefix = parts[0].Trim();
                Suffix = parts.Length > 1 ? parts[1].Trim() : string.Empty;
            }
        }

        [GeneratedStyledProperty]
        public partial string Prefix { get; set; }

        [GeneratedStyledProperty]
        public partial string Suffix { get; set; }

        public DropFilterAdorner(Filter draggedFilter)
        {
            DataContext = FilterViewModelFactory.Create(draggedFilter);
        }
    }
}
