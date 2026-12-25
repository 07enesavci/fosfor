using System;
using System.ComponentModel;
using System.Windows.Threading;
using Fosfor.Core;
using Fosfor.Native;

namespace Fosfor
{
    /// <summary>Tuş ve tıklama gösterimini açar, kapatır.</summary>
    internal sealed class Presenter : IDisposable
    {
        private readonly InputWatcher _watcher = new InputWatcher();
        private readonly FosforSettings _settings;
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
        private readonly KeyHud _hud = new KeyHud();
        private readonly ClickRings _rings = new ClickRings();

        public Presenter(FosforSettings settings)
        {
            _settings = settings;
            _watcher.KeyPressed += key => _dispatcher.BeginInvoke(new Action(() => OnKey(key)));
            _watcher.Clicked += (x, y, button, key) => _dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(() => OnClick(x, y, button, key)));
        }

        public bool Keys { get; private set; }
        public bool Clicks { get; private set; }
        public event Action? Changed;

        /// <returns>Windows dinlemeye izin vermediyse false.</returns>
        public bool Set(bool keys, bool clicks)
        {
            var ok = true;
            try { _watcher.Watch(keys, clicks); }
            catch (Win32Exception) { ok = false; }
            Keys = _watcher.Keys;
            Clicks = _watcher.Clicks;
            if (!Keys) _hud.Reset();
            Changed?.Invoke();
            return ok;
        }

        internal void OnKey(KeyPress key)
        {
            if (!Keys) return;
            var note = KeyLabeler.Label(key, _settings.ShowEveryKey);
            if (note.HasValue) _hud.Push(note.Value);
        }

        internal void OnClick(int x, int y, MouseButtonKind button, KeyPress key)
        {
            if (Clicks) _rings.Show(x, y, button);
            if (!Keys || key.AltGr || !(key.Ctrl || key.Alt || key.Shift || key.Win)) return;
            var name = button == MouseButtonKind.Left ? "Sol tık" : button == MouseButtonKind.Right ? "Sağ tık" : "Orta tık";
            _hud.Push(new KeyNote(KeyLabeler.Prefix(key.Ctrl, key.Alt, key.Shift, key.Win) + name, false));
        }

        public void Dispose()
        {
            _watcher.Dispose();
            _hud.Close();
            _rings.Dispose();
        }
    }
}
