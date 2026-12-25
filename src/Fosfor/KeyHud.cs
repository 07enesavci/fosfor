using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Fosfor.Core;
using Fosfor.Native;

namespace Fosfor
{
    /// <summary>Basılan tuşları ekranın altında gösterir.</summary>
    internal sealed class KeyHud : Window
    {
        private readonly KeyFeed _feed = new KeyFeed();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly StackPanel _row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom };
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        private IntPtr _handle;

        public KeyHud()
        {
            Title = "Fosfor tuşları";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            IsHitTestVisible = false;
            Width = 1100;
            Height = 110;
            FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI");
            Content = _row;
            _timer.Tick += (_, __) => { if (_feed.Expire(_clock.Elapsed)) Render(); };
        }

        internal KeyFeed Feed => _feed;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _handle = new WindowInteropHelper(this).Handle;
            Win32.SetStyle(_handle, Win32.ToolWindow | Win32.NoActivate | Win32.ClickThrough);
        }

        public void Push(KeyNote note)
        {
            _feed.Push(note, _clock.Elapsed);
            if (_feed.Items.Count == 0) return;
            Render();
            if (!IsVisible) Show();
            Place();
            _timer.Start();
        }

        public void Reset() { _feed.Clear(); Render(); }

        private void Place()
        {
            Win32.GetCursorPos(out var cursor);
            var area = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(cursor.X, cursor.Y)).WorkingArea;
            var scale = Win32.ScaleAt(area.Left + area.Width / 2, area.Top + area.Height / 2);
            int width = Math.Min(area.Width, (int)(Width * scale)), height = (int)(Height * scale);
            Win32.SetWindowPos(_handle, new IntPtr(-1), area.Left + (area.Width - width) / 2, area.Bottom - height - (int)(18 * scale), width, height, 0x10);
        }

        private void Render()
        {
            _row.Children.Clear();
            foreach (var item in _feed.Items) _row.Children.Add(Chip(item));
            if (_feed.Items.Count > 0) return;
            _timer.Stop();
            if (IsVisible) Hide();
        }

        private static UIElement Chip(FeedItem item) => new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(238, 27, 29, 23)),
            BorderBrush = new SolidColorBrush(item.IsTyping ? Color.FromArgb(70, 255, 255, 255) : Color.FromRgb(0xD9, 0xF4, 0x43)),
            BorderThickness = new Thickness(1.5),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(20, 9, 20, 11),
            Margin = new Thickness(6, 0, 6, 12),
            Effect = new DropShadowEffect { BlurRadius = 14, ShadowDepth = 2, Opacity = 0.35 },
            Child = new TextBlock { Text = item.Shown, FontSize = 27, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White },
        };
    }
}
