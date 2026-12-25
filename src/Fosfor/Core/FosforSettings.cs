using System;
using System.Windows.Input;
using Common;

namespace Fosfor.Core
{
    public sealed class FosforSettings
    {
        public static readonly Hotkey DefaultDraw = new Hotkey(ModifierKeys.Control, Key.F11);
        public static readonly Hotkey DefaultKeys = new Hotkey(ModifierKeys.Control | ModifierKeys.Shift, Key.F11);

        public string DrawKey { get; set; } = DefaultDraw.Code;
        public string KeysKey { get; set; } = DefaultKeys.Code;
        public bool ShowEveryKey { get; set; }
        public InkTool Tool { get; set; } = InkTool.Pen;
        public int InkColor { get; set; }
        public int MarkerColor { get; set; } = 1;
        public int Size { get; set; } = 1;
        public bool Fading { get; set; }
        public bool TrayHintShown { get; set; }

        public void Normalize()
        {
            DrawKey = Hotkey.Parse(DrawKey, DefaultDraw).Code;
            KeysKey = Hotkey.Parse(KeysKey, DefaultKeys).Code;
            if (DrawKey == KeysKey) { DrawKey = DefaultDraw.Code; KeysKey = DefaultKeys.Code; }
            if (!Enum.IsDefined(typeof(InkTool), Tool)) Tool = InkTool.Pen;
            InkColor = Clamp(InkColor, Palette.Colors.Length);
            MarkerColor = Clamp(MarkerColor, Palette.Colors.Length);
            Size = Clamp(Size, Palette.Sizes.Length);
        }

        private static int Clamp(int value, int count) => Math.Max(0, Math.Min(count - 1, value));
    }

    public static class Palette
    {
        public static readonly (string Name, System.Windows.Media.Color Color)[] Colors =
        {
            ("Kırmızı", Rgb(0xFF3347)), ("Fosfor", Rgb(0xD9F443)), ("Turuncu", Rgb(0xFF9F1C)),
            ("Mavi", Rgb(0x2E9BFF)), ("Beyaz", Rgb(0xFFFFFF)), ("Siyah", Rgb(0x15161A)),
        };

        public static readonly double[] Sizes = { 3, 6, 11 };

        /// <summary>Fosforlu kalem aynı ayarda kalemden kalındır.</summary>
        public static double Thickness(InkTool tool, int size) => Sizes[size] * (tool == InkTool.Highlighter ? 4 : 1);

        private static System.Windows.Media.Color Rgb(int v) =>
            System.Windows.Media.Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
    }
}
