#nullable enable
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraBars;
using DevExpress.XtraBars.Ribbon;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;

namespace BorderlandsItemPoolHelper.App.Main;

partial class MainForm
{
    private IContainer? components;
    private RibbonControl _ribbon = null!;
    private RibbonPage _pageLootPools = null!;
    private RibbonPageGroup _groupOverlayFilters = null!;
    private BarButtonItem _btnToggleOverlay = null!;
    private BarButtonItem _btnToggleLock = null!;
    private BarButtonItem _btnLegendaryOnly = null!;
    private BarButtonItem _btnRefresh = null!;
    private RibbonStatusBar _statusBar = null!;
    private BarStaticItem _statusHookItem = null!;
    private BarStaticItem _statusTipItem = null!;
    private GridControl _gridControl = null!;
    private GridView _gridView = null!;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _locationProvider.StatusChanged -= OnLocationStatusChanged;
            _locationProvider.LocationChanged -= OnLocationChanged;
            components?.Dispose();
        }

        base.Dispose(disposing);
    }

    private void InitializeComponent()
    {
        components = new Container();
        _ribbon = new RibbonControl();
        _pageLootPools = new RibbonPage("Loot Pools");
        _groupOverlayFilters = new RibbonPageGroup("Overlay & Filters");
        _btnToggleOverlay = new BarButtonItem();
        _btnToggleLock = new BarButtonItem();
        _btnLegendaryOnly = new BarButtonItem();
        _btnRefresh = new BarButtonItem();
        _statusBar = new RibbonStatusBar();
        _statusHookItem = new BarStaticItem();
        _statusTipItem = new BarStaticItem();
        _gridControl = new GridControl();
        _gridView = new GridView();
        ((ISupportInitialize)_ribbon).BeginInit();
        ((ISupportInitialize)_gridControl).BeginInit();
        ((ISupportInitialize)_gridView).BeginInit();
        SuspendLayout();

        _btnToggleOverlay.Caption = "Toggle Overlay (Ctrl+Shift+O)";
        _btnToggleOverlay.Id = 1;
        _btnToggleOverlay.Name = "_btnToggleOverlay";
        _btnToggleOverlay.ItemClick += OnToggleOverlayItemClick;

        _btnToggleLock.Caption = "Toggle Click-Through (Ctrl+Shift+L)";
        _btnToggleLock.Id = 2;
        _btnToggleLock.Name = "_btnToggleLock";
        _btnToggleLock.ItemClick += OnToggleLockItemClick;

        _btnLegendaryOnly.Caption = "Legendary+ Only";
        _btnLegendaryOnly.Id = 3;
        _btnLegendaryOnly.Name = "_btnLegendaryOnly";
        _btnLegendaryOnly.ButtonStyle = BarButtonStyle.Check;
        _btnLegendaryOnly.Down = true;
        _btnLegendaryOnly.ItemClick += OnLegendaryOnlyItemClick;

        _btnRefresh.Caption = "Refresh";
        _btnRefresh.Id = 4;
        _btnRefresh.Name = "_btnRefresh";
        _btnRefresh.ItemClick += OnRefreshItemClick;

        _statusHookItem.Caption = "Hook: WaitingForProcess";
        _statusHookItem.Id = 5;
        _statusHookItem.Name = "_statusHookItem";

        _statusTipItem.Caption = "Ready";
        _statusTipItem.Id = 6;
        _statusTipItem.Name = "_statusTipItem";

        _groupOverlayFilters.ItemLinks.Add(_btnToggleOverlay);
        _groupOverlayFilters.ItemLinks.Add(_btnToggleLock);
        _groupOverlayFilters.ItemLinks.Add(_btnLegendaryOnly);
        _groupOverlayFilters.ItemLinks.Add(_btnRefresh);
        _pageLootPools.Groups.Add(_groupOverlayFilters);

        _ribbon.Items.AddRange(new BarItem[]
        {
            _btnToggleOverlay,
            _btnToggleLock,
            _btnLegendaryOnly,
            _btnRefresh,
            _statusHookItem,
            _statusTipItem,
        });
        _ribbon.Pages.Add(_pageLootPools);
        _ribbon.StatusBar = _statusBar;

        _statusBar.ItemLinks.Add(_statusHookItem);
        _statusBar.ItemLinks.Add(_statusTipItem);
        _statusBar.Ribbon = _ribbon;

        ConfigureGrid();

        AutoScaleDimensions = new SizeF(6F, 13F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(1080, 680);
        Controls.Add(_gridControl);
        Controls.Add(_statusBar);
        Controls.Add(_ribbon);
        Ribbon = _ribbon;
        StatusBar = _statusBar;
        Name = "MainForm";
        Text = "Borderlands 2 Item Pool Helper";

        ((ISupportInitialize)_ribbon).EndInit();
        ((ISupportInitialize)_gridControl).EndInit();
        ((ISupportInitialize)_gridView).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }

    private void ConfigureGrid()
    {
        _gridControl.Dock = DockStyle.Fill;
        _gridControl.MainView = _gridView;
        _gridControl.Name = "_gridControl";
        _gridControl.ViewCollection.AddRange(new BaseView[] { _gridView });

        _gridView.GridControl = _gridControl;
        _gridView.Name = "_gridView";
        _gridView.OptionsView.ShowGroupPanel = false;
        _gridView.OptionsFind.AlwaysVisible = true;
        _gridView.Columns.AddRange(
        [
            CreateColumn(nameof(MainGridRow.IsHuntTarget), "Hunt", 0, allowEdit: true),
            CreateColumn(nameof(MainGridRow.ItemName), "Item", 1, allowEdit: false),
            CreateColumn(nameof(MainGridRow.Rarity), "Rarity", 2, allowEdit: false),
            CreateColumn(nameof(MainGridRow.ItemType), "Type", 3, allowEdit: false),
            CreateColumn(nameof(MainGridRow.EnemyName), "Enemy", 4, allowEdit: false),
            CreateColumn(nameof(MainGridRow.LocationName), "Location", 5, allowEdit: false),
            CreateColumn(nameof(MainGridRow.ChanceDisplay), "Chance/Kill", 6, allowEdit: false),
            CreateColumn(nameof(MainGridRow.Kills50), "Kills 50%", 7, allowEdit: false),
            CreateColumn(nameof(MainGridRow.Kills90), "Kills 90%", 8, allowEdit: false),
            CreateColumn(nameof(MainGridRow.Verification), "Verification", 9, allowEdit: false),
        ]);
        _gridView.CellValueChanged += OnGridCellValueChanged;
    }

    private static GridColumn CreateColumn(string fieldName, string caption, int visibleIndex, bool allowEdit)
    {
        var col = new GridColumn
        {
            FieldName = fieldName,
            Caption = caption,
            Visible = true,
            VisibleIndex = visibleIndex,
        };
        col.OptionsColumn.AllowEdit = allowEdit;
        return col;
    }
}

