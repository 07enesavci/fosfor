using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Fosfor.Native;

namespace Fosfor
{
    /// <summary>Bir ekranı kaplayan saydam çizim katmanı.</summary>
    internal sealed class OverlayWindow : Window
    {
        private readonly System.Drawing.Rectangle _bounds;

        public OverlayWindow(int screen, System.Drawing.Rectangle bounds)
        {
            _bounds = bounds;
            Title = "Fosfor çizim katmanı";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Surface = new InkSurface(screen);
            Content = Surface;
        }

        public InkSurface Surface { get; }
        public IntPtr Handle { get; private set; }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Handle = new WindowInteropHelper(this).Handle;
            Win32.SetStyle(Handle, Win32.ToolWindow);
            Place();
        }

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            Dispatcher.BeginInvoke(new Action(Place));
        }

        private void Place() => Win32.SetWindowPos(Handle, new IntPtr(-1), _bounds.Left, _bounds.Top, _bounds.Width, _bounds.Height, 0x10);

        public void SetDrawing(bool drawing)
        {
            Surface.CatchMouse = drawing;
            Cursor = drawing ? Cursors.Cross : null;
            if (drawing) Win32.SetStyle(Handle, 0, Win32.ClickThrough | Win32.NoActivate);
            else Win32.SetStyle(Handle, Win32.ClickThrough | Win32.NoActivate);
        }
    }
}
