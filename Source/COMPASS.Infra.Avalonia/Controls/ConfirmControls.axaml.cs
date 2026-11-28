using Avalonia;
using Avalonia.Controls;
using Material.Icons;

namespace COMPASS.Infra.Avalonia.Controls;

public partial class ConfirmControls : UserControl
{
    public ConfirmControls()
    {
        InitializeComponent();
    }

    [GeneratedStyledProperty]
    public partial bool Compact { get; set; }

    [GeneratedStyledProperty(DefaultValue = "Cancel")]
    public partial string? CancelLabel { get; set; }

    [GeneratedStyledProperty]
    public partial MaterialIconKind? CancelIcon { get; set; }

    [GeneratedStyledProperty(DefaultValue = "Ok")]
    public partial string? ConfirmLabel { get; set; }

    [GeneratedStyledProperty(DefaultValue = MaterialIconKind.Check)]
    public partial MaterialIconKind? ConfirmIcon { get; set; }

    [GeneratedStyledProperty(DefaultValue = true)]
    public partial bool IsDefault { get; set; }
    
    // We override OnPropertyChanged of the base class. That way we can react on property changes
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        // if the changed property is the NumberOfStarsProperty, we need to update the stars
        if (change.Property == CompactProperty)
        {
            if (Compact)
            {
                ConfirmLabel = null;
                CancelLabel = null;
            }
        }
    }

}
