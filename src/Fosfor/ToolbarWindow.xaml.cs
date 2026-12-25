using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Fosfor.Core;
using Fosfor.Native;

namespace Fosfor
{
    public partial class ToolbarWindow : Window
    {
        private readonly DrawSession _session;
        private readonly Dictionary<InkTool, Button> _tools = new Dictionary<InkTool, Button>();
        private readonly List<Button> _colors = new List<Button>();
        private readonly List<Button> _sizes = new List<Button>();
        private readonly Button _pointer, _undo, _redo, _clear, _fading;
        private IntPtr _handle;

        internal ToolbarWindow(DrawSession session)
        {
            InitializeComponent();
            _session = session;

            Row.Children.Add(Grip());
            _pointer = Add("Fareyi kullan", "Çizimler ekranda kalır", "M 5,3 L 5,16.5 L 8.6,13.2 L 11,18.4 L 13.4,17.3 L 11,12.2 L 15.8,12 Z", () => _session.Toggle(), filled: true);
            Line();
            AddTool(InkTool.Pen, "Kalem", "M 3,17 L 4.2,12.8 L 13.6,3.4 L 16.6,6.4 L 7.2,15.8 Z M 11.6,5.4 L 14.6,8.4");
            AddTool(InkTool.Highlighter, "Fosforlu kalem", "M 6,11 L 12.6,3.6 L 16.6,7.4 L 9.6,14 Z M 6,11 L 5,13.4 L 7,15.2 L 9.6,14 M 3,18 L 13,18");
            AddTool(InkTool.Line, "Çizgi", "M 3.5,16.5 L 16.5,3.5");
            AddTool(InkTool.Arrow, "Ok", "M 3.5,16.5 L 16,4 M 8.5,4 L 16,4 L 16,11.5");
            AddTool(InkTool.Box, "Kutu", "M 3,5 L 17,5 L 17,15 L 3,15 Z");
            AddTool(InkTool.Ellipse, "Daire", "M 3,10 A 7,6 0 1 1 17,10 A 7,6 0 1 1 3,10 Z");
            AddTool(InkTool.Eraser, "Silgi", "M 7.4,16 L 3.4,12 L 11.6,3.8 L 16.6,8.8 L 9.4,16 Z M 7.4,8 L 12.4,13 M 7,16.8 L 17,16.8");
            Line();
            for (var i = 0; i < Palette.Colors.Length; i++) AddColor(i);
            Line();
            for (var i = 0; i < Palette.Sizes.Length; i++) AddSize(i);
            Line();
            _fading = Add("Kendiliğinden silinsin", "Çizimler 3 saniye sonra kaybolur", "M 10,3 A 7,7 0 1 1 9.99,3 Z M 10,6.2 L 10,10 L 12.8,11.8", () => _session.SetFading(!_session.Settings.Fading));
            _undo = Add("Geri al", "Ctrl + Z", "M 7.5,4 L 3.5,8 L 7.5,12 M 3.5,8 L 12,8 A 4.2,4.2 0 0 1 12,16.4 L 8,16.4", () => _session.Board.Undo());
            _redo = Add("Yinele", "Ctrl + Y", "M 12.5,4 L 16.5,8 L 12.5,12 M 16.5,8 L 8,8 A 4.2,4.2 0 0 0 8,16.4 L 12,16.4", () => _session.Board.Redo());
            _clear = Add("Hepsini sil", "Delete", "M 3.5,5.5 L 16.5,5.5 M 8,5.5 L 8,3.4 L 12,3.4 L 12,5.5 M 5,5.5 L 5.8,17 L 14.2,17 L 15,5.5 M 8.4,8.6 L 8.6,14 M 11.6,8.6 L 11.4,14", () => _session.Board.Clear());
            Line();
            Add("Bitir", "Çizimleri siler ve kapatır (Esc)", "M 4.5,4.5 L 15.5,15.5 M 15.5,4.5 L 4.5,15.5", () => _session.Go(DrawState.Off));
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _handle = new WindowInteropHelper(this).Handle;
            Win32.SetStyle(_handle, Win32.ToolWindow | Win32.NoActivate); // klavye çizim katmanında kalsın
        }

        internal void ShowOn(System.Windows.Forms.Screen screen)
        {
            var area = screen.WorkingArea;
            Left = Top = 0;
            Opacity = 0;
            Show();
            Refresh();
            Win32.SetWindowPos(_handle, new IntPtr(-1), area.Left + 1, area.Top + 1, 0, 0, 0x1 | 0x10);
            // Boyut, ekranın ölçeği uygulandıktan sonra kesinleşir.
            Dispatcher.BeginInvoke(new Action(() =>
            {
                var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                var x = area.Left + (int)((area.Width - ActualWidth * scale) / 2);
                Win32.SetWindowPos(_handle, new IntPtr(-1), Math.Max(area.Left, x), area.Top + (int)(10 * scale), 0, 0, 0x1 | 0x10);
                Opacity = 1;
            }), System.Windows.Threading.DispatcherPriority.Loaded);
        }

        internal void ToTop() => Win32.ToTop(_handle);

        internal void Refresh()
        {
            var settings = _session.Settings;
            var drawing = _session.State == DrawState.Drawing;
            Mark(_pointer, !drawing);
            foreach (var pair in _tools) Mark(pair.Value, drawing && pair.Key == settings.Tool);
            for (var i = 0; i < _colors.Count; i++)
                ((Ellipse)((Grid)_colors[i].Content).Children[0]).Visibility =
                    i == _session.CurrentColor && settings.Tool != InkTool.Eraser ? Visibility.Visible : Visibility.Hidden;
            for (var i = 0; i < _sizes.Count; i++) Mark(_sizes[i], i == settings.Size);
            Mark(_fading, settings.Fading);
            _undo.IsEnabled = _session.Board.CanUndo;
            _redo.IsEnabled = _session.Board.CanRedo;
            _clear.IsEnabled = _session.Board.Shapes.Count > 0;
        }

        private static void Mark(Button button, bool on)
        {
            button.Tag = on ? "on" : null;
            AutomationProperties.SetItemStatus(button, on ? "seçili" : "");
        }

        private void AddTool(InkTool tool, string name, string path) =>
            _tools[tool] = Add(name, ((int)tool + 1).ToString(), path, () =>
            {
                _session.SetTool(tool);
                _session.Go(DrawState.Drawing);
            });

        private Button Add(string name, string hint, string path, Action click, bool filled = false)
        {
            var icon = new Path
            {
                Data = Geometry.Parse(path), Width = 20, Height = 20, StrokeThickness = 1.6,
                StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            };
            var button = Button(name, name + "\n" + hint, icon, click);
            icon.SetBinding(Shape.StrokeProperty, new Binding("Foreground") { Source = button });
            if (filled) icon.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = button });
            return button;
        }

        private void AddColor(int index)
        {
            var (name, color) = Palette.Colors[index];
            var grid = new Grid { Width = 24, Height = 24 };
            grid.Children.Add(new Ellipse { Stroke = Brushes.White, StrokeThickness = 2 });
            grid.Children.Add(new Ellipse { Width = 16, Height = 16, Fill = new SolidColorBrush(color), Stroke = new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), StrokeThickness = 1 });
            var button = Button(name, name, grid, () => { _session.SetColor(index); _session.Go(DrawState.Drawing); });
            button.Width = 28;
            _colors.Add(button);
        }

        private void AddSize(int index)
        {
            var dot = new Ellipse { Width = 5 + index * 4, Height = 5 + index * 4 };
            var name = new[] { "İnce", "Orta", "Kalın" }[index];
            var button = Button(name, name + "\nFare tekerleğiyle de değişir", dot, () => _session.SetSize(index));
            dot.SetBinding(Shape.FillProperty, new Binding("Foreground") { Source = button });
            button.Width = 28;
            _sizes.Add(button);
        }

        private Button Button(string name, string tip, object content, Action click)
        {
            var button = new Button { Style = (Style)Resources["ToolButton"], Content = content, ToolTip = tip };
            AutomationProperties.SetName(button, name);
            button.Click += (_, __) => click();
            Row.Children.Add(button);
            return button;
        }

        private void Line() => Row.Children.Add(new Rectangle { Width = 1, Height = 22, Margin = new Thickness(5, 0, 5, 0), Fill = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)) });

        private FrameworkElement Grip()
        {
            var dots = new Path { Fill = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var group = new GeometryGroup();
            for (var x = 0; x < 2; x++) for (var y = 0; y < 3; y++) group.Children.Add(new EllipseGeometry(new Point(x * 5, y * 5), 1.4, 1.4));
            dots.Data = group;
            var grip = new Border { Width = 20, Height = 36, Background = Brushes.Transparent, Child = dots, Cursor = Cursors.SizeAll, ToolTip = "Taşımak için sürükle" };
            grip.MouseLeftButtonDown += (_, e) => { e.Handled = true; DragMove(); };
            return grip;
        }
    }
}
