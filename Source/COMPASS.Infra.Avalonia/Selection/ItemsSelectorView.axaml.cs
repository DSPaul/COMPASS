using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace COMPASS.Infra.Avalonia.Selection
{
    public partial class ItemsSelectorView : UserControl
    {
        public ItemsSelectorView()
        {
            InitializeComponent();
        }
        
        [GeneratedStyledProperty]
        public partial object Title { get; set; }

        [GeneratedStyledProperty]
        public partial bool IsExpanded { get; set; }

        [GeneratedStyledProperty(DefaultValue = true)]
        public partial bool ShowSelectAll { get; set; }

        [GeneratedStyledProperty]
        public partial ITemplate<Panel> ItemsPanel { get; set; }

        [GeneratedStyledProperty]
        public partial IDataTemplate ItemTemplate { get; set; }
    }
}

