using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using COMPASS.Infra.Logging;

namespace COMPASS.Infra.Avalonia.Controls
{
    public partial class CollapsableTabItem : ListBoxItem
    {
        public CollapsableTabItem()
        {
            // The ListBox updates its selection during the bubbling phase of PointerPressed.
            // Reading IsSelected in a tunneling handler therefore reports whether this tab was
            // already open before this click, which decides between collapsing and opening.
            AddHandler(PointerPressedEvent, TabHeaderPressed, RoutingStrategies.Tunnel);
        }

        [GeneratedStyledProperty]
        public partial object? Header { get; set; }

        [GeneratedStyledProperty]
        public partial object? Icon { get; set; }

        [GeneratedStyledProperty]
        public partial bool HideHeader { get; set; }

        [GeneratedStyledProperty]
        public partial Severity AttentionSeverity { get; set; }

        [GeneratedStyledProperty]
        public partial bool ShowAttention { get; set; }

        protected void TabHeaderPressed(object? sender, PointerPressedEventArgs e)
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;

            AttentionSeverity = Severity.Info;
            ShowAttention = false;

            //Click open tab -> collapse; marking the event handled stops the ListBox from re-selecting it
            if (IsSelected && ItemsControl.ItemsControlFromItemContainer(this) is SelectingItemsControl selecting)
            {
                selecting.SelectedIndex = -1;
                e.Handled = true;
            }
        }
    }
}
