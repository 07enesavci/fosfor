using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Fosfor.Core
{
    public enum InkTool { Pen, Highlighter, Line, Arrow, Box, Ellipse, Eraser }

    public sealed class InkShape
    {
        public InkShape(InkTool tool, Color color, double thickness, int screen, Point start)
        {
            Tool = tool; Color = color; Thickness = thickness; Screen = screen;
            Points = new List<Point> { start };
        }

        public InkTool Tool { get; }
        public Color Color { get; }
        public double Thickness { get; }
        /// <summary>Çizimin hangi ekranın katmanında olduğu.</summary>
        public int Screen { get; }
        public List<Point> Points { get; }
        /// <summary>Kendiliğinden silinecekse silinmenin başladığı an.</summary>
        public TimeSpan? FadeAt { get; set; }
        internal bool Expired { get; set; }

        /// <summary>Tek bir tıklama kalemde nokta bırakır, kutu ve okta boş şekildir.</summary>
        public bool IsEmpty => Tool != InkTool.Pen && Tool != InkTool.Highlighter &&
                               (Points.Count < 2 || (Points[0] - Points[Points.Count - 1]).Length < 3);
    }

    /// <summary>Ekrandaki çizimler ve geri alma geçmişi.</summary>
    public sealed class InkBoard
    {
        public static readonly TimeSpan FadeDelay = TimeSpan.FromSeconds(3);
        public static readonly TimeSpan FadeLength = TimeSpan.FromMilliseconds(600);
        private const int HistoryLimit = 200;

        private List<InkShape> _shapes = new List<InkShape>();
        private readonly List<InkShape[]> _undo = new List<InkShape[]>();
        private readonly List<InkShape[]> _redo = new List<InkShape[]>();
        private InkShape[]? _erasing;

        public IReadOnlyList<InkShape> Shapes => _shapes;
        public bool CanUndo => FindDifferent(_undo) >= 0;
        public bool CanRedo => FindDifferent(_redo) >= 0;
        public event Action? Changed;

        public void Add(InkShape shape)
        {
            if (shape.IsEmpty) return;
            Remember(_shapes.ToArray());
            _shapes.Add(shape);
            Changed?.Invoke();
        }

        public void Clear()
        {
            if (_shapes.Count == 0) return;
            Remember(_shapes.ToArray());
            _shapes.Clear();
            Changed?.Invoke();
        }

        /// <summary>Çizimleri de geçmişi de siler.</summary>
        public void Reset()
        {
            _shapes.Clear(); _undo.Clear(); _redo.Clear(); _erasing = null;
            Changed?.Invoke();
        }

        /// <summary>Silginin bir sürüklemesi tek adımda geri alınır.</summary>
        public void BeginErase() => _erasing = _shapes.ToArray();

        public void EraseAt(int screen, Point from, Point to, double radius)
        {
            var hit = _shapes.Where(s => s.Screen == screen && InkGeometry.Touches(s, from, to, radius)).ToList();
            if (hit.Count == 0) return;
            foreach (var shape in hit) _shapes.Remove(shape);
            Changed?.Invoke();
        }

        public void EndErase()
        {
            if (_erasing != null && _erasing.Length != _shapes.Count) Remember(_erasing);
            _erasing = null;
            Changed?.Invoke();
        }

        public void Undo() => Step(_undo, _redo);
        public void Redo() => Step(_redo, _undo);

        /// <summary>Süresi dolan çizimleri kaldırır; geri alma onları geri getirmez.</summary>
        /// <returns>Hâlâ silinmeyi bekleyen çizim varsa true.</returns>
        public bool Expire(TimeSpan now)
        {
            var gone = _shapes.Where(s => s.FadeAt.HasValue && now >= s.FadeAt.Value + FadeLength).ToList();
            foreach (var shape in gone) { shape.Expired = true; _shapes.Remove(shape); }
            if (gone.Count > 0) Changed?.Invoke();
            return _shapes.Any(s => s.FadeAt.HasValue);
        }

        public static double OpacityOf(InkShape shape, TimeSpan now)
        {
            if (!shape.FadeAt.HasValue || now <= shape.FadeAt.Value) return 1;
            return Math.Max(0, 1 - (now - shape.FadeAt.Value).TotalMilliseconds / FadeLength.TotalMilliseconds);
        }

        private void Remember(InkShape[] state)
        {
            _undo.Add(state);
            if (_undo.Count > HistoryLimit) _undo.RemoveAt(0);
            _redo.Clear();
        }

        private void Step(List<InkShape[]> from, List<InkShape[]> to)
        {
            var index = FindDifferent(from);
            if (index < 0) return;
            to.Add(_shapes.ToArray());
            _shapes = Alive(from[index]).ToList();
            from.RemoveRange(index, from.Count - index);
            Changed?.Invoke();
        }

        /// <summary>Kendiliğinden silinen çizimler yüzünden hiçbir şey değiştirmeyen adımları atlar.</summary>
        private int FindDifferent(List<InkShape[]> history)
        {
            for (var i = history.Count - 1; i >= 0; i--)
                if (!Alive(history[i]).SequenceEqual(_shapes)) return i;
            return -1;
        }

        private static IEnumerable<InkShape> Alive(InkShape[] state) => state.Where(s => !s.Expired);
    }
}
