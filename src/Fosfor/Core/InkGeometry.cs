using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Fosfor.Core
{
    /// <summary>Noktaları çizgiye çevirir.</summary>
    public static class InkGeometry
    {
        public static Geometry Build(InkShape shape)
        {
            var p = shape.Points;
            var first = p[0];
            var last = p[p.Count - 1];
            Geometry geometry;
            switch (shape.Tool)
            {
                case InkTool.Box: geometry = new RectangleGeometry(new Rect(first, last), 3, 3); break;
                case InkTool.Ellipse: geometry = new EllipseGeometry(new Rect(first, last)); break;
                case InkTool.Line: geometry = Path(c => { c.BeginFigure(first, false, false); c.LineTo(last, true, true); }); break;
                case InkTool.Arrow: geometry = Arrow(first, last, shape.Thickness); break;
                default: geometry = Smooth(p); break;
            }
            geometry.Freeze();
            return geometry;
        }

        public static Pen PenFor(InkShape shape, double extra = 0)
        {
            var marker = shape.Tool == InkTool.Highlighter;
            var color = marker ? Color.FromArgb(110, shape.Color.R, shape.Color.G, shape.Color.B) : shape.Color;
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            var cap = marker && shape.Points.Count > 1 ? PenLineCap.Flat : PenLineCap.Round;
            var pen = new Pen(brush, shape.Thickness + extra) { StartLineCap = cap, EndLineCap = cap, LineJoin = PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }

        /// <summary>Shift basılıyken çizgi 45 derecelik açılara, kutu kareye oturur.</summary>
        public static Point Constrain(InkTool tool, Point start, Point end)
        {
            var d = end - start;
            if (tool == InkTool.Box || tool == InkTool.Ellipse)
            {
                var side = Math.Max(Math.Abs(d.X), Math.Abs(d.Y));
                return new Point(start.X + (d.X < 0 ? -side : side), start.Y + (d.Y < 0 ? -side : side));
            }
            var angle = Math.Round(Math.Atan2(d.Y, d.X) / (Math.PI / 4)) * (Math.PI / 4);
            var length = d.X * Math.Cos(angle) + d.Y * Math.Sin(angle);
            return new Point(start.X + length * Math.Cos(angle), start.Y + length * Math.Sin(angle));
        }

        public static bool Touches(InkShape shape, Point from, Point to, double radius)
        {
            var geometry = Build(shape);
            var pen = PenFor(shape, radius * 2);
            if (!geometry.GetRenderBounds(pen).IntersectsWith(new Rect(from, to))) return false;
            // Hızlı sürüklemede iki nokta arasındaki çizgiler de silinmeli.
            var steps = Math.Max(1, (int)Math.Ceiling((to - from).Length / Math.Max(2, radius)));
            for (var i = 0; i <= steps; i++)
                if (geometry.StrokeContains(pen, from + (to - from) * ((double)i / steps))) return true;
            return false;
        }

        private static Geometry Smooth(IReadOnlyList<Point> p) => Path(c =>
        {
            c.BeginFigure(p[0], false, false);
            if (p.Count == 1) { c.LineTo(new Point(p[0].X + 0.1, p[0].Y), true, true); return; }
            for (var i = 1; i < p.Count - 1; i++)
                c.QuadraticBezierTo(p[i], new Point((p[i].X + p[i + 1].X) / 2, (p[i].Y + p[i + 1].Y) / 2), true, true);
            c.LineTo(p[p.Count - 1], true, true);
        });

        private static Geometry Arrow(Point from, Point to, double thickness) => Path(c =>
        {
            c.BeginFigure(from, false, false);
            c.LineTo(to, true, true);
            var d = from - to;
            if (d.Length < 0.5) return;
            var size = Math.Min(10 + thickness * 3, d.Length);
            d.Normalize();
            c.BeginFigure(to + Turn(d, 28) * size, false, false);
            c.LineTo(to, true, true);
            c.LineTo(to + Turn(d, -28) * size, true, true);
        });

        private static Vector Turn(Vector v, double degrees)
        {
            var a = degrees * Math.PI / 180;
            return new Vector(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a));
        }

        private static Geometry Path(Action<StreamGeometryContext> draw)
        {
            var geometry = new StreamGeometry();
            using (var context = geometry.Open()) draw(context);
            return geometry;
        }
    }
}
