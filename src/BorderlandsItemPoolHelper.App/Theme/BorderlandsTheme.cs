using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using BorderlandsItemPoolHelper.Core;
using DevExpress.Data;
using DevExpress.LookAndFeel;
using DevExpress.Skins;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Views.Grid;
using DevExpress.XtraTab;

namespace BorderlandsItemPoolHelper.App.Theme;

public static class BorderlandsTheme
{
    public static readonly Color EchoCyan = Color.FromArgb(0x38, 0x87, 0xA4);
    public static readonly Color EchoTeal = Color.FromArgb(0x35, 0x65, 0x7E);
    public static readonly Color EchoDeep = Color.FromArgb(0x18, 0x32, 0x42);
    public static readonly Color EchoDarker = Color.FromArgb(0x12, 0x26, 0x33);
    public static readonly Color EchoRowAlt = Color.FromArgb(0x1E, 0x3D, 0x50);
    public static readonly Color EchoDivider = Color.FromArgb(0x2B, 0x5A, 0x73);
    public static readonly Color EchoBorderDark = Color.FromArgb(0x0B, 0x16, 0x1E);
    public static readonly Color EchoBevelLight = Color.FromArgb(0x63, 0xC5, 0xE8);
    public static readonly Color AccentYellow = Color.FromArgb(0xFF, 0xCC, 0x00);
    public static readonly Color AccentGold = Color.FromArgb(0xD4, 0xBC, 0x19);
    public static readonly Color TextPrimary = Color.FromArgb(0xF0, 0xF7, 0xFA);
    public static readonly Color TextMuted = Color.FromArgb(0xA9, 0xD1, 0xE2);
    public static readonly Color TextOnYellow = Color.FromArgb(0x10, 0x18, 0x20);
    public static readonly Color ScrollbarBar = Color.FromArgb(0x38, 0x87, 0xA4);
    public static readonly Color ScrollbarTrack = Color.FromArgb(0x28, 0x4C, 0x68);

    public static Color GetRarityColor(Rarity rarity)
    {
        return rarity switch
        {
            Rarity.Common => Color.FromArgb(0xE8, 0xEE, 0xF2),
            Rarity.Uncommon => Color.FromArgb(0x3E, 0xE0, 0x48),
            Rarity.Rare => Color.FromArgb(0x3B, 0xA4, 0xFF),
            Rarity.Epic => Color.FromArgb(0xC4, 0x5B, 0xFF),
            Rarity.ETech => Color.FromArgb(0xFF, 0x4F, 0xA3),
            Rarity.Unique => Color.FromArgb(0x5C, 0xD6, 0xFF),
            Rarity.Legendary => Color.FromArgb(0xFF, 0xA6, 0x00),
            Rarity.Seraph => Color.FromArgb(0xFF, 0x70, 0xB8),
            Rarity.Pearlescent => Color.FromArgb(0x38, 0xF2, 0xFF),
            Rarity.Effervescent => AccentYellow,
            _ => throw new ArgumentOutOfRangeException(nameof(rarity), rarity, "Unknown rarity."),
        };
    }

    public static Font CreateDisplayFont(float size, FontStyle style = FontStyle.Bold) =>
        new Font("Bahnschrift Condensed", size, style);

    public static Font CreateBodyFont(float size, FontStyle style = FontStyle.Regular) =>
        new Font("Segoe UI", size, style);

    public static GraphicsPath CreateChamferedPath(Rectangle bounds, int chamfer)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(bounds), bounds, "Bounds must have positive width and height.");
        }

        if (chamfer < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(chamfer), chamfer, "Chamfer must be non-negative.");
        }

        int c = Math.Min(chamfer, Math.Min(bounds.Width / 2, bounds.Height / 2));
        var path = new GraphicsPath();

        int left = bounds.Left;
        int top = bounds.Top;
        int right = bounds.Right;
        int bottom = bounds.Bottom;

        path.AddPolygon(
        [
            new Point(left + c, top),
            new Point(right - c, top),
            new Point(right, top + c),
            new Point(right, bottom - c),
            new Point(right - c, bottom),
            new Point(left + c, bottom),
            new Point(left, bottom - c),
            new Point(left, top + c),
        ]);

        path.CloseFigure();
        return path;
    }

    public static void ApplyButtonStyle(SimpleButton button, bool highlighted = true)
    {
        ArgumentNullException.ThrowIfNull(button);

        button.LookAndFeel.UseDefaultLookAndFeel = false;
        button.LookAndFeel.Style = LookAndFeelStyle.Flat;
        button.ButtonStyle = BorderStyles.Simple;

        button.Appearance.BackColor = highlighted ? AccentYellow : AccentGold;
        button.Appearance.ForeColor = TextOnYellow;
        button.Appearance.BorderColor = highlighted ? EchoBevelLight : EchoBorderDark;
        button.Appearance.Font = CreateDisplayFont(11.5F, FontStyle.Bold);
        button.Appearance.Options.UseBackColor = true;
        button.Appearance.Options.UseForeColor = true;
        button.Appearance.Options.UseBorderColor = true;
        button.Appearance.Options.UseFont = true;

        button.AppearanceHovered.BackColor = highlighted ? AccentYellow : Color.FromArgb(0xDF, 0xC7, 0x22);
        button.AppearanceHovered.ForeColor = TextOnYellow;
        button.AppearanceHovered.BorderColor = EchoBevelLight;
        button.AppearanceHovered.Options.UseBackColor = true;
        button.AppearanceHovered.Options.UseForeColor = true;
        button.AppearanceHovered.Options.UseBorderColor = true;

        button.AppearancePressed.BackColor = AccentGold;
        button.AppearancePressed.ForeColor = TextOnYellow;
        button.AppearancePressed.Options.UseBackColor = true;
        button.AppearancePressed.Options.UseForeColor = true;
        button.Invalidate();
    }

    public static void ApplyCheckButtonStyle(CheckButton button)
    {
        ArgumentNullException.ThrowIfNull(button);

        ApplyButtonStyle(button, highlighted: button.Checked);
        button.Appearance.BackColor = button.Checked ? AccentYellow : AccentGold;
    }

    public static void ApplyTextEditStyle(TextEdit edit, string placeholder)
    {
        ArgumentNullException.ThrowIfNull(edit);

        edit.LookAndFeel.UseDefaultLookAndFeel = false;
        edit.LookAndFeel.Style = LookAndFeelStyle.Flat;
        edit.BorderStyle = BorderStyles.Simple;

        edit.Properties.Appearance.BackColor = EchoDarker;
        edit.Properties.Appearance.ForeColor = TextPrimary;
        edit.Properties.Appearance.BorderColor = EchoBevelLight;
        edit.Properties.Appearance.Font = CreateBodyFont(10F, FontStyle.Regular);
        edit.Properties.Appearance.Options.UseBackColor = true;
        edit.Properties.Appearance.Options.UseForeColor = true;
        edit.Properties.Appearance.Options.UseBorderColor = true;
        edit.Properties.Appearance.Options.UseFont = true;

        edit.Properties.AppearanceFocused.BorderColor = AccentYellow;
        edit.Properties.AppearanceFocused.Options.UseBorderColor = true;

        edit.Properties.NullValuePrompt = placeholder;
        edit.Properties.NullValuePromptShowForEmptyValue = true;
    }

    public static void ApplyComboBoxStyle(ComboBoxEdit combo)
    {
        ArgumentNullException.ThrowIfNull(combo);

        combo.LookAndFeel.UseDefaultLookAndFeel = false;
        combo.LookAndFeel.Style = LookAndFeelStyle.Flat;
        combo.BorderStyle = BorderStyles.Simple;
        combo.Properties.TextEditStyle = TextEditStyles.DisableTextEditor;

        combo.Properties.Appearance.BackColor = EchoDarker;
        combo.Properties.Appearance.ForeColor = TextPrimary;
        combo.Properties.Appearance.BorderColor = EchoBevelLight;
        combo.Properties.Appearance.Font = CreateBodyFont(9.5F, FontStyle.Regular);
        combo.Properties.Appearance.Options.UseBackColor = true;
        combo.Properties.Appearance.Options.UseForeColor = true;
        combo.Properties.Appearance.Options.UseBorderColor = true;
        combo.Properties.Appearance.Options.UseFont = true;

        combo.Properties.AppearanceFocused.BorderColor = AccentYellow;
        combo.Properties.AppearanceFocused.Options.UseBorderColor = true;

        combo.Properties.AppearanceDropDown.BackColor = EchoDeep;
        combo.Properties.AppearanceDropDown.ForeColor = TextPrimary;
        combo.Properties.AppearanceDropDown.Font = CreateBodyFont(9.5F, FontStyle.Regular);
        combo.Properties.AppearanceDropDown.Options.UseBackColor = true;
        combo.Properties.AppearanceDropDown.Options.UseForeColor = true;
        combo.Properties.AppearanceDropDown.Options.UseFont = true;
    }

    public static void ApplyTabControlStyle(XtraTabControl tabControl)
    {
        ArgumentNullException.ThrowIfNull(tabControl);

        tabControl.LookAndFeel.UseDefaultLookAndFeel = false;
        tabControl.LookAndFeel.Style = LookAndFeelStyle.Flat;
        tabControl.BorderStyle = BorderStyles.NoBorder;
        tabControl.BorderStylePage = BorderStyles.NoBorder;

        tabControl.Appearance.BackColor = EchoDarker;
        tabControl.Appearance.Options.UseBackColor = true;

        tabControl.AppearancePage.Header.BackColor = EchoTeal;
        tabControl.AppearancePage.Header.ForeColor = TextPrimary;
        tabControl.AppearancePage.Header.Font = CreateDisplayFont(11F, FontStyle.Bold);
        tabControl.AppearancePage.Header.Options.UseBackColor = true;
        tabControl.AppearancePage.Header.Options.UseForeColor = true;
        tabControl.AppearancePage.Header.Options.UseFont = true;

        tabControl.AppearancePage.HeaderHotTracked.BackColor = EchoCyan;
        tabControl.AppearancePage.HeaderHotTracked.ForeColor = TextPrimary;
        tabControl.AppearancePage.HeaderHotTracked.Options.UseBackColor = true;
        tabControl.AppearancePage.HeaderHotTracked.Options.UseForeColor = true;

        tabControl.AppearancePage.HeaderActive.BackColor = AccentYellow;
        tabControl.AppearancePage.HeaderActive.ForeColor = TextOnYellow;
        tabControl.AppearancePage.HeaderActive.Font = CreateDisplayFont(11F, FontStyle.Bold);
        tabControl.AppearancePage.HeaderActive.Options.UseBackColor = true;
        tabControl.AppearancePage.HeaderActive.Options.UseForeColor = true;
        tabControl.AppearancePage.HeaderActive.Options.UseFont = true;

        tabControl.AppearancePage.PageClient.BackColor = EchoDarker;
        tabControl.AppearancePage.PageClient.Options.UseBackColor = true;
    }

    public static void ApplyGridStyle(GridControl grid, GridView view, bool compact)
    {
        ArgumentNullException.ThrowIfNull(grid);
        ArgumentNullException.ThrowIfNull(view);

        grid.LookAndFeel.UseDefaultLookAndFeel = true;

        view.BorderStyle = BorderStyles.NoBorder;
        view.OptionsView.ShowGroupPanel = false;
        view.OptionsView.ShowIndicator = false;
        view.OptionsView.ShowVerticalLines = DefaultBoolean.False;
        view.OptionsView.ShowHorizontalLines = DefaultBoolean.True;
        view.OptionsView.EnableAppearanceEvenRow = true;
        view.OptionsView.EnableAppearanceOddRow = true;
        view.OptionsSelection.EnableAppearanceFocusedCell = false;
        view.RowHeight = compact ? 24 : 32;
        view.ColumnPanelRowHeight = compact ? 26 : 34;

        float rowFontSize = compact ? 8.75F : 9.5F;

        view.Appearance.Empty.BackColor = EchoDeep;
        view.Appearance.Empty.Options.UseBackColor = true;

        view.Appearance.HorzLine.BackColor = EchoDivider;
        view.Appearance.HorzLine.Options.UseBackColor = true;

        view.Appearance.Row.BackColor = EchoDeep;
        view.Appearance.Row.ForeColor = TextPrimary;
        view.Appearance.Row.Font = CreateBodyFont(rowFontSize);
        view.Appearance.Row.Options.UseBackColor = true;
        view.Appearance.Row.Options.UseForeColor = true;
        view.Appearance.Row.Options.UseFont = true;

        view.Appearance.EvenRow.BackColor = EchoDeep;
        view.Appearance.EvenRow.ForeColor = TextPrimary;
        view.Appearance.EvenRow.Options.UseBackColor = true;
        view.Appearance.EvenRow.Options.UseForeColor = true;

        view.Appearance.OddRow.BackColor = EchoRowAlt;
        view.Appearance.OddRow.ForeColor = TextPrimary;
        view.Appearance.OddRow.Options.UseBackColor = true;
        view.Appearance.OddRow.Options.UseForeColor = true;

        view.Appearance.FocusedRow.BackColor = AccentYellow;
        view.Appearance.FocusedRow.ForeColor = TextOnYellow;
        view.Appearance.FocusedRow.Font = CreateBodyFont(rowFontSize, FontStyle.Bold);
        view.Appearance.FocusedRow.Options.UseBackColor = true;
        view.Appearance.FocusedRow.Options.UseForeColor = true;
        view.Appearance.FocusedRow.Options.UseFont = true;

        view.Appearance.HideSelectionRow.BackColor = EchoTeal;
        view.Appearance.HideSelectionRow.ForeColor = TextPrimary;
        view.Appearance.HideSelectionRow.Options.UseBackColor = true;
        view.Appearance.HideSelectionRow.Options.UseForeColor = true;

        view.Appearance.HeaderPanel.BackColor = EchoTeal;
        view.Appearance.HeaderPanel.ForeColor = TextPrimary;
        view.Appearance.HeaderPanel.BorderColor = EchoBorderDark;
        view.Appearance.HeaderPanel.Font = CreateDisplayFont(compact ? 9.5F : 11F, FontStyle.Bold);
        view.Appearance.HeaderPanel.Options.UseBackColor = true;
        view.Appearance.HeaderPanel.Options.UseForeColor = true;
        view.Appearance.HeaderPanel.Options.UseBorderColor = true;
        view.Appearance.HeaderPanel.Options.UseFont = true;

        view.CustomDrawColumnHeader -= OnCustomDrawColumnHeader;
        view.CustomDrawColumnHeader += OnCustomDrawColumnHeader;
    }

    private static void OnCustomDrawColumnHeader(object? sender, ColumnHeaderCustomDrawEventArgs e)
    {
        if (e.Bounds.Width <= 0 || e.Bounds.Height <= 0)
        {
            return;
        }

        bool isSorted = e.Column is not null && e.Column.SortOrder != ColumnSortOrder.None;
        Color topColor = isSorted ? EchoCyan : EchoTeal;
        Color bottomColor = isSorted ? EchoTeal : ScrollbarTrack;

        using (LinearGradientBrush bg = new(e.Bounds, topColor, bottomColor, LinearGradientMode.Vertical))
        {
            e.Graphics.FillRectangle(bg, e.Bounds);
        }

        using (Pen dividerPen = new(EchoBorderDark, 1F))
        using (Pen bottomPen = new(EchoBorderDark, 2F))
        {
            e.Graphics.DrawLine(dividerPen, e.Bounds.Right - 1, e.Bounds.Top, e.Bounds.Right - 1, e.Bounds.Bottom);
            e.Graphics.DrawLine(bottomPen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
        }

        if (e.Column is not null)
        {
            Rectangle textRect = new(e.Bounds.X + 6, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 22), e.Bounds.Height);
            Color textColor = isSorted ? AccentYellow : TextPrimary;
            using StringFormat sf = new() { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            using SolidBrush textBrush = new(textColor);
            e.Graphics.DrawString(e.Info.Caption, e.Appearance.Font, textBrush, textRect, sf);

            if (isSorted)
            {
                DrawSortArrow(e.Graphics, e.Bounds, e.Column.SortOrder == ColumnSortOrder.Ascending);
            }
        }

        e.Handled = true;
    }

    private static void DrawSortArrow(Graphics g, Rectangle bounds, bool ascending)
    {
        int cx = bounds.Right - 11;
        int cy = bounds.Top + (bounds.Height / 2);
        Point[] pts = ascending
            ? [new Point(cx, cy - 3), new Point(cx - 4, cy + 3), new Point(cx + 4, cy + 3)]
            : [new Point(cx - 4, cy - 3), new Point(cx + 4, cy - 3), new Point(cx, cy + 3)];

        using SolidBrush arrowBrush = new(AccentYellow);
        g.FillPolygon(arrowBrush, pts);
    }

    public static void ConfigureGlobalScrollbars()
    {
        UserLookAndFeel.Default.SetSkinStyle(SkinStyle.Basic);
        Skin? skin = CommonSkins.GetSkin(UserLookAndFeel.Default);
        if (skin is null)
        {
            return;
        }

        ApplySolidSkinElement(skin, CommonSkins.SkinScrollButtonThumb, ScrollbarBar, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollButtonThumbVert, ScrollbarBar, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollButtonTouchThumb, ScrollbarBar, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollButtonTouchThumbVert, ScrollbarBar, 14, 48);

        ApplySolidSkinElement(skin, CommonSkins.SkinScrollShaft, ScrollbarTrack, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollShaftVert, ScrollbarTrack, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollTouchBackground, ScrollbarTrack, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollTouchBackgroundVert, ScrollbarTrack, 14, 48);
        ApplySolidSkinElement(skin, CommonSkins.SkinScrollButton, ScrollbarTrack, 14, 48);

        LookAndFeelHelper.ForceDefaultLookAndFeelChanged();
    }

    private static void ApplySolidSkinElement(Skin skin, string elementName, Color color, int width, int height)
    {
        SkinElement? element = skin[elementName];
        if (element is null)
        {
            return;
        }

        element.Color.BackColor = color;
        element.Color.SolidImageCenterColor = color;
        element.Image.ImageCount = 1;
        element.Image.SvgPalettes.Clear();

#pragma warning disable CA2000 // Ownership of Bitmap is transferred to DevExpress SkinElement.
        Bitmap bmp = new(width, height);
#pragma warning restore CA2000
        using (Graphics g = Graphics.FromImage(bmp))
        using (SolidBrush brush = new(color))
        {
            g.FillRectangle(brush, 0, 0, width, height);
        }

        element.SetActualImage(bmp, true);
    }
}

