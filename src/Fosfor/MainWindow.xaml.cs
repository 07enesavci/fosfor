using System;
using System.ComponentModel;
using System.Windows;
using Common;
using Fosfor.Core;

namespace Fosfor
{
    public partial class MainWindow : Window
    {
        private readonly DrawSession _draw;
        private readonly Presenter _presenter;
        private readonly FosforSettings _settings;
        private readonly Action _save;

        internal MainWindow(DrawSession draw, Presenter presenter, HotkeyManager hotkeys, FosforSettings settings, Action save)
        {
            _draw = draw;
            _presenter = presenter;
            _settings = settings;
            _save = save;
            InitializeComponent();

            (settings.ShowEveryKey ? EveryKey : ShortcutsOnly).IsChecked = true;
            BindKey(DrawKey, hotkeys, 1, settings.DrawKey, _draw.Toggle, code => settings.DrawKey = code);
            BindKey(KeysKey, hotkeys, 2, settings.KeysKey, () => Watch(!_presenter.Keys, _presenter.Clicks), code => settings.KeysKey = code);
            _draw.StateChanged += Refresh;
            _presenter.Changed += Refresh;
            Refresh();
        }

        public event Action? HiddenToTray;

        private void BindKey(HotkeyBox box, HotkeyManager hotkeys, int id, string code, Action action, Action<string> store)
        {
            box.Manager = hotkeys;
            box.Value = Hotkey.Parse(code, default);
            box.ShowTaken(!hotkeys.Set(id, box.Value, action));
            box.Picked = hotkey =>
            {
                if (!hotkeys.Set(id, hotkey, action)) return false;
                store(hotkey.Code);
                _save();
                return true;
            };
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            Theme.Frame(this);
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (AppHost.Quitting || Application.Current == null || Dispatcher.HasShutdownStarted) return;
            e.Cancel = true;
            Hide();
            HiddenToTray?.Invoke();
        }

        private void OnDraw(object sender, RoutedEventArgs e)
        {
            if (_draw.State != DrawState.Off) { _draw.Go(DrawState.Off); return; }
            WindowState = WindowState.Minimized; // çizilecek yerin önünden çekil
            _draw.Go(DrawState.Drawing);
        }

        private void OnKeys(object sender, RoutedEventArgs e) => Watch(KeysSwitch.IsChecked == true, _presenter.Clicks);
        private void OnClicks(object sender, RoutedEventArgs e) => Watch(_presenter.Keys, ClicksSwitch.IsChecked == true);

        private void Watch(bool keys, bool clicks)
        {
            if (keys == _presenter.Keys && clicks == _presenter.Clicks) return;
            if (!_presenter.Set(keys, clicks))
                MessageBox.Show(this, "Windows, tuş ve tıklamaları izlemeye izin vermedi. Programı yeniden başlatmayı dene.", "Fosfor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void OnKeyMode(object sender, RoutedEventArgs e)
        {
            var every = EveryKey.IsChecked == true;
            KeyHint.Text = every
                ? "Dikkat: yazdığın her harf ekranda görünür. Şifre yazmadan önce kapat."
                : "Ctrl, Alt ve Win'li tuşlar ile F1, Esc gibi tuşlar görünür. Yazdıkların görünmez.";
            KeyHint.SetResourceReference(ForegroundProperty, every ? "Danger" : "Ink2");
            if (_settings.ShowEveryKey == every) return;
            _settings.ShowEveryKey = every;
            _save();
        }

        private void Refresh()
        {
            DrawButton.Content = _draw.State == DrawState.Off ? "Ekrana çiz" : "Çizimi bitir";
            KeysSwitch.IsChecked = _presenter.Keys;
            ClicksSwitch.IsChecked = _presenter.Clicks;
        }
    }
}
