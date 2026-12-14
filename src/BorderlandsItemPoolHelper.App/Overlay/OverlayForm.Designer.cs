#nullable enable
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;

namespace BorderlandsItemPoolHelper.App.Overlay;

partial class OverlayForm
{
    private IContainer? components;
    private EchoPanelControl _rootFrame = null!;
    private EchoPanelControl _sideRail = null!;
    private LabelControl _lblRailTitle = null!;
    private LabelControl _lblLockBadge = null!;
    private Panel _bodyPanel = null!;
    private LabelControl _headerLabel = null!;
    private EchoPanelControl _gridFrame = null!;
    private GridControl _gridControl = null!;
    private GridView _gridView = null!;

    private void InitializeComponent()
    {
        components = new Container();
        _rootFrame = new EchoPanelControl();
        _sideRail = new EchoPanelControl();
        _lblRailTitle = new LabelControl();
        _lblLockBadge = new LabelControl();
        _bodyPanel = new Panel();
        _headerLabel = new LabelControl();
        _gridFrame = new EchoPanelControl();
        _gridControl = new GridControl();
        _gridView = new GridView();

        ((ISupportInitialize)_gridControl).BeginInit();
        ((ISupportInitialize)_gridView).BeginInit();
        _rootFrame.SuspendLayout();
        _sideRail.SuspendLayout();
        _bodyPanel.SuspendLayout();
        _gridFrame.SuspendLayout();
        SuspendLayout();

        _rootFrame.Dock = DockStyle.Fill;
        _rootFrame.Padding = new Padding(8, 12, 8, 8);
        _rootFrame.GradientTop = BorderlandsTheme.EchoCyan;
        _rootFrame.GradientBottom = BorderlandsTheme.EchoTeal;
        _rootFrame.ChamferSize = 14;
        _rootFrame.ShowTopAccentBar = true;
        _rootFrame.ShowScanlines = true;
        _rootFrame.Name = "_rootFrame";
        _rootFrame.MouseDown += OnDragSurfaceMouseDown;

        ConfigureSideRail();
        ConfigureBody();

        _rootFrame.Controls.Add(_bodyPanel);
        _rootFrame.Controls.Add(_sideRail);

        AutoScaleDimensions = new SizeF(6F, 13F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = BorderlandsTheme.EchoDarker;
        ClientSize = new Size(680, 290);
        Controls.Add(_rootFrame);
        Name = "OverlayForm";
        Text = "BORDERLANDS 2 // ECHO-NET OVERLAY";

        ((ISupportInitialize)_gridView).EndInit();
        ((ISupportInitialize)_gridControl).EndInit();
        _gridFrame.ResumeLayout(false);
        _bodyPanel.ResumeLayout(false);
        _sideRail.ResumeLayout(false);
        _rootFrame.ResumeLayout(false);
        ResumeLayout(false);
    }

    private void ConfigureSideRail()
    {
        _sideRail.Dock = DockStyle.Left;
        _sideRail.Width = 50;
        _sideRail.Padding = new Padding(4, 8, 4, 8);
        _sideRail.GradientTop = BorderlandsTheme.EchoTeal;
        _sideRail.GradientBottom = BorderlandsTheme.EchoDeep;
        _sideRail.ChamferSize = 8;
        _sideRail.ShowScanlines = false;
        _sideRail.Name = "_sideRail";
        _sideRail.MouseDown += OnDragSurfaceMouseDown;

        _lblRailTitle.Dock = DockStyle.Top;
        _lblRailTitle.Height = 28;
        _lblRailTitle.AutoSizeMode = LabelAutoSizeMode.None;
        _lblRailTitle.Text = "BL2";
        _lblRailTitle.Appearance.ForeColor = BorderlandsTheme.AccentYellow;
        _lblRailTitle.Appearance.Font = BorderlandsTheme.CreateDisplayFont(12F, FontStyle.Bold);
        _lblRailTitle.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _lblRailTitle.Appearance.Options.UseForeColor = true;
        _lblRailTitle.Appearance.Options.UseFont = true;
        _lblRailTitle.Name = "_lblRailTitle";
        _lblRailTitle.MouseDown += OnDragSurfaceMouseDown;

        _lblLockBadge.Dock = DockStyle.Bottom;
        _lblLockBadge.Height = 26;
        _lblLockBadge.AutoSizeMode = LabelAutoSizeMode.None;
        _lblLockBadge.Text = "LOCK";
        _lblLockBadge.Appearance.BackColor = BorderlandsTheme.AccentGold;
        _lblLockBadge.Appearance.ForeColor = BorderlandsTheme.TextOnYellow;
        _lblLockBadge.Appearance.Font = BorderlandsTheme.CreateDisplayFont(8.5F, FontStyle.Bold);
        _lblLockBadge.Appearance.TextOptions.HAlignment = HorzAlignment.Center;
        _lblLockBadge.Appearance.TextOptions.VAlignment = VertAlignment.Center;
        _lblLockBadge.Appearance.Options.UseBackColor = true;
        _lblLockBadge.Appearance.Options.UseForeColor = true;
        _lblLockBadge.Appearance.Options.UseFont = true;
        _lblLockBadge.Name = "_lblLockBadge";
        _lblLockBadge.MouseDown += OnDragSurfaceMouseDown;

        _sideRail.Controls.Add(_lblLockBadge);
        _sideRail.Controls.Add(_lblRailTitle);
    }

    private void ConfigureBody()
    {
        _bodyPanel.Dock = DockStyle.Fill;
        _bodyPanel.BackColor = Color.Transparent;
        _bodyPanel.Padding = new Padding(6, 0, 2, 2);
        _bodyPanel.Name = "_bodyPanel";

        _headerLabel.Dock = DockStyle.Top;
        _headerLabel.Height = 28;
        _headerLabel.AutoSizeMode = LabelAutoSizeMode.None;
        _headerLabel.Padding = new Padding(4, 2, 4, 2);
        _headerLabel.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        _headerLabel.Appearance.Font = BorderlandsTheme.CreateDisplayFont(11F, FontStyle.Bold);
        _headerLabel.Appearance.Options.UseForeColor = true;
        _headerLabel.Appearance.Options.UseFont = true;
        _headerLabel.Name = "_headerLabel";
        _headerLabel.Text = "ECHO-NET OVERLAY";
        _headerLabel.MouseDown += OnDragSurfaceMouseDown;

        _gridFrame.Dock = DockStyle.Fill;
        _gridFrame.Padding = new Padding(4);
        _gridFrame.GradientTop = BorderlandsTheme.EchoDeep;
        _gridFrame.GradientBottom = BorderlandsTheme.EchoDarker;
        _gridFrame.ChamferSize = 8;
        _gridFrame.ShowScanlines = false;
        _gridFrame.Name = "_gridFrame";

        _gridControl.Dock = DockStyle.Fill;
        _gridControl.MainView = _gridView;
        _gridControl.Name = "_gridControl";
        _gridControl.ViewCollection.AddRange(new BaseView[] { _gridView });

        _gridView.GridControl = _gridControl;
        _gridView.Name = "_gridView";
        _gridView.OptionsBehavior.Editable = false;
        _gridView.Columns.AddRange(
        [
            CreateColumn(nameof(OverlayRow.ItemName), "ITEM", 0),
            CreateColumn(nameof(OverlayRow.EnemyName), "ENEMY", 1),
            CreateColumn(nameof(OverlayRow.ChanceDisplay), "CHANCE", 2),
            CreateColumn(nameof(OverlayRow.Kills50), "50%", 3),
            CreateColumn(nameof(OverlayRow.Kills90), "90%", 4),
        ]);

        BorderlandsTheme.ApplyGridStyle(_gridControl, _gridView, compact: true);
        _gridView.RowCellStyle += OnGridViewRowCellStyle;

        _gridFrame.Controls.Add(_gridControl);
        _bodyPanel.Controls.Add(_gridFrame);
        _bodyPanel.Controls.Add(_headerLabel);
    }

    private static GridColumn CreateColumn(string fieldName, string caption, int visibleIndex)
    {
        return new GridColumn
        {
            FieldName = fieldName,
            Caption = caption,
            Visible = true,
            VisibleIndex = visibleIndex,
        };
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _viewModel.StateChanged -= OnViewModelStateChanged;
            _locationProvider.LocationChanged -= OnLocationChanged;
            _locationProvider.StatusChanged -= OnStatusChanged;
            UnregisterHotkeys();
            components?.Dispose();
        }

        base.Dispose(disposing);
    }
}
