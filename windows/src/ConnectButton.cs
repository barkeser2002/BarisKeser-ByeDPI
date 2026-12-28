using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ByeDPI.Windows
{
    /// <summary>Round connect button, drawn like the Android app's main button.</summary>
    internal sealed class ConnectButton : Control
    {
        private bool connected, hover, down;

        public ConnectButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            TabStop = true;
        }

        public bool Connected
        {
            get => connected;
            set { connected = value; Invalidate(); }
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys k) => k == Keys.Space || k == Keys.Enter || base.IsInputKey(k);

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(EventArgs.Empty);
            base.OnKeyUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            int size = Math.Min(Width, Height) - 4;
            var outer = new Rectangle((Width - size) / 2, (Height - size) / 2, size, size);
            float ring = Math.Max(3f, size / 60f);

            Color ringColor = connected ? Theme.Green : Theme.Line;
            using (var p = new Pen(ringColor, ring))
                g.DrawEllipse(p, outer.X + ring, outer.Y + ring, outer.Width - 2 * ring, outer.Height - 2 * ring);

            int inset = (int)(size * 0.12f);
            var inner = Rectangle.Inflate(outer, -inset, -inset);
            Color fill = connected ? Theme.Surface : Theme.Red;
            if (hover) fill = ControlPaint.Light(fill, connected ? 0.15f : 0.08f);
            if (down) fill = ControlPaint.Dark(fill, 0.05f);
            using (var b = new SolidBrush(fill)) g.FillEllipse(b, inner);
            if (connected)
                using (var p = new Pen(Theme.Line, 1.5f)) g.DrawEllipse(p, inner);

            if (Focused && ShowFocusCues)
                using (var p = new Pen(Theme.Brass, 2f) { DashStyle = DashStyle.Dot })
                    g.DrawEllipse(p, Rectangle.Inflate(inner, 4, 4));

            using (var f = new Font("Segoe UI Semibold", Math.Max(9f, size / 16f), FontStyle.Regular, GraphicsUnit.Pixel))
            using (var b = new SolidBrush(connected ? Theme.Red : Color.White))
            {
                var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(Text, f, b, inner, sf);
            }
        }

        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }
    }

    internal static class Theme
    {
        // Same tokens as the Android app (res/values/colors.xml, th_*).
        public static readonly Color Bg = Color.FromArgb(0x08, 0x09, 0x0D);
        public static readonly Color Surface = Color.FromArgb(0x12, 0x13, 0x18);
        public static readonly Color Surface2 = Color.FromArgb(0x1A, 0x1C, 0x23);
        public static readonly Color Line = Color.FromArgb(0x2A, 0x2C, 0x35);
        public static readonly Color Red = Color.FromArgb(0xFF, 0x45, 0x3A);
        public static readonly Color Brass = Color.FromArgb(0xC8, 0xA4, 0x5A);
        public static readonly Color Green = Color.FromArgb(0x1E, 0xD7, 0x60);
        public static readonly Color Text = Color.FromArgb(0xEC, 0xEC, 0xF0);
        public static readonly Color Muted = Color.FromArgb(0x9A, 0x9C, 0xA6);
    }
}
