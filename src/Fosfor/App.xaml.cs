using System;
using System.Drawing;
using System.Windows;
using Common;
using Fosfor.Core;

namespace Fosfor
{
    public partial class App : Application
    {
        private AppHost? _host;
        private DrawSession? _draw;
        private Presenter? _presenter;
        private HotkeyManager? _hotkeys;
        private Tray? _tray;
        private SettingsStore<FosforSettings>? _store;
        private FosforSettings _settings = new FosforSettings();
        private MainWindow? _window;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            _host = new AppHost("Fosfor", e.Args);
            if (!_host.IsFirst) { _host.SignalFirst(); Shutdown(); return; }
            _host.CatchCrashes(this);

            _store = new SettingsStore<FosforSettings>(_host.DataFolder, "ayarlar.json");
            _settings = _store.Load();
            _settings.Normalize();

            Theme.Start("#D9F443", "#587300", "#1A1F05", "#FFFFFF", _host.ForceDark);
            _draw = new DrawSession(_settings, Save);
            _presenter = new Presenter(_settings);
            _hotkeys = new HotkeyManager();
            _window = new MainWindow(_draw, _presenter, _hotkeys, _settings, Save);
            MainWindow = _window;
            _window.HiddenToTray += OnHiddenToTray;

            using (var stream = GetResourceStream(new Uri("Assets/app.ico", UriKind.Relative)).Stream)
                _tray = new Tray("Fosfor", new Icon(stream, System.Windows.Forms.SystemInformation.SmallIconSize), ShowWindow);
            var draw = _tray.Add("Ekrana çiz", () => _draw.Go(_draw.State == DrawState.Off ? DrawState.Drawing : DrawState.Off));
            var keys = _tray.Add("Tuşları göster", () => _presenter.Set(!_presenter.Keys, _presenter.Clicks));
            var clicks = _tray.Add("Tıklamaları göster", () => _presenter.Set(_presenter.Keys, !_presenter.Clicks));
            _tray.Add("Pencereyi aç", ShowWindow);
            _tray.AddLine();
            _tray.Add("Çık", AppHost.Quit);
            _tray.OnOpening(() =>
            {
                draw.Text = _draw.State == DrawState.Off ? "Ekrana çiz" : "Çizimi bitir";
                keys.Checked = _presenter.Keys;
                clicks.Checked = _presenter.Clicks;
            });

            _host.OnShowRequested(ShowWindow);
            if (!_host.StartHidden) ShowWindow();
        }

        private void ShowWindow()
        {
            if (_window == null) return;
            _window.Show();
            if (_window.WindowState == WindowState.Minimized) _window.WindowState = WindowState.Normal;
            _window.Activate();
        }

        private void OnHiddenToTray()
        {
            if (_settings.TrayHintShown) return;
            _settings.TrayHintShown = true;
            Save();
            _tray?.Tell("Fosfor burada çalışmaya devam ediyor", "Kapatmak için simgeye sağ tıkla, Çık'ı seç.");
        }

        private void Save() => _store?.Save(_settings);

        protected override void OnExit(ExitEventArgs e)
        {
            Theme.Stop();
            if (_window != null) Save();
            _draw?.Dispose();
            _presenter?.Dispose();
            _hotkeys?.Dispose();
            _tray?.Dispose();
            _host?.Dispose();
            base.OnExit(e);
        }
    }
}
