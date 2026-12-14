#nullable enable
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using BorderlandsItemPoolHelper.App.Theme;
using DevExpress.Utils;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Repository;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;

namespace BorderlandsItemPoolHelper.App.Main;

partial class MainForm
{
    private IContainer? components;
    private EchoPanelControl _sideBar = null!;
    private LabelControl _lblBrand = null!;
    private SimpleButton _btnToggleOverlay = null!;
    private SimpleButton _btnToggleLock = null!;
    private CheckButton _btnLegendaryOnly = null!;
    private SimpleButton _btnRefresh = null!;
    private EchoPanelControl _statusCard = null!;
    private LabelControl _lblHookStatus = null!;
    private LabelControl _lblMapStatus = null!;
    private LabelControl _lblDropCount = null!;
    private LabelControl _lblTip = null!;
    private Panel _contentHost = null!;
    private EchoPanelControl _searchBar = null!;
    private TextEdit _txtSearch = null!;
    private SimpleButton _btnClearSearch = null!;
    private EchoPanelControl _gridFrame = null!;
    private GridControl _gridControl = null!;
    private GridView _gridView = null!;
    private RepositoryItemCheckEdit _huntCheckEdit = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _locationProvider.StatusChanged -= OnLocationStatusChanged;
            _locationProvider.LocationChanged -= OnLocationChanged;
            _overlayForm.VisibleChanged -= OnOverlayStateChanged;
            _overlayForm.ClickThroughChanged -= OnOverlayClickThroughChanged;
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new Container();
        _sideBar = new EchoPanelControl();
        _lblBrand = new LabelControl();
        _btnToggleOverlay = new SimpleButton();
        _btnToggleLock = new SimpleButton();
        _btnLegendaryOnly = new CheckButton();
        _btnRefresh = new SimpleButton();
        _statusCard = new EchoPanelControl();
        _lblHookStatus = new LabelControl();
        _lblMapStatus = new LabelControl();
        _lblDropCount = new LabelControl();
        _lblTip = new LabelControl();
        _contentHost = new Panel();
        _searchBar = new EchoPanelControl();
        _txtSearch = new TextEdit();
        _btnClearSearch = new SimpleButton();
        _gridFrame = new EchoPanelControl();
        _gridControl = new GridControl();
        _gridView = new GridView();
        _huntCheckEdit = new RepositoryItemCheckEdit();

        ((ISupportInitialize)_txtSearch.Properties).BeginInit();
        ((ISupportInitialize)_huntCheckEdit).BeginInit();
        ((ISupportInitialize)_gridControl).BeginInit();
        ((ISupportInitialize)_gridView).BeginInit();
        _sideBar.SuspendLayout();
        _statusCard.SuspendLayout();
        _contentHost.SuspendLayout();
        _searchBar.SuspendLayout();
        _gridFrame.SuspendLayout();
        SuspendLayout();

        ConfigureSidebar();
        ConfigureContentArea();

        AutoScaleDimensions = new SizeF(6F, 13F);
        AutoScaleMode = AutoScaleMode.Font;
        BackColor = BorderlandsTheme.EchoDarker;
        ClientSize = new Size(1180, 720);
        Padding = new Padding(8);
        Name = "MainForm";
        Text = "BORDERLANDS 2 // ECHO-NET LOOT POOLS";

        Controls.Add(_contentHost);
        Controls.Add(_sideBar);

        ((ISupportInitialize)_gridView).EndInit();
        ((ISupportInitialize)_gridControl).EndInit();
        ((ISupportInitialize)_huntCheckEdit).EndInit();
        ((ISupportInitialize)_txtSearch.Properties).EndInit();
        _gridFrame.ResumeLayout(false);
        _searchBar.ResumeLayout(false);
        _contentHost.ResumeLayout(false);
        _statusCard.ResumeLayout(false);
        _sideBar.ResumeLayout(false);
        ResumeLayout(false);
    }

    private void ConfigureSidebar()
    {
        _sideBar.Dock = DockStyle.Left;
        _sideBar.Width = 244;
        _sideBar.Padding = new Padding(14, 18, 14, 14);
        _sideBar.GradientTop = BorderlandsTheme.EchoCyan;
        _sideBar.GradientBottom = BorderlandsTheme.EchoTeal;
        _sideBar.ShowTopAccentBar = true;
        _sideBar.ChamferSize = 14;
        _sideBar.Name = "_sideBar";

        _lblBrand.Dock = DockStyle.Top;
        _lblBrand.Height = 54;
        _lblBrand.AutoSizeMode = LabelAutoSizeMode.None;
        _lblBrand.Text = "ECHO-NET\nLOOT POOLS";
        _lblBrand.Appearance.Font = BorderlandsTheme.CreateDisplayFont(15F, FontStyle.Bold);
        _lblBrand.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        _lblBrand.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _lblBrand.Appearance.Options.UseFont = true;
        _lblBrand.Appearance.Options.UseForeColor = true;
        _lblBrand.Name = "_lblBrand";

        ConfigureSideButton(_btnToggleOverlay, "TOGGLE OVERLAY [O]", highlighted: true);
        _btnToggleOverlay.Name = "_btnToggleOverlay";
        _btnToggleOverlay.Click += OnToggleOverlayClick;

        ConfigureSideButton(_btnToggleLock, "UNLOCK OVERLAY [L]", highlighted: true);
        _btnToggleLock.Name = "_btnToggleLock";
        _btnToggleLock.Click += OnToggleLockClick;

        _btnLegendaryOnly.Dock = DockStyle.Top;
        _btnLegendaryOnly.Height = 40;
        _btnLegendaryOnly.Text = "LEGENDARY+ ONLY";
        _btnLegendaryOnly.Checked = true;
        _btnLegendaryOnly.Name = "_btnLegendaryOnly";
        BorderlandsTheme.ApplyCheckButtonStyle(_btnLegendaryOnly);
        _btnLegendaryOnly.CheckedChanged += OnLegendaryOnlyChanged;

        ConfigureSideButton(_btnRefresh, "REFRESH POOLS", highlighted: false);
        _btnRefresh.Name = "_btnRefresh";
        _btnRefresh.Click += OnRefreshClick;

        ConfigureStatusCard();

        _sideBar.Controls.Add(_statusCard);
        _sideBar.Controls.Add(_btnRefresh);
        _sideBar.Controls.Add(CreateSpacer(10));
        _sideBar.Controls.Add(_btnLegendaryOnly);
        _sideBar.Controls.Add(CreateSpacer(10));
        _sideBar.Controls.Add(_btnToggleLock);
        _sideBar.Controls.Add(CreateSpacer(10));
        _sideBar.Controls.Add(_btnToggleOverlay);
        _sideBar.Controls.Add(CreateSpacer(12));
        _sideBar.Controls.Add(_lblBrand);
    }

    private void ConfigureStatusCard()
    {
        _statusCard.Dock = DockStyle.Bottom;
        _statusCard.Height = 152;
        _statusCard.Padding = new Padding(10);
        _statusCard.GradientTop = BorderlandsTheme.EchoDeep;
        _statusCard.GradientBottom = BorderlandsTheme.EchoDarker;
        _statusCard.ChamferSize = 10;
        _statusCard.ShowScanlines = false;
        _statusCard.Name = "_statusCard";

        _lblHookStatus.Dock = DockStyle.Top;
        _lblHookStatus.Height = 24;
        _lblHookStatus.AutoSizeMode = LabelAutoSizeMode.None;
        _lblHookStatus.Text = "HOOK: WAITING";
        _lblHookStatus.Appearance.ForeColor = BorderlandsTheme.AccentYellow;
        _lblHookStatus.Appearance.Font = BorderlandsTheme.CreateDisplayFont(10.5F, FontStyle.Bold);
        _lblHookStatus.Appearance.Options.UseForeColor = true;
        _lblHookStatus.Appearance.Options.UseFont = true;
        _lblHookStatus.Name = "_lblHookStatus";

        _lblMapStatus.Dock = DockStyle.Top;
        _lblMapStatus.Height = 24;
        _lblMapStatus.AutoSizeMode = LabelAutoSizeMode.None;
        _lblMapStatus.Text = "MAP: MAIN MENU";
        _lblMapStatus.Appearance.ForeColor = BorderlandsTheme.TextPrimary;
        _lblMapStatus.Appearance.Font = BorderlandsTheme.CreateBodyFont(9F, FontStyle.Bold);
        _lblMapStatus.Appearance.Options.UseForeColor = true;
        _lblMapStatus.Appearance.Options.UseFont = true;
        _lblMapStatus.Name = "_lblMapStatus";

        _lblDropCount.Dock = DockStyle.Top;
        _lblDropCount.Height = 22;
        _lblDropCount.AutoSizeMode = LabelAutoSizeMode.None;
        _lblDropCount.Text = "0 DROPS LOADED";
        _lblDropCount.Appearance.ForeColor = BorderlandsTheme.TextMuted;
        _lblDropCount.Appearance.Font = BorderlandsTheme.CreateBodyFont(8.5F);
        _lblDropCount.Appearance.Options.UseForeColor = true;
        _lblDropCount.Appearance.Options.UseFont = true;
        _lblDropCount.Name = "_lblDropCount";

        _lblTip.Dock = DockStyle.Fill;
        _lblTip.AutoSizeMode = LabelAutoSizeMode.None;
        _lblTip.Text = "Run BL2 in Windowed or Borderless. Ctrl+Shift+O overlay, Ctrl+Shift+L lock.";
        _lblTip.Appearance.ForeColor = BorderlandsTheme.TextMuted;
        _lblTip.Appearance.Font = BorderlandsTheme.CreateBodyFont(8F);
        _lblTip.Appearance.TextOptions.WordWrap = WordWrap.Wrap;
        _lblTip.Appearance.Options.UseForeColor = true;
        _lblTip.Appearance.Options.UseFont = true;
        _lblTip.Name = "_lblTip";

        _statusCard.Controls.Add(_lblTip);
        _statusCard.Controls.Add(_lblDropCount);
        _statusCard.Controls.Add(_lblMapStatus);
        _statusCard.Controls.Add(_lblHookStatus);
    }

    private void ConfigureContentArea()
    {
        _contentHost.Dock = DockStyle.Fill;
        _contentHost.BackColor = BorderlandsTheme.EchoDarker;
        _contentHost.Padding = new Padding(10, 0, 0, 0);
        _contentHost.Name = "_contentHost";

        _searchBar.Dock = DockStyle.Top;
        _searchBar.Height = 54;
        _searchBar.Padding = new Padding(14, 11, 14, 11);
        _searchBar.GradientTop = BorderlandsTheme.EchoCyan;
        _searchBar.GradientBottom = BorderlandsTheme.EchoTeal;
        _searchBar.ChamferSize = 10;
        _searchBar.Name = "_searchBar";

        _txtSearch.Dock = DockStyle.Fill;
        _txtSearch.Name = "_txtSearch";
        BorderlandsTheme.ApplyTextEditStyle(_txtSearch, "SEARCH ITEM, ENEMY, OR LOCATION...");
        _txtSearch.EditValueChanged += OnSearchTextChanged;

        _btnClearSearch.Dock = DockStyle.Right;
        _btnClearSearch.Width = 84;
        _btnClearSearch.Text = "CLEAR";
        _btnClearSearch.Name = "_btnClearSearch";
        BorderlandsTheme.ApplyButtonStyle(_btnClearSearch, highlighted: false);
        _btnClearSearch.Click += OnClearSearchClick;

        Panel searchSpacer = new() { Dock = DockStyle.Right, Width = 8, BackColor = Color.Transparent };
        _searchBar.Controls.Add(_txtSearch);
        _searchBar.Controls.Add(searchSpacer);
        _searchBar.Controls.Add(_btnClearSearch);

        _gridFrame.Dock = DockStyle.Fill;
        _gridFrame.Padding = new Padding(8);
        _gridFrame.GradientTop = BorderlandsTheme.EchoTeal;
        _gridFrame.GradientBottom = BorderlandsTheme.EchoDeep;
        _gridFrame.ChamferSize = 12;
        _gridFrame.ShowScanlines = false;
        _gridFrame.Name = "_gridFrame";

        ConfigureGrid();
        _gridFrame.Controls.Add(_gridControl);

        _contentHost.Controls.Add(_gridFrame);
        _contentHost.Controls.Add(CreateSpacer(10));
        _contentHost.Controls.Add(_searchBar);
    }

    private void ConfigureGrid()
    {
        _gridControl.Dock = DockStyle.Fill;
        _gridControl.MainView = _gridView;
        _gridControl.Name = "_gridControl";
        _gridControl.RepositoryItems.Add(_huntCheckEdit);
        _gridControl.ViewCollection.AddRange(new BaseView[] { _gridView });

        _huntCheckEdit.Name = "_huntCheckEdit";
        _huntCheckEdit.EditValueChanged += OnHuntCheckEditValueChanged;

        GridColumn colHunt = CreateColumn(nameof(MainGridRow.IsHuntTarget), "HUNT", 0, allowEdit: true, width: 58);
        colHunt.ColumnEdit = _huntCheckEdit;

        _gridView.GridControl = _gridControl;
        _gridView.Name = "_gridView";
        _gridView.Columns.AddRange(
        [
            colHunt,
            CreateColumn(nameof(MainGridRow.ItemName), "ITEM", 1, allowEdit: false, width: 210),
            CreateColumn(nameof(MainGridRow.Rarity), "RARITY", 2, allowEdit: false, width: 100),
            CreateColumn(nameof(MainGridRow.ItemType), "TYPE", 3, allowEdit: false, width: 95),
            CreateColumn(nameof(MainGridRow.EnemyName), "ENEMY", 4, allowEdit: false, width: 185),
            CreateColumn(nameof(MainGridRow.LocationName), "LOCATION", 5, allowEdit: false, width: 175),
            CreateColumn(nameof(MainGridRow.ChanceDisplay), "CHANCE", 6, allowEdit: false, width: 82),
            CreateColumn(nameof(MainGridRow.Kills50), "50%", 7, allowEdit: false, width: 56),
            CreateColumn(nameof(MainGridRow.Kills90), "90%", 8, allowEdit: false, width: 56),
            CreateColumn(nameof(MainGridRow.Verification), "STATUS", 9, allowEdit: false, width: 115),
        ]);

        BorderlandsTheme.ApplyGridStyle(_gridControl, _gridView, compact: false);
        _gridView.CellValueChanged += OnGridCellValueChanged;
        _gridView.RowCellStyle += OnGridViewRowCellStyle;
    }

    private static void ConfigureSideButton(SimpleButton button, string text, bool highlighted)
    {
        button.Dock = DockStyle.Top;
        button.Height = 40;
        button.Text = text;
        BorderlandsTheme.ApplyButtonStyle(button, highlighted);
    }

    private static Panel CreateSpacer(int height) =>
        new() { Dock = DockStyle.Top, Height = height, BackColor = Color.Transparent };

    private static GridColumn CreateColumn(string fieldName, string caption, int visibleIndex, bool allowEdit, int width)
    {
        var col = new GridColumn
        {
            FieldName = fieldName,
            Caption = caption,
            Visible = true,
            VisibleIndex = visibleIndex,
            Width = width,
        };
        col.OptionsColumn.AllowEdit = allowEdit;
        return col;
    }
}
