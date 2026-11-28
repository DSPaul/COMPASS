using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;

namespace COMPASS.Infra.Avalonia.Controls;

public partial class CheckableContainer : HeaderedContentControl
{
    [GeneratedStyledProperty(DefaultBindingMode = BindingMode.TwoWay)]
    public partial bool IsChecked { get; set; }

    static CheckableContainer()
    {
        IsCheckedProperty.Changed.AddClassHandler<CheckableContainer>((x, _) => x.UpdatePseudoClasses());
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        UpdatePseudoClasses();
    }

    private void UpdatePseudoClasses()
    {
        PseudoClasses.Set(":checked", IsChecked);
    }
}
