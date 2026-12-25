using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using Fosfor.Core;
using Xunit;

namespace Fosfor.Tests
{
    public class InkTests
    {
        private static InkShape Shape(InkTool tool, params (double X, double Y)[] points)
        {
            var shape = new InkShape(tool, Colors.Red, 4, 0, new Point(points[0].X, points[0].Y));
            foreach (var p in points.Skip(1)) shape.Points.Add(new Point(p.X, p.Y));
            return shape;
        }

        private static InkShape Line(double y) => Shape(InkTool.Line, (0, y), (100, y));

        [Fact]
        public void Geri_al_ve_yinele()
        {
            var board = new InkBoard();
            InkShape a = Line(10), b = Line(50);
            board.Add(a); board.Add(b);
            board.Undo(); Assert.Equal(new[] { a }, board.Shapes);
            board.Undo(); Assert.Empty(board.Shapes); Assert.False(board.CanUndo);
            board.Undo(); Assert.Empty(board.Shapes);
            board.Redo(); board.Redo(); Assert.Equal(new[] { a, b }, board.Shapes);
            Assert.False(board.CanRedo);
            board.Undo(); board.Add(Line(90)); Assert.False(board.CanRedo);
        }

        [Fact]
        public void Hepsini_sil_geri_alinir()
        {
            var board = new InkBoard();
            board.Add(Line(10)); board.Add(Line(20));
            board.Clear(); Assert.Empty(board.Shapes);
            board.Undo(); Assert.Equal(2, board.Shapes.Count);
        }

        [Fact]
        public void Silginin_bir_suruklemesi_tek_adimdir()
        {
            var board = new InkBoard();
            for (var y = 10; y <= 50; y += 20) board.Add(Line(y));
            board.BeginErase();
            board.EraseAt(0, new Point(50, 0), new Point(50, 60), 8); // hızlı sürükleme, arada nokta yok
            board.EndErase();
            Assert.Empty(board.Shapes);
            board.Undo(); Assert.Equal(3, board.Shapes.Count);
        }

        [Fact]
        public void Silgi_bosa_giderse_gecmise_yazilmaz_baska_ekrani_silmez()
        {
            var board = new InkBoard();
            board.Add(Line(10));
            board.BeginErase(); board.EraseAt(0, new Point(50, 80), new Point(60, 90), 8); board.EndErase();
            board.BeginErase(); board.EraseAt(1, new Point(50, 10), new Point(50, 10), 8); board.EndErase();
            Assert.Single(board.Shapes);
            board.Undo(); Assert.Empty(board.Shapes);
        }

        [Fact]
        public void Kutunun_ici_silgiye_degmez_kenari_deger()
        {
            var box = Shape(InkTool.Box, (0, 0), (200, 200));
            Assert.False(InkGeometry.Touches(box, new Point(100, 100), new Point(100, 100), 8));
            Assert.True(InkGeometry.Touches(box, new Point(100, 5), new Point(100, 5), 8));
        }

        [Fact]
        public void Bos_sekil_eklenmez_kalem_noktasi_eklenir()
        {
            var board = new InkBoard();
            board.Add(Shape(InkTool.Box, (5, 5))); board.Add(Shape(InkTool.Arrow, (5, 5), (6, 6)));
            Assert.Empty(board.Shapes);
            board.Add(Shape(InkTool.Pen, (5, 5)));
            Assert.Single(board.Shapes);
        }

        [Fact]
        public void Suresi_dolan_cizim_geri_alinca_donmez()
        {
            var board = new InkBoard();
            var keep = Line(10);
            var fading = Line(50);
            fading.FadeAt = TimeSpan.FromSeconds(3);
            board.Add(keep); board.Add(fading);
            Assert.True(board.Expire(TimeSpan.FromSeconds(3.3)));
            Assert.InRange(InkBoard.OpacityOf(fading, TimeSpan.FromSeconds(3.3)), 0.49, 0.51);
            Assert.False(board.Expire(TimeSpan.FromSeconds(3.7)));
            Assert.Equal(new[] { keep }, board.Shapes);
            board.Undo(); Assert.Empty(board.Shapes); // ölü adımı atlar, kalıcı çizimi geri alır
            board.Redo(); Assert.Equal(new[] { keep }, board.Shapes);
        }

        [Theory]
        [InlineData(100, 8, 100, 0)]
        [InlineData(5, -90, 0, -90)]
        [InlineData(50, 54, 52, 52)]
        public void Shift_cizgiyi_45_dereceye_oturtur(double x, double y, double ex, double ey)
        {
            var p = InkGeometry.Constrain(InkTool.Line, new Point(0, 0), new Point(x, y));
            Assert.Equal(ex, p.X, 6); Assert.Equal(ey, p.Y, 6);
        }

        [Fact]
        public void Shift_kutuyu_kareye_oturtur() =>
            Assert.Equal(new Point(-80, 80), InkGeometry.Constrain(InkTool.Box, new Point(0, 0), new Point(-80, 20)));

        [Theory]
        [InlineData(InkTool.Pen)] [InlineData(InkTool.Highlighter)] [InlineData(InkTool.Line)]
        [InlineData(InkTool.Arrow)] [InlineData(InkTool.Box)] [InlineData(InkTool.Ellipse)]
        public void Tek_noktali_ve_ayni_noktali_sekil_cokmez(InkTool tool)
        {
            InkGeometry.Build(Shape(tool, (5, 5)));
            InkGeometry.Build(Shape(tool, (5, 5), (5, 5)));
        }
    }
}
