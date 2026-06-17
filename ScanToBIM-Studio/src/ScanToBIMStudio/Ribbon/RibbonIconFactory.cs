using System;
using System.Windows;
using System.Windows.Media;
using Autodesk.Revit.UI;

namespace ScanToBIMStudio.Ribbon;

internal sealed class RibbonButtonAnimation
{
    public RibbonButtonAnimation(ImageSource[] smallFrames, ImageSource[] largeFrames)
    {
        SmallFrames = smallFrames;
        LargeFrames = largeFrames;
        FrameCount = Math.Max(1, Math.Min(smallFrames.Length, largeFrames.Length));
    }

    private ImageSource[] SmallFrames { get; }

    private ImageSource[] LargeFrames { get; }

    public int FrameCount { get; }

    public ImageSource GetSmallFrame(int index)
    {
        return SmallFrames[NormalizeIndex(index)];
    }

    public ImageSource GetLargeFrame(int index)
    {
        return LargeFrames[NormalizeIndex(index)];
    }

    private int NormalizeIndex(int index)
    {
        if (FrameCount == 0)
        {
            return 0;
        }

        int normalized = index % FrameCount;
        return normalized < 0 ? normalized + FrameCount : normalized;
    }
}

internal static class RibbonIconFactory
{
    private const int FrameCount = 12;

    public static ImageSource CreateStudioWindowIcon(UITheme theme)
    {
        return RenderOpenStudioFrame(32, 8, theme);
    }

    public static ImageSource CreateStudioLoadingIcon(UITheme theme)
    {
        return RenderOpenStudioFrame(112, 8, theme);
    }

    public static RibbonButtonAnimation CreateOpenStudioAnimation(UITheme theme)
    {
        var smallFrames = new ImageSource[FrameCount];
        var largeFrames = new ImageSource[FrameCount];

        for (int frameIndex = 0; frameIndex < FrameCount; frameIndex++)
        {
            smallFrames[frameIndex] = RenderOpenStudioFrame(16, frameIndex, theme);
            largeFrames[frameIndex] = RenderOpenStudioFrame(32, frameIndex, theme);
        }

        return new RibbonButtonAnimation(smallFrames, largeFrames);
    }

    private static ImageSource RenderOpenStudioFrame(int size, int frameIndex, UITheme theme)
    {
        RibbonPalette palette = RibbonPalette.ForTheme(theme);
        double scale = size / 32d;
        double progress = frameIndex / (double)(FrameCount - 1);
        double pulse = (Math.Sin(progress * Math.PI * 2) + 1) * 0.5;

        var root = new DrawingGroup();
        root.ClipGeometry = new RectangleGeometry(new Rect(0, 0, size, size));

        using (DrawingContext drawing = root.Open())
        {
            drawing.PushGuidelineSet(CreateGuidelines(scale));
            DrawWindowShell(drawing, palette, scale);
            DrawWindowChrome(drawing, palette, scale);
            DrawScanBeam(drawing, palette, scale, progress);
            DrawConnectionCurve(drawing, palette, scale, progress);
            DrawPointCloud(drawing, palette, scale, progress, pulse);
            DrawTravelingPoints(drawing, palette, scale, progress, pulse);
            DrawWallAssembly(drawing, palette, scale, progress, pulse);
            DrawCompletionSpark(drawing, palette, scale, progress, pulse);
            drawing.Pop();
        }

        root.Freeze();
        var image = new DrawingImage(root);
        image.Freeze();
        return image;
    }

    private static void DrawWindowShell(DrawingContext drawing, RibbonPalette palette, double scale)
    {
        Rect shell = ScaleRect(scale, 0.5, 2.9, 31.0, 25.0);
        var surfaceBrush = CreateSolidBrush(palette.Surface);
        var borderPen = CreatePen(palette.Outline, 1.9 * scale);
        drawing.DrawRoundedRectangle(surfaceBrush, borderPen, shell, 2.4 * scale, 2.4 * scale);
    }

    private static void DrawWindowChrome(DrawingContext drawing, RibbonPalette palette, double scale)
    {
        var dividerPen = CreatePen(palette.OutlineSoft, 1.15 * scale);
        drawing.DrawLine(dividerPen, ScalePoint(scale, 1.8, 7.8), ScalePoint(scale, 30.0, 7.8));

        DrawRoundedBar(drawing, Blend(palette.Accent, palette.Orchid, 0.18), scale, 2.9, 5.3, 5.8, 1.5, 0.5);
        DrawRoundedBar(drawing, Blend(palette.Muted, palette.Orchid, 0.28), scale, 9.6, 5.3, 4.9, 1.5, 0.5);
        DrawRoundedBar(drawing, Blend(palette.Muted, palette.Orchid, 0.18), scale, 15.3, 5.3, 4.9, 1.5, 0.5);
    }

    private static void DrawScanBeam(
        DrawingContext drawing,
        RibbonPalette palette,
        double scale,
        double progress)
    {
        double left = 4.3 + (14.0 * progress);
        Rect beamRect = ScaleRect(scale, left, 9.2, 6.9, 14.2);
        var beam = new LinearGradientBrush(
            Color.FromArgb(0, palette.Sweep.R, palette.Sweep.G, palette.Sweep.B),
            Color.FromArgb(188, palette.Sweep.R, palette.Sweep.G, palette.Sweep.B),
            new Point(0, 0),
            new Point(1, 0));
        beam.Freeze();
        drawing.DrawRoundedRectangle(beam, null, beamRect, 1.55 * scale, 1.55 * scale);
    }

    private static void DrawConnectionCurve(
        DrawingContext drawing,
        RibbonPalette palette,
        double scale,
        double progress)
    {
        Point start = ScalePoint(scale, 9.9, 16.8);
        Point control1 = ScalePoint(scale, 14.2, 11.6);
        Point control2 = ScalePoint(scale, 19.4, 13.4);
        Point end = ScalePoint(scale, 23.2, 11.6);

        var basePen = CreatePen(Blend(palette.OutlineSoft, palette.Accent, 0.34), 1.25 * scale);
        DrawBezierSegments(drawing, basePen, start, control1, control2, end, 1);

        double reveal = Clamp((progress - 0.02) / 0.88);
        if (reveal > 0)
        {
            var highlightPen = CreatePen(Blend(palette.AccentBright, palette.Orchid, 0.24), 1.95 * scale);
            DrawBezierSegments(drawing, highlightPen, start, control1, control2, end, reveal);
        }
    }

    private static void DrawPointCloud(
        DrawingContext drawing,
        RibbonPalette palette,
        double scale,
        double progress,
        double pulse)
    {
        Point center = new Point(7.2, 17.1);
        var offsets = new[]
        {
            new Point(-3.1, -3.6),
            new Point(-1.2, -4.6),
            new Point(1.2, -4.0),
            new Point(3.5, -2.2),
            new Point(-4.0, -0.5),
            new Point(-1.6, 0.8),
            new Point(1.6, 1.2),
            new Point(3.6, 0.9),
            new Point(-2.8, 2.7),
            new Point(0.1, 3.6)
        };

        for (int index = 0; index < offsets.Length; index++)
        {
            double launch = index * 0.045;
            if (progress > launch + 0.58)
            {
                continue;
            }

            Point offset = offsets[index];
            double orbit = (progress * Math.PI * 2.1) + (index * 0.7);
            double collapse = Clamp((progress - launch) / 0.58);
            double x = center.X + ((offset.X + (Math.Cos(orbit) * 0.25)) * (1 - (collapse * 0.28)));
            double y = center.Y + ((offset.Y + (Math.Sin(orbit * 1.15) * 0.20)) * (1 - (collapse * 0.28)));
            double highlight = Clamp(1 - Math.Abs(progress - launch - 0.10) * 6.5);
            Color color = Blend(
                index % 2 == 0 ? Blend(palette.Accent, palette.Orchid, 0.12) : palette.Muted,
                Blend(palette.AccentBright, palette.Orchid, 0.18),
                0.30 + (0.55 * highlight));
            double radius = (1.25 + (0.16 * pulse) + (0.22 * highlight)) * scale;
            DrawDot(drawing, color, scale, x, y, radius);
        }
    }

    private static void DrawTravelingPoints(
        DrawingContext drawing,
        RibbonPalette palette,
        double scale,
        double progress,
        double pulse)
    {
        var starts = new[]
        {
            new Point(5.0, 12.5),
            new Point(7.2, 11.5),
            new Point(9.6, 12.6),
            new Point(11.0, 15.0),
            new Point(5.1, 18.0),
            new Point(7.5, 19.3),
            new Point(9.9, 20.7),
            new Point(6.7, 22.0)
        };

        var targets = new[]
        {
            new Point(19.3, 11.8),
            new Point(25.8, 9.4),
            new Point(25.8, 21.1),
            new Point(19.3, 23.3),
            new Point(29.8, 12.3),
            new Point(29.8, 23.3),
            new Point(21.9, 15.8),
            new Point(27.0, 15.2)
        };

        for (int index = 0; index < starts.Length; index++)
        {
            double launch = index * 0.07;
            double travel = Clamp((progress - launch) / 0.43);
            if (travel <= 0 || travel >= 1)
            {
                continue;
            }

            Point start = ScalePoint(scale, starts[index].X, starts[index].Y);
            Point end = ScalePoint(scale, targets[index].X, targets[index].Y);
            Point control1 = ScalePoint(scale, 13.0 + (index * 0.35), 9.2 + ((index % 2) * 1.9));
            Point control2 = ScalePoint(scale, 18.6 + ((index % 3) * 1.4), 13.0 + ((index % 4) * 1.1));
            Point current = CubicBezier(start, control1, control2, end, travel);

            Color color = Blend(Blend(palette.Accent, palette.Orchid, 0.16), palette.AccentBright, 0.62);
            double radius = (1.12 + (0.22 * pulse)) * scale;
            DrawDot(drawing, color, 1, current.X / scale, current.Y / scale, radius);
        }
    }

    private static void DrawWallAssembly(
        DrawingContext drawing,
        RibbonPalette palette,
        double scale,
        double progress,
        double pulse)
    {
        Point a = ScalePoint(scale, 19.3, 11.8);
        Point b = ScalePoint(scale, 25.8, 9.4);
        Point c = ScalePoint(scale, 25.8, 21.1);
        Point d = ScalePoint(scale, 19.3, 23.3);
        Point e = ScalePoint(scale, 29.8, 12.3);
        Point f = ScalePoint(scale, 29.8, 23.3);

        double vertexProgress = Clamp(progress / 0.28);
        double lineProgress = Clamp((progress - 0.05) / 0.48);
        double fillProgress = Clamp((progress - 0.28) / 0.38);
        double glowProgress = Clamp((progress - 0.70) / 0.20);

        if (fillProgress > 0)
        {
            var frontBrush = CreateSolidBrush(Color.FromArgb(
                (byte)(48 + (98 * fillProgress)),
                Blend(palette.AccentBright, palette.Orchid, 0.16).R,
                Blend(palette.AccentBright, palette.Orchid, 0.16).G,
                Blend(palette.AccentBright, palette.Orchid, 0.16).B));
            var sideBrush = CreateSolidBrush(Color.FromArgb(
                (byte)(40 + (72 * fillProgress)),
                Blend(palette.Accent, palette.Orchid, 0.10).R,
                Blend(palette.Accent, palette.Orchid, 0.10).G,
                Blend(palette.Accent, palette.Orchid, 0.10).B));
            drawing.DrawGeometry(frontBrush, null, CreatePolygon(a, b, c, d));
            drawing.DrawGeometry(sideBrush, null, CreatePolygon(b, e, f, c));
        }

        if (glowProgress > 0)
        {
            Color glowColor = Color.FromArgb(
                (byte)(24 + (28 * glowProgress)),
                palette.AccentBright.R,
                palette.AccentBright.G,
                palette.AccentBright.B);
            drawing.DrawRoundedRectangle(
                CreateSolidBrush(glowColor),
                null,
                ScaleRect(scale, 17.8, 8.6, 13.4, 15.5),
                2.4 * scale,
                2.4 * scale);
        }

        DrawRevealLine(drawing, palette, a, b, 0.00, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, b, c, 0.10, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, c, d, 0.20, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, d, a, 0.30, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, b, e, 0.40, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, e, f, 0.50, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, f, c, 0.60, lineProgress, scale, false);
        DrawRevealLine(drawing, palette, a, c, 0.72, lineProgress, scale, true);
        DrawRevealLine(drawing, palette, b, d, 0.82, lineProgress, scale, true);

        var vertices = new[] { a, b, c, d, e, f };
        for (int index = 0; index < vertices.Length; index++)
        {
            double appear = Clamp((vertexProgress - (index * 0.09)) / 0.22);
            if (appear <= 0)
            {
                continue;
            }

            double radius = (1.02 + (0.24 * appear) + (0.12 * pulse * appear)) * scale;
            Color color = Blend(palette.Muted, palette.AccentBright, 0.38 + (0.62 * appear));
            DrawDot(drawing, color, 1, vertices[index].X / scale, vertices[index].Y / scale, radius);
        }
    }

    private static void DrawCompletionSpark(
        DrawingContext drawing,
        RibbonPalette palette,
        double scale,
        double progress,
        double pulse)
    {
        double show = Clamp((progress - 0.72) / 0.28);
        if (show <= 0)
        {
            return;
        }

        Point center = ScalePoint(scale, 28.5, 9.6);
        double arm = (1.0 + (0.48 * pulse) + (0.25 * show)) * scale;
        var pen = CreatePen(Blend(Blend(palette.AccentBright, palette.Sweep, 0.42), palette.Orchid, 0.18), 1.15 * scale);

        drawing.DrawLine(pen, new Point(center.X - arm, center.Y), new Point(center.X + arm, center.Y));
        drawing.DrawLine(pen, new Point(center.X, center.Y - arm), new Point(center.X, center.Y + arm));
        drawing.DrawLine(
            pen,
            new Point(center.X - (arm * 0.7), center.Y - (arm * 0.7)),
            new Point(center.X + (arm * 0.7), center.Y + (arm * 0.7)));
        drawing.DrawLine(
            pen,
            new Point(center.X - (arm * 0.7), center.Y + (arm * 0.7)),
            new Point(center.X + (arm * 0.7), center.Y - (arm * 0.7)));
    }

    private static void DrawRevealLine(
        DrawingContext drawing,
        RibbonPalette palette,
        Point start,
        Point end,
        double delay,
        double progress,
        double scale,
        bool guide)
    {
        double reveal = Clamp((progress - delay) / 0.20);
        if (reveal <= 0)
        {
            return;
        }

        Point visibleEnd = Interpolate(start, end, reveal);
        Color color = Blend(
            guide ? palette.OutlineSoft : palette.Outline,
            palette.AccentBright,
            0.30 + (0.55 * reveal));
        var pen = CreatePen(color, (guide ? 1.35 : 2.05) * scale);
        drawing.DrawLine(pen, start, visibleEnd);
    }

    private static void DrawBezierSegments(
        DrawingContext drawing,
        Pen pen,
        Point start,
        Point control1,
        Point control2,
        Point end,
        double amount)
    {
        int segments = 16;
        Point previous = start;
        for (int index = 1; index <= segments; index++)
        {
            double t = (index / (double)segments) * amount;
            Point current = CubicBezier(start, control1, control2, end, t);
            drawing.DrawLine(pen, previous, current);
            previous = current;
        }
    }

    private static void DrawRoundedBar(
        DrawingContext drawing,
        Color color,
        double scale,
        double x,
        double y,
        double width,
        double height,
        double radius)
    {
        drawing.DrawRoundedRectangle(
            CreateSolidBrush(color),
            null,
            ScaleRect(scale, x, y, width, height),
            radius * scale,
            radius * scale);
    }

    private static void DrawDot(
        DrawingContext drawing,
        Color color,
        double scale,
        double x,
        double y,
        double radius)
    {
        drawing.DrawEllipse(CreateSolidBrush(color), null, ScalePoint(scale, x, y), radius, radius);
    }

    private static SolidColorBrush CreateSolidBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var pen = new Pen(CreateSolidBrush(color), thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        return pen;
    }

    private static StreamGeometry CreatePolygon(params Point[] points)
    {
        var geometry = new StreamGeometry();
        using (StreamGeometryContext context = geometry.Open())
        {
            context.BeginFigure(points[0], true, true);
            for (int index = 1; index < points.Length; index++)
            {
                context.LineTo(points[index], true, false);
            }
        }

        geometry.Freeze();
        return geometry;
    }

    private static GuidelineSet CreateGuidelines(double scale)
    {
        var guidelines = new GuidelineSet();
        for (double coordinate = 0; coordinate <= 32; coordinate += 1)
        {
            double pixel = (coordinate * scale) + 0.5;
            guidelines.GuidelinesX.Add(pixel);
            guidelines.GuidelinesY.Add(pixel);
        }

        return guidelines;
    }

    private static Point ScalePoint(double scale, double x, double y)
    {
        return new Point(x * scale, y * scale);
    }

    private static Rect ScaleRect(double scale, double x, double y, double width, double height)
    {
        return new Rect(x * scale, y * scale, width * scale, height * scale);
    }

    private static Point Interpolate(Point start, Point end, double amount)
    {
        return new Point(
            start.X + ((end.X - start.X) * amount),
            start.Y + ((end.Y - start.Y) * amount));
    }

    private static Point CubicBezier(Point start, Point control1, Point control2, Point end, double amount)
    {
        double inverse = 1 - amount;
        double inverseSquared = inverse * inverse;
        double amountSquared = amount * amount;
        return new Point(
            (inverseSquared * inverse * start.X) +
            (3 * inverseSquared * amount * control1.X) +
            (3 * inverse * amountSquared * control2.X) +
            (amountSquared * amount * end.X),
            (inverseSquared * inverse * start.Y) +
            (3 * inverseSquared * amount * control1.Y) +
            (3 * inverse * amountSquared * control2.Y) +
            (amountSquared * amount * end.Y));
    }

    private static Color Blend(Color left, Color right, double amount)
    {
        amount = Clamp(amount);
        return Color.FromArgb(
            (byte)(left.A + ((right.A - left.A) * amount)),
            (byte)(left.R + ((right.R - left.R) * amount)),
            (byte)(left.G + ((right.G - left.G) * amount)),
            (byte)(left.B + ((right.B - left.B) * amount)));
    }

    private static double Clamp(double value)
    {
        return Math.Max(0, Math.Min(1, value));
    }

    private sealed class RibbonPalette
    {
        public Color Surface { get; private set; }

        public Color Outline { get; private set; }

        public Color OutlineSoft { get; private set; }

        public Color Accent { get; private set; }

        public Color AccentBright { get; private set; }

        public Color Muted { get; private set; }

        public Color Sweep { get; private set; }

        public Color Orchid { get; private set; }

        private RibbonPalette(
            Color surface,
            Color outline,
            Color outlineSoft,
            Color accent,
            Color accentBright,
            Color muted,
            Color sweep,
            Color orchid)
        {
            Surface = surface;
            Outline = outline;
            OutlineSoft = outlineSoft;
            Accent = accent;
            AccentBright = accentBright;
            Muted = muted;
            Sweep = sweep;
            Orchid = orchid;
        }

        public static RibbonPalette ForTheme(UITheme theme)
        {
            if (theme == UITheme.Dark)
            {
                return new RibbonPalette(
                    Color.FromRgb(45, 52, 61),
                    Color.FromRgb(210, 219, 231),
                    Color.FromRgb(117, 130, 146),
                    Color.FromRgb(104, 158, 255),
                    Color.FromRgb(154, 226, 255),
                    Color.FromRgb(172, 181, 193),
                    Color.FromRgb(91, 221, 255),
                    Color.FromRgb(164, 125, 171));
            }

            return new RibbonPalette(
                Color.FromRgb(251, 253, 255),
                Color.FromRgb(86, 101, 120),
                Color.FromRgb(144, 156, 171),
                Color.FromRgb(62, 108, 213),
                Color.FromRgb(70, 200, 241),
                Color.FromRgb(145, 156, 171),
                Color.FromRgb(73, 214, 247),
                Color.FromRgb(164, 125, 171));
        }
    }
}
