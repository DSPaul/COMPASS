using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;

namespace COMPASS.Infra.Avalonia.Controls;

public partial class Chip : TemplatedControl
{
    [GeneratedStyledProperty(AddOwnerFrom = typeof(TextBlock))]
    public partial string? Text { get; set; }
}
