using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Fosfor.Core;
using Fosfor.Native;

namespace Fosfor
{
    public enum DrawState
    {
        Off,
        Drawing,
        /// <summary>Çizimler durur, fare alttaki programı kullanır.</summary>
        Pointing,
    }

    /// <summary>Çizim katmanlarını, araç çubuğunu ve o an çizilen şekli yönetir.</summary>
    internal sealed class DrawSession : IDisposable
    {
        private const double EraserRadius = 9;

        private readonly FosforSettings _settings;
        private readonly Action _save;
        private readonly List<OverlayWindow> _overlays = new List<OverlayWindow>();
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private readonly DispatcherTimer _fade = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(30) };
        private ToolbarWindow? _toolbar;
        private InkShape? _live;
        private Point _lastErase;
        private int _screen;
        private bool _erasing;
        private IntPtr _previousWindow;

        public DrawSession(FosforSettings settings, Action save)
        {
            _settings = settings;
            _save = save;
            Board.Changed += Sync;
            _fade.Tick += (_, __) => { if (!Board.Expire(_clock.Elapsed)) _fade.Stop(); Sync(); };
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        }

        public InkBoard Board { get; } = new InkBoard();
        public FosforSettings Settings => _settings;
        public DrawState State { get; private set; }
        public event Action? StateChanged;

        /// <summary>Kısayol: kapalıyken açar, açıkken çizim ile fare arasında geçer.</summary>
        public void Toggle() => Go(State == DrawState.Drawing ? DrawState.Pointing : DrawState.Drawing);

        public void Go(DrawState next)
        {
            if (next == State) return;
            CancelStroke();
            if (State == DrawState.Off) Open();
            if (next == DrawState.Drawing)
            {
                var front = Win32.GetForegroundWindow();
                if (_overlays.All(o => o.Handle != front)) _previousWindow = front;
            }
            State = next;
            if (next == DrawState.Off) Close();
            else
            {
                foreach (var overlay in _overlays) overlay.SetDrawing(next == DrawState.Drawing);
                if (next == DrawState.Drawing) _overlays[ScreenUnderCursor()].Activate();
                _toolbar?.Refresh();
                _toolbar?.ToTop();
            }
            if (next != DrawState.Drawing && _previousWindow != IntPtr.Zero)
            {
                Win32.SetForegroundWindow(_previousWindow);
                _previousWindow = IntPtr.Zero;
            }
            StateChanged?.Invoke();
        }

        private static int ScreenUnderCursor()
        {
            var here = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).DeviceName;
            return Math.Max(0, Array.FindIndex(System.Windows.Forms.Screen.AllScreens, s => s.DeviceName == here));
        }

        private void Open()
        {
            var screens = System.Windows.Forms.Screen.AllScreens;
            for (var i = 0; i < screens.Length; i++)
            {
                var index = i;
                var overlay = new OverlayWindow(i, screens[i].Bounds);
                overlay.MouseLeftButtonDown += (_, e) =>
                {
                    overlay.CaptureMouse();
                    Begin(index, e.GetPosition(overlay.Surface));
                };
                overlay.MouseMove += (_, e) => Move(e.GetPosition(overlay.Surface), Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                overlay.MouseLeftButtonUp += (_, __) => { End(); overlay.ReleaseMouseCapture(); };
                overlay.LostMouseCapture += (_, __) => End();
                overlay.MouseWheel += (_, e) => SetSize(_settings.Size + Math.Sign(e.Delta));
                overlay.PreviewKeyDown += OnKey;
                // Alt+F4 yalnızca katmanı kapatırsa araç çubuğu tek başına kalır; çizimi bütünüyle bitir.
                overlay.Closing += (_, e) =>
                {
                    if (State == DrawState.Off) return;
                    e.Cancel = true;
                    overlay.Dispatcher.BeginInvoke(new Action(() => Go(DrawState.Off)));
                };
                overlay.Activated += (_, __) => _toolbar?.ToTop();
                overlay.Show();
                _overlays.Add(overlay);
            }
            _toolbar = new ToolbarWindow(this);
            _toolbar.ShowOn(screens[ScreenUnderCursor()]);
        }

        private void Close()
        {
            _fade.Stop();
            Board.Reset();
            _toolbar?.Close();
            _toolbar = null;
            foreach (var overlay in _overlays) overlay.Close();
            _overlays.Clear();
        }

        // Ekran takılıp çıkarıldıysa katmanların yeri artık yanlıştır.
        private void OnDisplayChanged(object sender, EventArgs e) =>
            Application.Current?.Dispatcher.BeginInvoke(new Action(() => Go(DrawState.Off)));

        internal void Begin(int screen, Point at)
        {
            if (State != DrawState.Drawing) return;
            End();
            _screen = screen;
            if (_settings.Tool == InkTool.Eraser)
            {
                _erasing = true;
                _lastErase = at;
                Board.BeginErase();
                Board.EraseAt(screen, at, at, EraserRadius);
                return;
            }
            var color = Palette.Colors[_settings.Tool == InkTool.Highlighter ? _settings.MarkerColor : _settings.InkColor].Color;
            _live = new InkShape(_settings.Tool, color, Palette.Thickness(_settings.Tool, _settings.Size), screen, at);
            _overlays[screen].Surface.ShowLive(_live.IsEmpty ? null : _live);
        }

        internal void Move(Point to, bool shift)
        {
            if (_erasing)
            {
                Board.EraseAt(_screen, _lastErase, to, EraserRadius);
                _lastErase = to;
                return;
            }
            if (_live == null) return;
            var points = _live.Points;
            var free = _live.Tool == InkTool.Pen || _live.Tool == InkTool.Highlighter;
            if (free && !shift)
            {
                if ((points[points.Count - 1] - to).Length < 1.5) return;
                points.Add(to);
            }
            else
            {
                if (shift) to = InkGeometry.Constrain(_live.Tool, points[0], to);
                points.RemoveRange(1, points.Count - 1);
                points.Add(to);
            }
            _overlays[_screen].Surface.ShowLive(_live.IsEmpty ? null : _live);
        }

        internal void End()
        {
            if (_erasing) { _erasing = false; Board.EndErase(); return; }
            if (_live == null) return;
            var shape = _live;
            CancelStroke();
            if (_settings.Fading && !shape.IsEmpty)
            {
                shape.FadeAt = _clock.Elapsed + InkBoard.FadeDelay;
                _fade.Start();
            }
            Board.Add(shape);
        }

        private void CancelStroke()
        {
            if (_erasing) { _erasing = false; Board.EndErase(); }
            if (_live == null) return;
            _overlays[_live.Screen].Surface.ShowLive(null);
            _live = null;
        }

        private void Sync()
        {
            foreach (var overlay in _overlays) overlay.Surface.Sync(Board.Shapes, _clock.Elapsed);
            _toolbar?.Refresh();
        }

        internal void OnKey(object sender, KeyEventArgs e)
        {
            var ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
            var shift = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift);
            e.Handled = true;
            if (e.Key == Key.Escape) Go(DrawState.Off);
            else if (ctrl && e.Key == Key.Z && !shift) Board.Undo();
            else if (ctrl && (e.Key == Key.Y || e.Key == Key.Z)) Board.Redo();
            else if (e.Key == Key.Delete) Board.Clear();
            else if (e.Key >= Key.D1 && e.Key <= Key.D7) SetTool((InkTool)(e.Key - Key.D1));
            else if (e.Key >= Key.NumPad1 && e.Key <= Key.NumPad7) SetTool((InkTool)(e.Key - Key.NumPad1));
            else e.Handled = false; // Alt+F4, Alt+Tab ve diğerleri
        }

        public void SetTool(InkTool tool) { CancelStroke(); _settings.Tool = tool; Update(); }

        public int CurrentColor => _settings.Tool == InkTool.Highlighter ? _settings.MarkerColor : _settings.InkColor;

        public void SetColor(int color)
        {
            if (_settings.Tool == InkTool.Eraser) _settings.Tool = InkTool.Pen; // renk seçen çizmek istiyordur
            if (_settings.Tool == InkTool.Highlighter) _settings.MarkerColor = color; else _settings.InkColor = color;
            Update();
        }

        public void SetSize(int size)
        {
            size = Math.Max(0, Math.Min(Palette.Sizes.Length - 1, size));
            if (size == _settings.Size) return; // tekerlek sınırdayken de döner
            _settings.Size = size;
            Update();
        }

        public void SetFading(bool on) { _settings.Fading = on; Update(); }

        private void Update() { _toolbar?.Refresh(); _save(); }

        public void Dispose()
        {
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
            Go(DrawState.Off);
        }
    }
}
