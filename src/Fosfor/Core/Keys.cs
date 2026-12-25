using System;
using System.Collections.Generic;
using System.Globalization;

namespace Fosfor.Core
{
    public struct KeyPress
    {
        public int Vk;
        public bool Extended;
        public bool Ctrl, Alt, Shift, Win;
        /// <summary>Türkçe klavyede @ € gibi karakterleri yazan sağ Alt. Kısayol sayılmaz.</summary>
        public bool AltGr;
        /// <summary>Tuşun yalın karakteri (Shift ve AltGr yok).</summary>
        public string Plain;
        /// <summary>O an yazılacak karakter.</summary>
        public string Typed;
    }

    public readonly struct KeyNote
    {
        public KeyNote(string text, bool isTyping) { Text = text; IsTyping = isTyping; }
        public string Text { get; }
        /// <summary>Yazı yazma: harfler tek kutuda birikir.</summary>
        public bool IsTyping { get; }
    }

    public static class KeyLabeler
    {
        private static readonly CultureInfo Turkish = new CultureInfo("tr-TR");

        private static readonly Dictionary<int, string> Special = new Dictionary<int, string>
        {
            [0x09] = "Tab", [0x0D] = "Enter", [0x1B] = "Esc", [0x13] = "Pause", [0x2C] = "Print Screen", [0x91] = "Scroll Lock",
            [0x21] = "Page Up", [0x22] = "Page Down", [0x23] = "End", [0x24] = "Home",
            [0x25] = "←", [0x26] = "↑", [0x27] = "→", [0x28] = "↓", [0x2D] = "Insert", [0x2E] = "Delete",
            [0x5D] = "Menü", [0xAD] = "Sessiz", [0xAE] = "Ses −", [0xAF] = "Ses +",
            [0xB0] = "Sonraki parça", [0xB1] = "Önceki parça", [0xB2] = "Durdur", [0xB3] = "Oynat / Duraklat",
        };

        /// <summary>Yalnızca bütün tuşlar gösterilirken görünür; şifre yazarken uzunluğu ele verirler.</summary>
        private static readonly Dictionary<int, string> Typing = new Dictionary<int, string> { [0x08] = "Geri sil", [0x20] = "Boşluk", [0x14] = "Caps Lock", [0x90] = "Num Lock" };

        public static bool IsModifier(int vk) => vk >= 0x10 && vk <= 0x12 || vk >= 0xA0 && vk <= 0xA5 || vk == 0x5B || vk == 0x5C;

        /// <returns>Gösterilmeyecekse null.</returns>
        public static KeyNote? Label(KeyPress key, bool everything)
        {
            if (IsModifier(key.Vk) || key.Vk == 0xE7 || key.Vk == 0xFF) return null;

            var shortcut = key.Win || !key.AltGr && (key.Ctrl || key.Alt);
            var name = NameOf(key.Vk, out var typing);
            if (!shortcut)
            {
                if (name == null || typing)
                {
                    if (!everything) return null;
                    if (key.Vk == 0x20) return new KeyNote(" ", true);
                    if (name == null)
                    {
                        var text = Printable(key.Typed) ? key.Typed : Printable(key.Plain) ? key.Plain : null;
                        return text == null ? (KeyNote?)null : new KeyNote(text, true);
                    }
                }
                return new KeyNote((key.Shift ? "Shift + " : "") + name, false);
            }

            if (name == null) name = Printable(key.Plain) ? key.Plain.ToUpper(Turkish) : Letter(key.Vk);
            if (name == null) return null;
            return new KeyNote(Prefix(key.Ctrl && !key.AltGr, key.Alt && !key.AltGr, key.Shift, key.Win) + name, false);
        }

        public static string Prefix(bool ctrl, bool alt, bool shift, bool win) =>
            (win ? "Win + " : "") + (ctrl ? "Ctrl + " : "") + (alt ? "Alt + " : "") + (shift ? "Shift + " : "");

        private static string? NameOf(int vk, out bool typing)
        {
            typing = Typing.TryGetValue(vk, out var name);
            if (typing || Special.TryGetValue(vk, out name)) return name;
            return vk >= 0x70 && vk <= 0x87 ? "F" + (vk - 0x6F) : null;
        }

        private static string? Letter(int vk) => vk >= '0' && vk <= '9' || vk >= 'A' && vk <= 'Z' ? ((char)vk).ToString() : null;

        private static bool Printable(string? text) => !string.IsNullOrEmpty(text) && !char.IsControl(text![0]) && text[0] != ' ';
    }

    public sealed class FeedItem
    {
        public string Text = "";
        public bool IsTyping;
        public int Count = 1;
        public TimeSpan LastAt;
        public string Shown => Count > 1 ? Text + "  ×" + Count : Text;
    }

    /// <summary>Ekranda duran son tuşlar.</summary>
    public sealed class KeyFeed
    {
        public static readonly TimeSpan Life = TimeSpan.FromMilliseconds(1800);
        public const int MaxItems = 4;
        public const int MaxTyping = 28;

        private readonly List<FeedItem> _items = new List<FeedItem>();
        public IReadOnlyList<FeedItem> Items => _items;

        public void Push(KeyNote note, TimeSpan now)
        {
            Expire(now);
            var last = _items.Count > 0 ? _items[_items.Count - 1] : null;
            if (last != null && note.IsTyping && last.IsTyping)
            {
                last.Text += note.Text;
                if (last.Text.Length > MaxTyping) last.Text = "…" + last.Text.Substring(last.Text.Length - MaxTyping + 1);
                last.LastAt = now;
                return;
            }
            if (last != null && !note.IsTyping && !last.IsTyping && last.Text == note.Text)
            {
                last.Count++;
                last.LastAt = now;
                return;
            }
            if (note.IsTyping && note.Text == " ") return; // boş kutu açma
            _items.Add(new FeedItem { Text = note.Text, IsTyping = note.IsTyping, LastAt = now });
            if (_items.Count > MaxItems) _items.RemoveAt(0);
        }

        public bool Expire(TimeSpan now) => _items.RemoveAll(i => now - i.LastAt >= Life) > 0;
        public void Clear() => _items.Clear();
    }
}
