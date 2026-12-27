using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Automation;
using Common.Tests;
using Xunit;

namespace Fosfor.Tests
{
    [Trait("Category", "Desktop")]
    public sealed class DesktopTests : IDisposable
    {
        private readonly RunningApp _app;
        private readonly AutomationElement _main;

        public DesktopTests()
        {
            _app = new RunningApp(new Uri(typeof(App).Assembly.CodeBase).LocalPath);
            try { _main = _app.Window("Fosfor"); }
            catch { _app.Dispose(); throw; }
        }

        private IntPtr Overlay() => (IntPtr)Wait.For("katman", () => WindowTools.Of(_app.Process.Id, "Fosfor çizim katmanı").Cast<object>().FirstOrDefault());
        private AutomationElement Toolbar() => _app.Window("Fosfor araçları");
        private void Draw() => RunningApp.Press(RunningApp.ById(_main, "DrawButton"));
        /// <summary>Pencereyi öne alıp düğmeye gerçek fareyle basar.</summary>
        private void DrawForReal(TestWindows windows)
        {
            windows.Front(new IntPtr(_main.Current.NativeWindowHandle), "Fosfor");
            WindowTools.RealClick(_app.Process.Id, RunningApp.ById(_main, "DrawButton"));
            Overlay();
            Thread.Sleep(400);
        }

        private static bool Red(Color c) => c.R > 200 && c.G < 90 && c.B < 110;

        [Fact]
        public void Katman_acilir_fare_kipine_gecer_ve_kapanir()
        {
            Draw();
            var overlay = Overlay();
            var bar = Toolbar();
            Assert.False(RunningApp.Find(bar, "Geri al").Current.IsEnabled);
            Wait.Until("çizim kipi", () => (WindowTools.ExStyle(overlay) & 0x20) == 0);
            RunningApp.Press(RunningApp.Find(bar, "Fareyi kullan"));
            Wait.Until("tıklama geçirgen", () => (WindowTools.ExStyle(overlay) & 0x20) != 0);
            RunningApp.Press(RunningApp.Find(bar, "Kalem"));
            Wait.Until("yeniden çizim", () => (WindowTools.ExStyle(overlay) & 0x20) == 0);
            RunningApp.Press(RunningApp.Find(bar, "Bitir"));
            Wait.Until("katman kapandı", () => WindowTools.Of(_app.Process.Id, "Fosfor çizim katmanı").Count == 0);
            Assert.False(_app.Process.HasExited);
        }

        [UnlockedFact]
        public void Gercek_fareyle_cizilir()
        {
            using var windows = new TestWindows();
            windows.Open(System.Windows.Forms.Screen.PrimaryScreen.Bounds, Color.White, "Zemin");
            DrawForReal(windows);
            WindowTools.RealDrag(_app.Process.Id, (300, 400), (350, 400), (420, 400), (500, 400));
            Wait.Until("ekranda kırmızı çizgi", () => Red(ScreenPixels.At(400, 400)));
            SendKeys2.Tap(_app.Process.Id, 0x11, (byte)'Z');
            Wait.Until("Ctrl + Z geri aldı", () => !Red(ScreenPixels.At(400, 400)));
        }

        [Fact]
        public void Secilen_arac_ve_renk_yeniden_acinca_durur()
        {
            Draw();
            RunningApp.Press(RunningApp.Find(Toolbar(), "Ok"));
            RunningApp.Press(RunningApp.Find(Toolbar(), "Mavi"));
            RunningApp.Press(RunningApp.Find(Toolbar(), "Kalın"));
            Wait.Until("kayıt", () => { var t = _app.ReadData("ayarlar.json"); return t.Contains("\"Tool\":3") && t.Contains("\"InkColor\":3") && t.Contains("\"Size\":2"); });
        }

        [Fact]
        public void Anahtarlar_dinleyiciyi_acar_kapatir()
        {
            foreach (var id in new[] { "KeysSwitch", "ClicksSwitch", "KeysSwitch", "ClicksSwitch" })
            {
                var element = RunningApp.ById(_main, id);
                var toggle = (TogglePattern)element.GetCurrentPattern(TogglePattern.Pattern);
                var before = toggle.Current.ToggleState;
                toggle.Toggle();
                Wait.Until(id, () => toggle.Current.ToggleState != before);
            }
            _app.ThrowIfCrashed();
        }

        [UnlockedFact]
        public void Gercek_tuslar_gosterilir_yazilan_harf_gosterilmez()
        {
            using var windows = new TestWindows();
            var writing = windows.Open(new Rectangle(50, 50, 300, 200), Color.White, "Yazı");
            RunningApp.Press(RunningApp.ById(_main, "KeysSwitch"));
            windows.Front(writing);
            var me = System.Diagnostics.Process.GetCurrentProcess().Id;
            SendKeys2.Tap(me, (byte)'A');
            Thread.Sleep(300);
            Assert.Empty(WindowTools.Of(_app.Process.Id, "Fosfor tuşları"));
            SendKeys2.Tap(me, 0x11, 0x87); // Ctrl + F24
            Wait.Until("gösterge açıldı", () => WindowTools.Of(_app.Process.Id, "Fosfor tuşları").Count == 1);
            Wait.Until("gösterge kapandı", () => WindowTools.Of(_app.Process.Id, "Fosfor tuşları").Count == 0);
        }

        [UnlockedFact]
        public void Esc_kapatir()
        {
            using var windows = new TestWindows();
            DrawForReal(windows);
            SendKeys2.Tap(_app.Process.Id, 0x1B);
            Wait.Until("kapandı", () => WindowTools.Of(_app.Process.Id, "Fosfor çizim katmanı").Count == 0);
        }

        [Fact]
        public void Cizerken_oturum_kapanirsa_temiz_kapanir()
        {
            Draw();
            Overlay();
            _app.EndSession();
            Assert.Contains("\"TrayHintShown\":false", _app.ReadData("ayarlar.json")); // ipucu boşa harcanmaz
        }

        public void Dispose() => _app.Dispose();
    }
}
