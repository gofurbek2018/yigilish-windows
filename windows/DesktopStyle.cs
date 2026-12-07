using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Reflection;
using System.Windows.Forms;

internal static class DesktopStyle
{
    internal static readonly Color Background = Color.FromArgb(16, 22, 18);
    internal static readonly Color Surface = Color.FromArgb(26, 35, 29);
    internal static readonly Color Field = Color.FromArgb(19, 28, 22);
    internal static readonly Color Border = Color.FromArgb(63, 82, 67);
    internal static readonly Color Text = Color.FromArgb(238, 245, 235);
    internal static readonly Color Muted = Color.FromArgb(173, 189, 175);
    internal static readonly Color Accent = Color.FromArgb(208, 245, 168);

    internal static GraphicsPath Outline(Rectangle bounds, int radius)
    {
        int d = Math.Min(radius * 2, Math.Min(bounds.Width, bounds.Height));
        var path = new GraphicsPath();
        if (d <= 0) return path;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static Label Label(string text, float size, Color color, bool strong = false)
    {
        return new Label {
            Text = text, AutoSize = true, ForeColor = color,
            Font = new Font(strong ? "Segoe UI Semibold" : "Segoe UI", size),
            UseMnemonic = false
        };
    }

    internal sealed class SurfacePanel : Panel
    {
        private readonly Color fill;
        private readonly int radius;

        internal SurfacePanel(Color fill, int radius)
        {
            this.fill = fill;
            this.radius = radius;
            BackColor = fill;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? Background : Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Outline(bounds, radius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Border))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class ActionButton : Button
    {
        private readonly bool primary;
        private bool hover;

        internal ActionButton(string text, int width, bool primary)
        {
            this.primary = primary;
            Text = text;
            Width = width;
            Height = 42;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Font = new Font("Segoe UI Semibold", 10);
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnParentChanged(EventArgs e)
        {
            base.OnParentChanged(e);
            BackColor = Parent == null ? Background : Parent.BackColor;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var fill = primary
                ? (hover ? Color.FromArgb(232, 255, 211) : Accent)
                : (hover ? Color.FromArgb(53, 73, 57) : Color.FromArgb(39, 53, 43));
            if (!Enabled) fill = Surface;
            var ink = Enabled ? (primary ? Field : DesktopStyle.Text) : Muted;
            using (var path = Outline(new Rectangle(1, 1, Width - 3, Height - 3), 10))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Focused ? Accent : Border, Focused ? 2f : 1f))
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                e.Graphics.FillPath(brush, path);
                if (!primary || Focused) e.Graphics.DrawPath(pen, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal sealed class MeetingCover : Control
    {
        private readonly Bitmap photo;

        internal MeetingCover()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.Selectable, false);
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("cover.jpg"))
            using (var original = Image.FromStream(stream))
                photo = new Bitmap(original);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var destination = new Rectangle(0, 0, Width - 1, Height - 1);
            if (destination.Width < 1 || destination.Height < 1) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (var shape = Outline(destination, 24))
            {
                var state = e.Graphics.Save();
                e.Graphics.SetClip(shape);
                float scale = Math.Max((float)Width / photo.Width, (float)Height / photo.Height);
                float w = photo.Width * scale;
                float h = photo.Height * scale;
                e.Graphics.DrawImage(photo, (Width - w) / 2, (Height - h) / 2, w, h);
                var fade = new Rectangle(0, Height * 2 / 3, Width, Height / 3 + 1);
                using (var gradient = new LinearGradientBrush(fade, Color.Transparent, Color.FromArgb(210, Background), 90f))
                    e.Graphics.FillRectangle(gradient, fade);
                e.Graphics.Restore(state);
                using (var outline = new Pen(Border))
                    e.Graphics.DrawPath(outline, shape);
            }
            using (var title = new Font("Segoe UI Semibold", 17))
            {
                var caption = new Rectangle(20, Height - 58, Math.Max(0, Width - 40), 40);
                TextRenderer.DrawText(e.Graphics, "Video uchrashuv", title, caption, DesktopStyle.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && photo != null) photo.Dispose();
            base.Dispose(disposing);
        }
    }
}
