using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class IconMaker {
    [STAThread] static void Main(string[] args) {
        var visual=new DrawingVisual();
        using(var g=visual.RenderOpen()){
            var fill=new LinearGradientBrush(Color.FromRgb(23,186,157),Color.FromRgb(0,110,106),65);
            g.DrawRoundedRectangle(fill,null,new Rect(0,0,128,128),29,29);
            g.DrawGeometry(Brushes.White,null,Geometry.Parse("M19,37 Q19,30 27,30 L52,30 63,42 101,42 Q109,42 109,50 L109,94 Q109,101 101,101 L27,101 Q19,101 19,94 Z"));
            var pen=new Pen(new SolidColorBrush(Color.FromRgb(0,126,115)),7){LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
            g.DrawGeometry(null,pen,Geometry.Parse("M40,61 L88,61 78,51 M88,78 L40,78 50,88"));
        }
        var bmp=new RenderTargetBitmap(128,128,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var ms=new MemoryStream())
        using(var bw=new BinaryWriter(File.Create(args[0]))){
            enc.Save(ms);
            bw.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});bw.Write((int)ms.Length);bw.Write(22);bw.Write(ms.ToArray());
        }
    }
}
