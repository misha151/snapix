namespace Snapix.UI;

/// <summary>Тёмное меню трея и закреплённого скрина в цветах Snapix.</summary>
internal sealed class DarkMenuRenderer() : ToolStripProfessionalRenderer(new Colors())
{
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Muted;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Muted;
        base.OnRenderArrow(e);
    }

    private sealed class Colors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Panel;
        public override Color ImageMarginGradientBegin => Theme.Panel;
        public override Color ImageMarginGradientMiddle => Theme.Panel;
        public override Color ImageMarginGradientEnd => Theme.Panel;
        public override Color MenuBorder => Theme.Border;
        public override Color MenuItemBorder => Theme.PanelHi;
        public override Color MenuItemSelected => Theme.PanelHi;
        public override Color MenuItemSelectedGradientBegin => Theme.PanelHi;
        public override Color MenuItemSelectedGradientEnd => Theme.PanelHi;
        public override Color MenuItemPressedGradientBegin => Theme.PanelHi;
        public override Color MenuItemPressedGradientEnd => Theme.PanelHi;
        public override Color SeparatorDark => Theme.Border;
        public override Color SeparatorLight => Theme.Panel;
    }
}
