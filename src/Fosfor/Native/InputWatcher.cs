using System;
using System.ComponentModel;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Fosfor.Core;

namespace Fosfor.Native
{
    public enum MouseButtonKind { Left, Right, Middle }

    /// <summary>
    /// Klavye ve fare olaylarını dinler. Kendi iş parçacığında çalışır; arayüz takılsa bile yazı gecikmez.
    /// Hiçbir olay engellenmez, saklanmaz, gönderilmez. İkisi de kapalıyken hiçbir şey dinlenmez.
    /// </summary>
    internal sealed class InputWatcher : IDisposable
    {
        private readonly object _gate = new object();
        private readonly Win32.HookProc _keyProc, _mouseProc;
        private readonly Dictionary<int, int> _down = new Dictionary<int, int>();
        private Thread? _thread;
        private uint _threadId;
        private IntPtr _keyHook, _mouseHook;

        public InputWatcher() { _keyProc = OnKey; _mouseProc = OnMouse; }

        /// <summary>Dinleyici iş parçacığından gelir; hemen dönmeli.</summary>
        public event Action<KeyPress>? KeyPressed;
        public event Action<int, int, MouseButtonKind, KeyPress>? Clicked;

        public bool Keys { get; private set; }
        public bool Clicks { get; private set; }

        public void Watch(bool keys, bool clicks)
        {
            lock (_gate)
            {
                if (keys == Keys && clicks == Clicks) return;
                StopThread();
                Keys = keys;
                Clicks = clicks;
                if (!keys && !clicks) return;

                Exception? failure = null;
                using var ready = new ManualResetEventSlim();
                _thread = new Thread(() => Run(keys, clicks, ready, e => failure = e)) { IsBackground = true, Name = "Giriş izleyici", Priority = ThreadPriority.AboveNormal };
                _thread.Start();
                ready.Wait();
                if (failure == null) return;
                _thread.Join();
                _thread = null;
                Keys = Clicks = false;
                throw failure;
            }
        }

        private void Run(bool keys, bool clicks, ManualResetEventSlim ready, Action<Exception> fail)
        {
            _threadId = Win32.GetCurrentThreadId();
            Win32.PeekMessageW(out _, IntPtr.Zero, 0, 0, 0); // ileti kuyruğunu oluşturur
            var module = Win32.GetModuleHandleW(null);
            _keyHook = keys ? Win32.SetWindowsHookExW(13, _keyProc, module, 0) : IntPtr.Zero;
            var broken = keys && _keyHook == IntPtr.Zero;
            _mouseHook = clicks && !broken ? Win32.SetWindowsHookExW(14, _mouseProc, module, 0) : IntPtr.Zero;
            broken |= clicks && _mouseHook == IntPtr.Zero;
            if (broken) fail(new Win32Exception());
            ready.Set();
            while (!broken && Win32.GetMessageW(out _, IntPtr.Zero, 0, 0) > 0) { }
            if (_keyHook != IntPtr.Zero) Win32.UnhookWindowsHookEx(_keyHook);
            if (_mouseHook != IntPtr.Zero) Win32.UnhookWindowsHookEx(_mouseHook);
            _keyHook = _mouseHook = IntPtr.Zero;
            _down.Clear();
        }

        private void StopThread()
        {
            if (_thread == null) return;
            Win32.PostThreadMessageW(_threadId, 0x0012, IntPtr.Zero, IntPtr.Zero);
            _thread.Join();
            _thread = null;
        }

        private IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code == 0)
            {
                var data = Marshal.PtrToStructure<Win32.KeyHook>(l);
                var up = (data.Flags & 0x80) != 0;
                if (up) _down.Remove(data.Vk);
                else
                {
                    // Basılı tutunca gelen tekrarları sayma. Tuşun kalktığı kaçırıldıysa (kilit ekranı) 1 sn sonra unut.
                    var repeat = _down.TryGetValue(data.Vk, out var last) && unchecked(data.Time - last) < 1000;
                    _down[data.Vk] = data.Time;
                    if (!repeat && !KeyLabeler.IsModifier(data.Vk)) KeyPressed?.Invoke(Describe(data));
                }
            }
            return Win32.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        private IntPtr OnMouse(int code, IntPtr w, IntPtr l)
        {
            var msg = w.ToInt32();
            if (code == 0 && (msg == 0x201 || msg == 0x204 || msg == 0x207))
            {
                var data = Marshal.PtrToStructure<Win32.MouseHook>(l);
                var button = msg == 0x201 ? MouseButtonKind.Left : msg == 0x204 ? MouseButtonKind.Right : MouseButtonKind.Middle;
                Clicked?.Invoke(data.Point.X, data.Point.Y, button, Modifiers());
            }
            return Win32.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        private static bool Held(int vk) => (Win32.GetAsyncKeyState(vk) & 0x8000) != 0;

        private static KeyPress Modifiers()
        {
            bool leftCtrl = Held(0xA2), rightAlt = Held(0xA5);
            return new KeyPress
            {
                Ctrl = leftCtrl || Held(0xA3), Alt = Held(0xA4) || rightAlt, Shift = Held(0x10), Win = Held(0x5B) || Held(0x5C),
                AltGr = leftCtrl && rightAlt, // Windows, AltGr için sol Ctrl'yi kendisi basar
            };
        }

        private static KeyPress Describe(Win32.KeyHook data)
        {
            var key = Modifiers();
            key.Vk = data.Vk;
            key.Extended = (data.Flags & 1) != 0;
            var layout = Win32.GetKeyboardLayout(Win32.GetWindowThreadProcessId(Win32.GetForegroundWindow(), IntPtr.Zero));
            key.Plain = Translate(data, layout, false, false, false);
            key.Typed = Translate(data, layout, key.Shift, key.AltGr, (Win32.GetKeyState(0x14) & 1) != 0);
            return key;
        }

        private static string Translate(Win32.KeyHook data, IntPtr layout, bool shift, bool altGr, bool caps)
        {
            var state = new byte[256];
            if (shift) state[0x10] = 0x80;
            if (altGr) state[0x11] = state[0x12] = 0x80;
            if (caps) state[0x14] = 1;
            var text = new StringBuilder(8);
            // 4: ölü tuş durumunu değiştirme; yoksa ^ ve " kullanıcının yazısında kaybolur
            var count = Win32.ToUnicodeEx((uint)data.Vk, (uint)data.Scan, state, text, text.Capacity, 4, layout);
            return count == 0 ? "" : text.ToString(0, Math.Min(text.Length, Math.Max(1, count)));
        }

        public void Dispose() { lock (_gate) StopThread(); }
    }
}
