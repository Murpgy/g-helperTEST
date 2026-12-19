using System.Drawing.Drawing2D;

namespace GHelper.UI
{
    public class RButton : Button
    {

        // Design tokens
        private const float HoverShiftAmount = 0.04f;
        private const float ActiveTopLighten = 0.15f;
        private const float RestTopLighten = 0.1f;
        private const int ActiveBgTopAlpha = 32;
        private const float ActiveBgEndFraction = 0.20f;

        //Fields
        private int borderSize = 5;

        private int borderRadius = 5;
        public int BorderRadius
        {
            get { return borderRadius; }
            set
            {
                borderRadius = value;
            }
        }

        private Color borderColor = Color.Transparent;
        public Color BorderColor
        {
            get { return borderColor; }
            set
            {
                borderColor = value;
            }
        }


        private bool activated = false;
        public bool Activated
        {
            get { return activated; }
            set
            {
                if (activated != value)
                    Invalidate();
                activated = value;
                AccessibleDescription = activated ? "Active" : null;
            }
        }

        private bool secondary = false;
        public bool Secondary
        {
            get { return secondary; }
            set
            {
                secondary = value;
            }
        }

        public bool Borderless { get; set; } = false;

        protected override bool ShowFocusCues => false;

        public RButton()
        {
            DoubleBuffered = true;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColorChanged += (s, e) => UpdateHoverColor();
            UpdateHoverColor();
        }

        private void UpdateHoverColor()
        {
            int lum = (BackColor.R * 30 + BackColor.G * 59 + BackColor.B * 11) / 100;
            Color target = lum > 128 ? Color.Black : Color.White;
            FlatAppearance.MouseOverBackColor = Shift(BackColor, target, HoverShiftAmount);
            FlatAppearance.MouseDownBackColor = Shift(BackColor, target, HoverShiftAmount * 2f);
        }

        private static Color Shift(Color from, Color target, float amount)
        {
            return Color.FromArgb(from.A,
                (int)(from.R + (target.R - from.R) * amount),
                (int)(from.G + (target.G - from.G) * amount),
                (int)(from.B + (target.B - from.B) * amount));
        }

        private GraphicsPath GetFigurePath(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            float curveSize = radius * 2F;

            path.StartFigure();
            path.AddArc(rect.X, rect.Y, curveSize, curveSize, 180, 90);
            path.AddArc(rect.Right - curveSize, rect.Y, curveSize, curveSize, 270, 90);
            path.AddArc(rect.Right - curveSize, rect.Bottom - curveSize, curveSize, curveSize, 0, 90);
            path.AddArc(rect.X, rect.Bottom - curveSize, curveSize, curveSize, 90, 90);
            path.CloseFigure();
            return path;
        }


        private GraphicsPath? _surfacePath;
        private Size _surfacePathSize;
        private int _surfacePathRadius;
        private Pen? _surfacePen;
        private Color _surfacePenColor;
        private int _surfacePenWidth;
        private GraphicsPath? _cutoutPath;
        private Size _cutoutPathSize;
        private int _cutoutPathRadius;
        private SolidBrush? _parentBrush;
        private Color _parentBrushColor;

        private GraphicsPath GetSurfacePath(Rectangle rect, int radius)
        {
            if (_surfacePath is null || _surfacePathSize != rect.Size || _surfacePathRadius != radius)
            {
                _surfacePath?.Dispose();
                _surfacePath = GetFigurePath(rect, radius);
                _surfacePathSize = rect.Size;
                _surfacePathRadius = radius;
            }
            return _surfacePath;
        }

        // Everything outside the rounded surface, as an alternate-filled path
        // (outer rectangle + rounded path). Painted with the parent colour, it
        // replaces clipping the window with a Region.
        private GraphicsPath GetCutoutPath(Rectangle rect, int radius)
        {
            if (_cutoutPath is null || _cutoutPathSize != rect.Size || _cutoutPathRadius != radius)
            {
                _cutoutPath?.Dispose();
                _cutoutPath = new GraphicsPath();
                _cutoutPath.AddRectangle(rect);
                using (GraphicsPath rounded = GetFigurePath(rect, radius))
                    _cutoutPath.AddPath(rounded, false);
                _cutoutPath.FillMode = FillMode.Alternate;
                _cutoutPathSize = rect.Size;
                _cutoutPathRadius = radius;
            }
            return _cutoutPath;
        }

        private SolidBrush GetParentBrush(Color color)
        {
            if (_parentBrush is null || _parentBrushColor != color)
            {
                _parentBrush?.Dispose();
                _parentBrush = new SolidBrush(color);
                _parentBrushColor = color;
            }
            return _parentBrush;
        }

        private Pen GetSurfacePen(Color color, int width)
        {
            if (_surfacePen is null || _surfacePenColor != color || _surfacePenWidth != width)
            {
                _surfacePen?.Dispose();
                _surfacePen = new Pen(color, width);
                _surfacePenColor = color;
                _surfacePenWidth = width;
            }
            return _surfacePen;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _surfacePath?.Dispose();
                _surfacePen?.Dispose();
                _cutoutPath?.Dispose();
                _parentBrush?.Dispose();
                _activeBgPath?.Dispose();
                _activeBgBrush?.Dispose();
            }
            base.Dispose(disposing);
        }

        private const int WM_NCHITTEST = 0x0084;
        private const int HTTRANSPARENT = -1;

        protected override void WndProc(ref Message m)
        {
            // The corners outside the rounded surface are painted with the
            // parent colour; make them click-through too, matching what the
            // old Region-based clipping did.
            if (m.Msg == WM_NCHITTEST && _surfacePath is not null)
            {
                long lp = m.LParam.ToInt64();
                Point screen = new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF));
                if (!_surfacePath.IsVisible(PointToClient(screen)))
                {
                    m.Result = (IntPtr)HTTRANSPARENT;
                    return;
                }
            }

            base.WndProc(ref m);
        }

        private GraphicsPath? _activeBgPath;
        private Rectangle _activeBgRect;
        private int _activeBgRadius;
        private LinearGradientBrush? _activeBgBrush;
        private Color _activeBgColor;
        private bool _activeBgDark;

        private GraphicsPath GetActiveBgPath(Rectangle rect, int radius)
        {
            if (_activeBgPath is null || _activeBgRect != rect || _activeBgRadius != radius)
            {
                _activeBgPath?.Dispose();
                _activeBgPath = GetFigurePath(rect, radius);
                _activeBgRect = rect;
                _activeBgRadius = radius;
            }
            return _activeBgPath;
        }

        private LinearGradientBrush GetActiveBgBrush(Rectangle borderRect, Color color)
        {
            bool dark = ControlHelper.DarkMode;
            if (_activeBgBrush is null || _activeBgColor != color || _activeBgDark != dark)
            {
                _activeBgBrush?.Dispose();
                Color bgTop = Color.FromArgb(ActiveBgTopAlpha, color);
                Color bgTransparent = Color.FromArgb(0, color);
                _activeBgBrush = new LinearGradientBrush(
                    dark ? new PointF(0, borderRect.Y) : new PointF(0, borderRect.Bottom),
                    dark ? new PointF(0, borderRect.Bottom) : new PointF(0, borderRect.Y),
                    bgTop, bgTransparent);
                _activeBgBrush.InterpolationColors = new ColorBlend
                {
                    Colors = new[] { bgTop, bgTransparent, bgTransparent },
                    Positions = new[] { 0f, ActiveBgEndFraction, 1f }
                };
                _activeBgColor = color;
                _activeBgDark = dark;
            }
            return _activeBgBrush;
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {

            base.OnPaint(pevent);

            float ratio = pevent.Graphics.DpiX / 192.0f;
            int border = (int)Math.Round((ratio * borderSize - 1) / 2) * 2 + 1;
            int radius = (int)Math.Round(ratio * borderRadius, MidpointRounding.AwayFromZero);

            Rectangle rectSurface = ClientRectangle;

            GraphicsPath pathSurface = GetSurfacePath(rectSurface, radius + border);
            Pen penSurface = GetSurfacePen(Parent.BackColor, border);

            pevent.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // Paint the corners outside the rounded surface with the parent
            // colour. This is what used to be the window Region: no SetWindowRgn
            // per resize, and no stale corner pixels when WS_CLIPCHILDREN stops
            // the parent from repainting underneath us.
            pevent.Graphics.FillPath(GetParentBrush(Parent.BackColor), GetCutoutPath(rectSurface, radius + border));

            pevent.Graphics.DrawPath(penSurface, pathSurface);

            bool drawActive = Enabled && !Borderless && activated && borderColor.A > 0;
            bool drawRest = Enabled && !Borderless && !activated && FlatAppearance.BorderColor.A > 0 && !RForm.flatTheme;

            if (drawActive)
            {
                Rectangle borderRect = new Rectangle(border, border, rectSurface.Width - 2 * border, rectSurface.Height - 2 * border);

                if (!RForm.flatTheme)
                    pevent.Graphics.FillPath(GetActiveBgBrush(borderRect, borderColor), GetActiveBgPath(borderRect, radius));

                ControlHelper.DrawGradientBorder(pevent.Graphics, borderRect, borderColor, radius, border, PenAlignment.Outset, RForm.flatTheme ? 0f : ActiveTopLighten);
            }
            else if (drawRest)
            {
                int inset = border / 2 + 1;
                Rectangle borderRect = new Rectangle(inset, inset, rectSurface.Width - 2 * inset, rectSurface.Height - 2 * inset);
                ControlHelper.DrawGradientBorder(pevent.Graphics, borderRect, FlatAppearance.BorderColor, radius + border - inset, 1f, PenAlignment.Inset, RestTopLighten);
            }

            if (!Enabled && ForeColor != SystemColors.ControlText)
            {
                var rect = pevent.ClipRectangle;
                if (Image is not null)
                {
                    rect.Y += Image.Height;
                    rect.Height -= Image.Height;
                }
                else
                {
                    using (var brush = new SolidBrush(Parent.BackColor))
                        pevent.Graphics.FillRectangle(brush, rect);
                    using (var brush = new SolidBrush(BackColor))
                        pevent.Graphics.FillRectangle(brush, rect);
                }
                TextFormatFlags flags = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak;
                TextRenderer.DrawText(pevent.Graphics, Text, Font, rect, Color.Gray, flags);
            }

            if (!Enabled && !Borderless && activated && borderColor.A > 0)
            {
                Rectangle borderRect = new Rectangle(border, border, rectSurface.Width - 2 * border, rectSurface.Height - 2 * border);
                ControlHelper.DrawGradientBorder(pevent.Graphics, borderRect, borderColor, radius, border, PenAlignment.Outset, RForm.flatTheme ? 0f : ActiveTopLighten);
            }


        }

    }
}
