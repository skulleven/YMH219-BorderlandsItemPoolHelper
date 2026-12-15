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
using DevExpress.XtraTab;

namespace BorderlandsItemPoolHelper.App.Main;

partial class MainForm
{
    private IContainer? components;
    private EchoPanelControl _sideBar = null!;
    private LabelControl _lblBrand = null!;
    private SimpleButton _btnToggleOverlay = null!;
    private SimpleButton _btnToggleLock = null!;
    private SimpleButton _btnRefresh = null!;
    private EchoPanelControl _statusCard = null!;
    private LabelControl _lblHookStatus = null!;
    private LabelControl _lblMapStatus = null!;
    private LabelControl _lblDropCount = null!;
    private LabelControl _lblTip = null!;
    private Panel _contentHost = null!;
    private XtraTabControl _tabControl = null!;
    private XtraTabPage _tabLootPools = null!;
    private XtraTabPage _tabChat = null!;
    private XtraTabPage _tabSettings = null!;
    private EchoPanelControl _searchBar = null!;
    private TableLayoutPanel _searchLayout = null!;
    private TextEdit _txtItemSearch = null!;
    private TextEdit _txtLocationSearch = null!;
    private ComboBoxEdit _cmbRarity = null!;
    private ComboBoxEdit _cmbDlc = null!;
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
        _btnRefresh = new SimpleButton();
        _statusCard = new EchoPanelControl();
        _lblHookStatus = new LabelControl();
        _lblMapStatus = new LabelControl();
        _lblDropCount = new LabelControl();
        _lblTip = new LabelControl();
        _contentHost = new Panel();
        _tabControl = new XtraTabControl();
        _tabLootPools = new XtraTabPage();
        _tabChat = new XtraTabPage();
        _tabSettings = new XtraTabPage();
        _searchBar = new EchoPanelControl();
        _searchLayout = new TableLayoutPanel();
        _txtItemSearch = new TextEdit();
        _txtLocationSearch = new TextEdit();
        _cmbRarity = new ComboBoxEdit();
        _cmbDlc = new ComboBoxEdit();
        _btnClearSearch = new SimpleButton();
        _gridFrame = new EchoPanelControl();
        _gridControl = new GridControl();
        _gridView = new GridView();
        _huntCheckEdit = new RepositoryItemCheckEdit();

        ((ISupportInitialize)_txtItemSearch.Properties).BeginInit();
        ((ISupportInitialize)_txtLocationSearch.Properties).BeginInit();
        ((ISupportInitialize)_cmbRarity.Properties).BeginInit();
        ((ISupportInitialize)_cmbDlc.Properties).BeginInit();
        ((ISupportInitialize)_huntCheckEdit).BeginInit();
        ((ISupportInitialize)_gridControl).BeginInit();
        ((ISupportInitialize)_gridView).BeginInit();
        ((ISupportInitialize)_tabControl).BeginInit();
        _tabControl.SuspendLayout();
        _tabLootPools.SuspendLayout();
        _tabChat.SuspendLayout();
        _tabSettings.SuspendLayout();
        _sideBar.SuspendLayout();
        _statusCard.SuspendLayout();
        _contentHost.SuspendLayout();
        _searchBar.SuspendLayout();
        _searchLayout.SuspendLayout();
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
        ((ISupportInitialize)_tabControl).EndInit();
        _tabSettings.ResumeLayout(false);
        _tabChat.ResumeLayout(false);
        _tabLootPools.ResumeLayout(false);
        _tabControl.ResumeLayout(false);
        ((ISupportInitialize)_huntCheckEdit).EndInit();
        ((ISupportInitialize)_cmbDlc.Properties).EndInit();
        ((ISupportInitialize)_cmbRarity.Properties).EndInit();
        ((ISupportInitialize)_txtLocationSearch.Properties).EndInit();
        ((ISupportInitialize)_txtItemSearch.Properties).EndInit();
        _gridFrame.ResumeLayout(false);
        _searchLayout.ResumeLayout(false);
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

        ConfigureSideButton(_btnRefresh, "REFRESH POOLS", highlighted: false);
        _btnRefresh.Name = "_btnRefresh";
        _btnRefresh.Click += OnRefreshClick;

        ConfigureStatusCard();

        _sideBar.Controls.Add(_statusCard);
        _sideBar.Controls.Add(_btnRefresh);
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
        _searchBar.Height = 96;
        _searchBar.Padding = new Padding(12, 8, 12, 8);
        _searchBar.GradientTop = BorderlandsTheme.EchoCyan;
        _searchBar.GradientBottom = BorderlandsTheme.EchoTeal;
        _searchBar.ChamferSize = 10;
        _searchBar.Name = "_searchBar";

        _searchLayout.Dock = DockStyle.Fill;
        _searchLayout.BackColor = Color.Transparent;
        _searchLayout.ColumnCount = 3;
        _searchLayout.RowCount = 2;
        _searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        _searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50F));
        _searchLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 88F));
        _searchLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _searchLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 50F));
        _searchLayout.Name = "_searchLayout";

        _txtItemSearch.Dock = DockStyle.Fill;
        _txtItemSearch.Margin = new Padding(0, 0, 8, 4);
        _txtItemSearch.Name = "_txtItemSearch";
        BorderlandsTheme.ApplyTextEditStyle(_txtItemSearch, "ITEM NAME...");
        _txtItemSearch.EditValueChanged += OnFilterChanged;

        _txtLocationSearch.Dock = DockStyle.Fill;
        _txtLocationSearch.Margin = new Padding(0, 0, 8, 4);
        _txtLocationSearch.Name = "_txtLocationSearch";
        BorderlandsTheme.ApplyTextEditStyle(_txtLocationSearch, "LOCATION NAME...");
        _txtLocationSearch.EditValueChanged += OnFilterChanged;

        _cmbRarity.Dock = DockStyle.Fill;
        _cmbRarity.Margin = new Padding(0, 4, 8, 0);
        _cmbRarity.Name = "_cmbRarity";
        BorderlandsTheme.ApplyComboBoxStyle(_cmbRarity);
        _cmbRarity.SelectedIndexChanged += OnFilterChanged;

        _cmbDlc.Dock = DockStyle.Fill;
        _cmbDlc.Margin = new Padding(0, 4, 8, 0);
        _cmbDlc.Name = "_cmbDlc";
        BorderlandsTheme.ApplyComboBoxStyle(_cmbDlc);
        _cmbDlc.SelectedIndexChanged += OnFilterChanged;

        _btnClearSearch.Dock = DockStyle.Fill;
        _btnClearSearch.Margin = new Padding(0, 2, 0, 2);
        _btnClearSearch.Text = "CLEAR";
        _btnClearSearch.Name = "_btnClearSearch";
        BorderlandsTheme.ApplyButtonStyle(_btnClearSearch, highlighted: false);
        _btnClearSearch.Click += OnClearSearchClick;

        _searchLayout.Controls.Add(_txtItemSearch, 0, 0);
        _searchLayout.Controls.Add(_txtLocationSearch, 1, 0);
        _searchLayout.Controls.Add(_btnClearSearch, 2, 0);
        _searchLayout.SetRowSpan(_btnClearSearch, 2);
        _searchLayout.Controls.Add(_cmbRarity, 0, 1);
        _searchLayout.Controls.Add(_cmbDlc, 1, 1);
        _searchBar.Controls.Add(_searchLayout);

        _gridFrame.Dock = DockStyle.Fill;
        _gridFrame.Padding = new Padding(8);
        _gridFrame.GradientTop = BorderlandsTheme.EchoTeal;
        _gridFrame.GradientBottom = BorderlandsTheme.EchoDeep;
        _gridFrame.ChamferSize = 12;
        _gridFrame.ShowScanlines = false;
        _gridFrame.Name = "_gridFrame";

        ConfigureGrid();
        _gridFrame.Controls.Add(_gridControl);

        _tabControl.Dock = DockStyle.Fill;
        _tabControl.Name = "_tabControl";
        BorderlandsTheme.ApplyTabControlStyle(_tabControl);

        _tabLootPools.Name = "_tabLootPools";
        _tabLootPools.Text = "LOOT POOLS";
        _tabLootPools.Padding = new Padding(0, 8, 0, 0);
        _tabLootPools.Controls.Add(_gridFrame);
        _tabLootPools.Controls.Add(CreateSpacer(10));
        _tabLootPools.Controls.Add(_searchBar);

        _tabChat.Name = "_tabChat";
        _tabChat.Text = "ECHO-AI CHAT";
        _tabChat.Padding = new Padding(0, 8, 0, 0);
        _tabChat.Controls.Add(_chatTabControl);

        _tabSettings.Name = "_tabSettings";
        _tabSettings.Text = "SETTINGS";
        _tabSettings.Padding = new Padding(0, 8, 0, 0);
        _tabSettings.Controls.Add(_settingsTabControl);

        _tabControl.TabPages.AddRange([_tabLootPools, _tabChat, _tabSettings]);
        _tabControl.SelectedTabPage = _tabLootPools;
        _contentHost.Controls.Add(_tabControl);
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
