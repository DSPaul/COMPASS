using Avalonia;
using Avalonia.Controls;
using Material.Icons;

namespace COMPASS.Infra.Avalonia.Controls
{
    public partial class IconRadioButton : RadioButton
    {
        /// <summary>
        /// Gets or sets the Icon property. This StyledProperty
        /// indicates what icon should be shown.
        /// </summary>
        [GeneratedStyledProperty]
        public partial MaterialIconKind Icon { get; set; }
    }
}
