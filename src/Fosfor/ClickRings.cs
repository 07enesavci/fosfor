using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Fosfor.Native;

namespace Fosfor
{
    /// <summary>Tıklanan yerde açılan halka. Sol fosfor, sağ mavi, orta turuncu.</summary>
    internal sealed class ClickRings : IDisposable
    {
        private const int PoolSize = 6;
        private readonly List<Ring> _pool = new List<Ring>();
        private int _next;

        public void Show(int x, int y, MouseButtonKind button)
        {
            if (_next == _pool.Count) _pool.Add(new Ring());
            _pool[_next].Play(x, y, button);
            _next = (_next + 1) % PoolSize;
        }

        public void Dispose()
        {
            foreach (var ring in _pool) ring.Close();
            _pool.Clear();
        }

        private sealed class Ring : Window
        {
            private const double Side = 92;
            private readonly Ellipse _circle = new Ellipse
            {
                Width = 76, Height = 76, StrokeThickness = 5, RenderTransformOrigin = new Point(0.5, 0.5),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            private readonly ScaleTransform _scale = new ScaleTransform();
            private readonly IntPtr _handle;
            private int _round;

            public Ring()
            {
                Title = "Fosfor tıklaması";
                WindowStyle = WindowStyle.None;
                ResizeMode = ResizeMode.NoResize;
                AllowsTransparency = true;
                Background = Brushes.Transparent;
                ShowInTaskbar = false;
                ShowActivated = false;
                Topmost = true;
                IsHitTestVisible = false;
                Width = Height = Side;
                Left = Top = -5000; // ilk gösterimde köşede parlamasın
                _circle.RenderTransform = _scale;
                Content = new Grid { Children = { _circle } };
                _handle = new WindowInteropHelper(this).EnsureHandle();
                Win32.SetStyle(_handle, Win32.ToolWindow | Win32.NoActivate | Win32.ClickThrough);
            }

            public void Play(int x, int y, MouseButtonKind button)
            {
                var color = button == MouseButtonKind.Left ? Color.FromRgb(0xD9, 0xF4, 0x43)
                    : button == MouseButtonKind.Right ? Color.FromRgb(0x2E, 0x9B, 0xFF) : Color.FromRgb(0xFF, 0x9F, 0x1C);
                _circle.Stroke = new SolidColorBrush(color);
                _circle.Fill = new SolidColorBrush(Color.FromArgb(60, color.R, color.G, color.B));
                var side = (int)(Side * Win32.ScaleAt(x, y));
                Show();
                Win32.SetWindowPos(_handle, new IntPtr(-1), x - side / 2, y - side / 2, side, side, 0x10);

                var round = ++_round;
                var time = new Duration(TimeSpan.FromMilliseconds(480));
                var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
                var grow = new DoubleAnimation(0.25, 1, time) { EasingFunction = ease };
                _scale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
                _scale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
                var fade = new DoubleAnimation(1, 0, time) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
                fade.Completed += (_, __) => { if (round == _round) Hide(); };
                _circle.BeginAnimation(OpacityProperty, fade);
            }
        }
    }
}
