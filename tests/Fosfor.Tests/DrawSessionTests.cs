using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using Common.Tests;
using Fosfor.Core;
using Fosfor.Native;
using Xunit;

namespace Fosfor.Tests
{
    /// <summary>Çizim akışının tamamı; sonuç gerçek pencerenin görüntüsünden okunur.</summary>
    [Trait("Category", "Desktop")]
    public sealed class DrawSessionTests : IDisposable
    {
        private readonly FosforSettings _settings = new FosforSettings();
        private readonly DrawSession _draw;
        private int _saves;

        public DrawSessionTests()
        {
            _draw = WpfHost.Do(() => { var d = new DrawSession(_settings, () => _saves++); d.Go(DrawState.Drawing); return d; });
        }

        private static IntPtr Layer => WindowTools.Of(Process.GetCurrentProcess().Id, "Fosfor çizim katmanı").FirstOrDefault();

        private void Drag(bool shift, params (int X, int Y)[] points)
        {
            WpfHost.Do(() =>
            {
                _draw.Begin(0, new System.Windows.Point(points[0].X, points[0].Y));
                foreach (var p in points) _draw.Move(new System.Windows.Point(p.X, p.Y), shift);
                _draw.End();
            });
        }

        private static void Expect(string what, int x, int y, Func<Color, bool> ok)
        {
            Color seen = default;
            try { Wait.Until(what, () => { WpfHost.Settle(); using var bmp = WindowTools.Picture(Layer); return ok(seen = bmp.GetPixel(x, y)); }, 3000); }
            catch (TimeoutException) { throw new Xunit.Sdk.XunitException($"{what} ({x},{y}): {seen}"); }
        }

        private static bool Red(Color c) => c.R > 200 && c.G < 90 && c.B < 110;
        private static bool Empty(Color c) => c.R < 8 && c.G < 8 && c.B < 8;
        private void Tool(InkTool tool) => WpfHost.Do(() => _draw.SetTool(tool));

        [Fact]
        public void Her_arac_dogru_yere_cizer()
        {
            Drag(false, (300, 400), (350, 400), (420, 400), (500, 400));
            Expect("kalem", 400, 400, Red); Expect("kalemin yanı", 400, 412, Empty);
            Tool(InkTool.Box); Drag(false, (600, 300), (700, 380), (800, 500));
            Expect("kutu üst", 700, 300, Red); Expect("kutu sağ", 800, 400, Red); Expect("kutu içi", 700, 400, Empty);
            Tool(InkTool.Ellipse); Drag(false, (900, 300), (1100, 500));
            Expect("daire üst", 1000, 300, Red); Expect("daire köşesi", 903, 303, Empty);
            Tool(InkTool.Line); Drag(true, (300, 600), (500, 612));
            Expect("shift düz çizgi", 450, 600, Red); Expect("eğri değil", 490, 612, Empty);
            Tool(InkTool.Arrow); Drag(false, (300, 700), (500, 700));
            Expect("ok gövdesi", 400, 700, Red); Expect("ok ucu", 481, 710, Red);
            Tool(InkTool.Pen); Drag(false, (300, 800));
            Expect("tek nokta", 300, 800, Red);
            Tool(InkTool.Highlighter); Drag(false, (600, 700), (700, 700), (800, 700));
            Expect("fosforlu yarı saydam", 700, 700, c => c.G > 60 && c.G < 150 && c.B < 60);
        }

        [Fact]
        public void Geri_al_yinele_sil_temizle_ekrana_yansir()
        {
            Drag(false, (300, 400), (400, 400), (500, 400));
            Tool(InkTool.Box); Drag(false, (600, 300), (800, 500));
            WpfHost.Do(_draw.Board.Undo); Expect("geri alındı", 700, 300, Empty);
            WpfHost.Do(_draw.Board.Redo); Expect("yinelendi", 700, 300, Red);
            Tool(InkTool.Eraser); Drag(false, (400, 370), (400, 430));
            Expect("silindi", 350, 400, Empty); Expect("kutu duruyor", 700, 300, Red);
            WpfHost.Do(_draw.Board.Undo); Expect("silme geri alındı", 350, 400, Red);
            WpfHost.Do(_draw.Board.Clear); Expect("temizlendi", 350, 400, Empty); Expect("temizlendi", 700, 300, Empty);
        }

        [Fact]
        public void Fare_kipinde_cizim_durur_yeni_cizim_olmaz()
        {
            Drag(false, (300, 400), (400, 400), (500, 400));
            WpfHost.Do(() => _draw.Go(DrawState.Pointing));
            Assert.NotEqual(0, WindowTools.ExStyle(Layer) & 0x20);
            Expect("duruyor", 400, 400, Red);
            Drag(false, (300, 600), (500, 600));
            Expect("çizmedi", 400, 600, Empty);
        }

        [Fact]
        public void Yarida_kesilen_cizgi_iz_birakmaz()
        {
            WpfHost.Do(() =>
            {
                _draw.Begin(0, new System.Windows.Point(300, 400));
                _draw.Move(new System.Windows.Point(500, 400), false);
                _draw.Go(DrawState.Pointing);
                _draw.End();
            });
            Assert.Empty(_draw.Board.Shapes);
            Expect("iz yok", 400, 400, Empty);
        }

        [Fact]
        public void Kendiliginden_silinen_cizim_kaybolur()
        {
            WpfHost.Do(() => _draw.SetFading(true));
            Drag(false, (300, 400), (400, 400), (500, 400));
            Expect("çizildi", 400, 400, Red);
            WpfHost.Settle(3750);
            Expect("kayboldu", 400, 400, Empty);
            Assert.False(WpfHost.Do(() => _draw.Board.CanUndo));
        }

        [Fact]
        public void Kapatip_acinca_ekran_temizdir()
        {
            Drag(false, (300, 400), (500, 400));
            WpfHost.Do(() => _draw.Go(DrawState.Off));
            Assert.Equal(IntPtr.Zero, Layer);
            WpfHost.Do(() => _draw.Go(DrawState.Drawing));
            Expect("temiz", 400, 400, Empty);
        }

        [Fact]
        public void Alt_F4_katmani_yarim_birakmaz()
        {
            Drag(false, (300, 400), (500, 400));
            WindowTools.RequestClose(Layer);
            Wait.Until("çizim kapandı", () => WpfHost.Do(() => _draw.State) == DrawState.Off, 2000);
            Assert.Equal(IntPtr.Zero, Layer);
            WpfHost.Do(() => _draw.Go(DrawState.Drawing));
            Drag(false, (300, 400), (500, 400));
            Expect("yeniden çizer", 400, 400, Red);
        }

        [Fact]
        public void Degismeyen_kalinlik_diske_yazilmaz()
        {
            WpfHost.Do(() => { _draw.SetSize(2); var before = _saves; _draw.SetSize(3); _draw.SetSize(9); Assert.Equal(before, _saves); });
        }

        [Fact]
        public void Renk_secimi_araca_gore_saklanir()
        {
            WpfHost.Do(() =>
            {
                _draw.SetTool(InkTool.Highlighter); _draw.SetColor(3);
                _draw.SetTool(InkTool.Pen); Assert.Equal(0, _draw.CurrentColor);
                _draw.SetTool(InkTool.Eraser); _draw.SetColor(4);
                Assert.Equal(InkTool.Pen, _settings.Tool); Assert.Equal(4, _settings.InkColor); Assert.Equal(3, _settings.MarkerColor);
                _draw.SetSize(99); Assert.Equal(2, _settings.Size);
            });
            Assert.True(_saves > 0);
        }

        [Fact]
        public void Uzun_cizimde_takilma_olmaz()
        {
            var clock = Stopwatch.StartNew();
            WpfHost.Do(() =>
            {
                _draw.Begin(0, new System.Windows.Point(200, 500));
                for (var i = 0; i < 3000; i++) _draw.Move(new System.Windows.Point(200 + i % 1500, 500 + 200 * Math.Sin(i / 40.0)), false);
                _draw.End();
            });
            WpfHost.Settle();
            Assert.True(clock.ElapsedMilliseconds < 3000, clock.ElapsedMilliseconds + " ms / 3000 hareket");
        }

        public void Dispose() => WpfHost.Do(_draw.Dispose);
    }

    [Trait("Category", "Desktop")]
    public sealed class HudTests
    {
        private static IntPtr Window(string title) => WindowTools.Of(Process.GetCurrentProcess().Id, title).FirstOrDefault();

        [Fact]
        public void Tus_gostergesi_acilir_sonra_kaybolur()
        {
            var hud = WpfHost.Do(() => new KeyHud());
            WpfHost.Do(() => { hud.Push(new KeyNote("Ctrl + Z", false)); hud.Push(new KeyNote("Ctrl + Z", false)); hud.Push(new KeyNote("merhaba", true)); });
            WpfHost.Settle(100);
            Assert.NotEqual(IntPtr.Zero, Window("Fosfor tuşları"));
            Assert.NotEqual(0, WindowTools.ExStyle(Window("Fosfor tuşları")) & 0x20);
            var file = Environment.GetEnvironmentVariable("FOSFOR_RESIM");
            if (file != null) using (var bmp = WindowTools.Picture(Window("Fosfor tuşları"))) bmp.Save(file);
            Wait.Until("kayboldu", () => Window("Fosfor tuşları") == IntPtr.Zero);
            WpfHost.Do(hud.Close);
        }

        [Fact]
        public void Hizli_tiklamalarda_halkalar_acilir_ve_kapanir()
        {
            var rings = WpfHost.Do(() => new ClickRings());
            WpfHost.Do(() => { for (var i = 0; i < 20; i++) rings.Show(200 + i * 10, 200, (MouseButtonKind)(i % 3)); });
            WpfHost.Settle(50);
            Assert.InRange(WindowTools.Of(Process.GetCurrentProcess().Id, "Fosfor tıklaması").Count, 1, 6);
            Wait.Until("kapandı", () => Window("Fosfor tıklaması") == IntPtr.Zero);
            WpfHost.Do(rings.Dispose);
        }

        [UnlockedFact]
        public void Caps_Lock_harfin_buyuklugune_yansir()
        {
            var me = Process.GetCurrentProcess().Id;
            using var windows = new TestWindows();
            windows.Front(windows.Open(new Rectangle(50, 50, 300, 200), Color.White, "Yazı"));
            var typed = new System.Collections.Concurrent.ConcurrentQueue<string>();
            using var watcher = new InputWatcher();
            watcher.KeyPressed += key => { if (key.Vk == 'A') typed.Enqueue(key.Typed); };
            watcher.Watch(true, false);
            SendKeys2.Tap(me, (byte)'A');
            SendKeys2.Tap(me, 0x14);
            try { SendKeys2.Tap(me, (byte)'A'); }
            finally { SendKeys2.Tap(me, 0x14); }
            SendKeys2.Tap(me, (byte)'A');
            Wait.Until("üç harf", () => typed.Count == 3);
            var letters = typed.ToArray();
            Assert.Equal(letters[0], letters[2]);
            Assert.NotEqual(letters[0], letters[1]);
            Assert.Equal("a", letters[1].ToLowerInvariant());
        }

        [Fact]
        public void Dinleyici_defalarca_acilip_kapanir()
        {
            using var watcher = new InputWatcher();
            for (var i = 0; i < 20; i++) watcher.Watch(i % 2 == 0, i % 3 == 0);
            watcher.Watch(false, false);
            Assert.False(watcher.Keys || watcher.Clicks);
        }
    }
}
