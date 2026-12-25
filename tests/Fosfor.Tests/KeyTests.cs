using System;
using System.Linq;
using Fosfor.Core;
using Xunit;

namespace Fosfor.Tests
{
    public class KeyTests
    {
        private static KeyPress Key(int vk, string plain = "", string? typed = null, string mods = "") => new KeyPress
        {
            Vk = vk, Plain = plain, Typed = typed ?? plain,
            Ctrl = mods.Contains("c") || mods.Contains("g"), Alt = mods.Contains("a") || mods.Contains("g"),
            Shift = mods.Contains("s"), Win = mods.Contains("w"), AltGr = mods.Contains("g"),
        };

        private static string? Label(KeyPress key, bool everything = false) => KeyLabeler.Label(key, everything)?.Text;

        [Fact]
        public void Kisayollar()
        {
            Assert.Equal("Ctrl + C", Label(Key('C', "c", mods: "c")));
            Assert.Equal("Win + Shift + S", Label(Key('S', "s", mods: "ws")));
            Assert.Equal("Alt + Tab", Label(Key(0x09, mods: "a")));
            Assert.Equal("Ctrl + Boşluk", Label(Key(0x20, " ", mods: "c")));
            Assert.Equal("F5", Label(Key(0x74)));
            Assert.Equal("Shift + F10", Label(Key(0x79, mods: "s")));
            Assert.Equal("Esc", Label(Key(0x1B, "\u001b")));
        }

        [Fact]
        public void Turkce_harfler_dogru_buyur()
        {
            Assert.Equal("Ctrl + İ", Label(Key(0xDE, "i", mods: "c")));
            Assert.Equal("Ctrl + I", Label(Key('I', "ı", mods: "c")));
            Assert.Equal("Ctrl + Ş", Label(Key(0xBA, "ş", mods: "c")));
        }

        [Theory]
        [InlineData('A', "a", "")]
        [InlineData('A', "a", "s")]
        [InlineData('1', "1", "")]
        [InlineData(0x20, " ", "")]   // boşluk ve geri silme şifrenin uzunluğunu ele verir
        [InlineData(0x08, "\b", "")]
        [InlineData(0x14, "", "")]
        [InlineData('Q', "q", "g")]   // AltGr + Q = @
        public void Kisayol_kipinde_yazilanlar_asla_gorunmez(int vk, string plain, string mods) =>
            Assert.Null(Label(Key(vk, plain, mods: mods)));

        [Fact]
        public void Butun_tuslar_kipi()
        {
            Assert.Equal("a", Label(Key('A', "a"), true));
            Assert.Equal("A", Label(Key('A', "a", "A", "s"), true));
            Assert.Equal("@", Label(Key('Q', "q", "@", "g"), true));
            Assert.Equal("Geri sil", Label(Key(0x08, "\b"), true));
        }

        [Fact]
        public void Yalniz_degistirici_gosterilmez()
        {
            foreach (var vk in new[] { 0x10, 0x11, 0x12, 0xA0, 0xA2, 0xA5, 0x5B, 0xE7 }) Assert.Null(Label(Key(vk, mods: "c"), true));
        }

        private static TimeSpan S(double s) => TimeSpan.FromSeconds(s);

        [Fact]
        public void Ayni_kisayol_sayilir_yazi_birikir_eskiler_kaybolur()
        {
            var feed = new KeyFeed();
            feed.Push(new KeyNote("Ctrl + Z", false), S(0));
            feed.Push(new KeyNote("Ctrl + Z", false), S(1));
            Assert.Equal("Ctrl + Z  ×2", feed.Items.Single().Shown);
            foreach (var c in "iyi gün") feed.Push(new KeyNote(c.ToString(), true), S(1.1));
            Assert.Equal("iyi gün", feed.Items.Last().Shown);
            Assert.True(feed.Expire(S(2.85)));
            Assert.Equal("iyi gün", feed.Items.Single().Shown);
            Assert.True(feed.Expire(S(3)));
            Assert.Empty(feed.Items);
        }

        [Fact]
        public void Uzun_yazi_ve_cok_tus_tasmaz()
        {
            var feed = new KeyFeed();
            for (var i = 0; i < 100; i++) feed.Push(new KeyNote("x", true), S(0));
            Assert.Equal(KeyFeed.MaxTyping, feed.Items.Single().Text.Length);
            for (var i = 1; i < 9; i++) feed.Push(new KeyNote("F" + i, false), S(0));
            Assert.Equal(KeyFeed.MaxItems, feed.Items.Count);
        }

        [Fact]
        public void Bos_kutu_acilmaz() { var feed = new KeyFeed(); feed.Push(new KeyNote(" ", true), S(0)); Assert.Empty(feed.Items); }
    }
}
