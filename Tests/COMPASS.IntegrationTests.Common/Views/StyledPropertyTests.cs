using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless.NUnit;
using Avalonia.Layout;
using COMPASS.Infra.Avalonia.Controls;
using Material.Icons;

namespace COMPASS.IntegrationTests.Common.Views;

[TestFixture]
public class StyledPropertyTests
{
    [AvaloniaTest]
    public void ConfirmControls_NewInstance_PreservesButtonDefaults()
    {
        ConfirmControls controls = new();

        Assert.Multiple(() =>
        {
            Assert.That(controls.CancelLabel, Is.EqualTo("Cancel"));
            Assert.That(controls.ConfirmLabel, Is.EqualTo("Ok"));
            Assert.That(controls.ConfirmIcon, Is.EqualTo(MaterialIconKind.Check));
            Assert.That(controls.IsDefault, Is.True);
        });
    }

    [AvaloniaTest]
    public void NumberOfStars_SetBelowMinimum_CoercesValueAndUpdatesStars()
    {
        RatingControl ratingControl = new();

        ratingControl.NumberOfStars = 0;

        Assert.Multiple(() =>
        {
            Assert.That(ratingControl.NumberOfStars, Is.EqualTo(1));
            Assert.That(ratingControl.Stars, Is.EqualTo(new[] { 1 }));
        });
    }

    [AvaloniaTest]
    public void WrapGrid_NewInstance_UsesAutomaticItemSizeAndCenteredContent()
    {
        WrapGrid wrapGrid = new();

        Assert.Multiple(() =>
        {
            Assert.That(double.IsNaN(wrapGrid.ItemWidth), Is.True);
            Assert.That(double.IsNaN(wrapGrid.ItemHeight), Is.True);
            Assert.That(wrapGrid.HorizontalContentAlignment, Is.EqualTo(HorizontalAlignment.Center));
        });
    }

    [AvaloniaTest]
    public void Text_SetOnChip_SharesTheTextBlockProperty()
    {
        Chip chip = new();

        chip.Text = "Sample tag";

        Assert.Multiple(() =>
        {
            Assert.That(Chip.TextProperty, Is.SameAs(TextBlock.TextProperty));
            Assert.That(chip.GetValue(TextBlock.TextProperty), Is.EqualTo("Sample tag"));
        });
    }

    [Test]
    public void IsCheckedProperty_CheckableContainerMetadata_DefaultsToTwoWayBinding()
    {
        var metadata = CheckableContainer.IsCheckedProperty.GetMetadata(typeof(CheckableContainer));

        Assert.That(metadata.DefaultBindingMode, Is.EqualTo(BindingMode.TwoWay));
    }
}
