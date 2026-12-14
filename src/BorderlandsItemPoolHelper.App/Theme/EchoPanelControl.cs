using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraEditors.Controls;

namespace BorderlandsItemPoolHelper.App.Theme;

public sealed class EchoPanelControl : PanelControl
{
    private const int ScanlineSpacing = 4;
    private const int ScanlineAlpha = 18;
    private const float BevelPenWidth = 1F;
    private const float OuterPenWidth = 2F;
    private const int AccentBarHeight = 3;
    private const int AccentBarOffset = 4;
    private const int BevelInset = 3;

    public EchoPanelControl()
    {
        BorderStyle = BorderStyles.NoBorder;
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint
            | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw
            | ControlStyles.UserPaint,
            true);
        BackColor = BorderlandsTheme.EchoTeal;
    }

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color GradientTop { get; set; } = BorderlandsTheme.EchoCyan;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color GradientBottom { get; set; } = BorderlandsTheme.EchoTeal;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color OuterBorderColor { get; set; } = BorderlandsTheme.EchoBorderDark;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color InnerBevelColor { get; set; } = BorderlandsTheme.EchoBevelLight;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int ChamferSize { get; set; } = 12;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowScanlines { get; set; } = true;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public bool ShowTopAccentBar { get; set; }

    protected override void OnPaint(PaintEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);

        if (Width <= 4 || Height <= 4)
        {
            base.OnPaint(e);
            return;
        }

        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        Color cornerColor = Parent?.BackColor ?? BorderlandsTheme.EchoDarker;
        using (SolidBrush cornerBrush = new(cornerColor))
        {
            g.FillRectangle(cornerBrush, ClientRectangle);
        }

        Rectangle outerRect = new(1, 1, Width - 3, Height - 3);
        using GraphicsPath outerPath = BorderlandsTheme.CreateChamferedPath(outerRect, ChamferSize);

        FillGradient(g, outerPath);

        if (ShowScanlines)
        {
            DrawScanlines(g, outerPath);
        }

        if (ShowTopAccentBar)
        {
            DrawTopAccentBar(g);
        }

        if (Width > 8 && Height > 8)
        {
            using GraphicsPath innerPath = BorderlandsTheme.CreateChamferedPath(
                new Rectangle(BevelInset, BevelInset, Width - 7, Height - 7),
                Math.Max(0, ChamferSize - 2));
            using Pen bevelPen = new(Color.FromArgb(140, InnerBevelColor), BevelPenWidth);
            g.DrawPath(bevelPen, innerPath);
        }

        using Pen outerPen = new(OuterBorderColor, OuterPenWidth);
        g.DrawPath(outerPen, outerPath);
    }

    private void FillGradient(Graphics g, GraphicsPath path)
    {
        Rectangle bounds = ClientRectangle;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        using LinearGradientBrush brush = new(
            bounds,
            GradientTop,
            GradientBottom,
            LinearGradientMode.Vertical);
        g.FillPath(brush, path);
    }

    private void DrawScanlines(Graphics g, GraphicsPath clipPath)
    {
        GraphicsState state = g.Save();
        try
        {
            g.SetClip(clipPath, CombineMode.Intersect);
            using Pen scanPen = new(Color.FromArgb(ScanlineAlpha, 255, 255, 255), 1F);
            for (int y = ScanlineSpacing; y < Height; y += ScanlineSpacing)
            {
                g.DrawLine(scanPen, 0, y, Width, y);
            }
        }
        finally
        {
            g.Restore(state);
        }
    }

    private void DrawTopAccentBar(Graphics g)
    {
        int left = ChamferSize + AccentBarOffset;
        int right = Width - ChamferSize - AccentBarOffset;
        int width = right - left;
        if (width <= 0)
        {
            return;
        }

        int top = 6;
        using SolidBrush accentBrush = new(BorderlandsTheme.AccentYellow);
        g.FillRectangle(accentBrush, left, top, width, AccentBarHeight);
    }
}

