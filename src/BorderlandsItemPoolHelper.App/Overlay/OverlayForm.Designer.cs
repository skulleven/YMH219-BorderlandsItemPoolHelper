#nullable enable
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid;
using DevExpress.XtraGrid.Columns;
using DevExpress.XtraGrid.Views.Base;
using DevExpress.XtraGrid.Views.Grid;

namespace BorderlandsItemPoolHelper.App.Overlay;

partial class OverlayForm
{
    private IContainer? components;
    private LabelControl _headerLabel = null!;
    private GridControl _gridControl = null!;
    private GridView _gridView = null!;

    private void InitializeComponent()
    {
        components = new Container();
        _headerLabel = new LabelControl();
        _gridControl = new GridControl();
        _gridView = new GridView();
        ((ISupportInitialize)_gridControl).BeginInit();
        ((ISupportInitialize)_gridView).BeginInit();
        SuspendLayout();

        _headerLabel.Dock = DockStyle.Top;
        _headerLabel.AutoSizeMode = LabelAutoSizeMode.None;
        _headerLabel.Height = 28;
        _headerLabel.Padding = new Padding(8, 4, 8, 4);
        _headerLabel.Appearance.Font = new Font("Segoe UI", 10F, FontStyle.Bold);
        _headerLabel.Appearance.Options.UseFont = true;
        _headerLabel.Name = "_headerLabel";
        _headerLabel.Text = "Overlay";

        _gridControl.Dock = DockStyle.Fill;
        _gridControl.MainView = _gridView;
        _gridControl.Name = "_gridControl";
        _gridControl.ViewCollection.AddRange(new BaseView[] { _gridView });

        _gridView.GridControl = _gridControl;
        _gridView.Name = "_gridView";
        _gridView.OptionsBehavior.Editable = false;
        _gridView.OptionsView.ShowGroupPanel = false;
        _gridView.OptionsView.ShowIndicator = false;
        _gridView.OptionsSelection.EnableAppearanceFocusedCell = false;
        _gridView.Columns.AddRange(
        [
            CreateColumn("ItemName", "Item", 0),
            CreateColumn("EnemyName", "Enemy", 1),
            CreateColumn("ChanceDisplay", "Chance/Kill", 2),
            CreateColumn("Kills50", "Kills 50%", 3),
            CreateColumn("Kills90", "Kills 90%", 4),
        ]);
        _gridView.RowStyle += OnGridViewRowStyle;

        AutoScaleDimensions = new SizeF(6F, 13F);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(640, 260);
        Controls.Add(_gridControl);
        Controls.Add(_headerLabel);
        Name = "OverlayForm";
        Text = "Borderlands 2 Loot Overlay";

        ((ISupportInitialize)_gridControl).EndInit();
        ((ISupportInitialize)_gridView).EndInit();
        ResumeLayout(false);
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

