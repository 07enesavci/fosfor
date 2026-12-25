using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Fosfor.Core;

namespace Fosfor
{
    /// <summary>Bir ekranın çizimleri. Her şekil ayrı katmandır; yeni çizgi eskileri yeniden çizdirmez.</summary>
    internal sealed class InkSurface : FrameworkElement
    {
        private readonly VisualCollection _visuals;
        private readonly Dictionary<InkShape, DrawingVisual> _byShape = new Dictionary<InkShape, DrawingVisual>();
        private readonly DrawingVisual _live = new DrawingVisual();
        private readonly int _screen;
        private bool _catchMouse;

        public InkSurface(int screen)
        {
            _screen = screen;
            _visuals = new VisualCollection(this) { _live };
        }

        protected override int VisualChildrenCount => _visuals.Count;
        protected override Visual GetVisualChild(int index) => _visuals[index];

        /// <summary>Tam saydam noktalar fareyi alttaki pencereye geçirir; çizerken göze görünmeyen bir zemin gerekir.</summary>
        public bool CatchMouse { get => _catchMouse; set { _catchMouse = value; InvalidateVisual(); } }

        protected override void OnRender(DrawingContext context)
        {
            if (_catchMouse) context.DrawRectangle(new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)), null, new Rect(RenderSize));
        }

        public void Sync(IReadOnlyList<InkShape> all, TimeSpan now)
        {
            var wanted = all.Where(s => s.Screen == _screen).ToList();
            foreach (var gone in _byShape.Keys.Except(wanted).ToList())
            {
                _visuals.Remove(_byShape[gone]);
                _byShape.Remove(gone);
            }
            for (var i = 0; i < wanted.Count; i++)
            {
                if (!_byShape.TryGetValue(wanted[i], out var visual))
                {
                    visual = new DrawingVisual();
                    Draw(visual, wanted[i]);
                    _byShape[wanted[i]] = visual;
                    _visuals.Insert(i, visual); // geri alınan şekil eski sırasına döner
                }
                visual.Opacity = InkBoard.OpacityOf(wanted[i], now);
            }
        }

        public void ShowLive(InkShape? shape)
        {
            if (shape == null) { using (_live.RenderOpen()) { } return; }
            Draw(_live, shape);
        }

        private static void Draw(DrawingVisual visual, InkShape shape)
        {
            using var context = visual.RenderOpen();
            context.DrawGeometry(null, InkGeometry.PenFor(shape), InkGeometry.Build(shape));
        }
    }
}
