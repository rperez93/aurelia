using System;
using System.Drawing;
using System.Drawing.Imaging;

namespace Aurelia {
    static class Export {
        public static Bitmap Frame(Size size,double time,Sky model=null,Point origin=default(Point)) {
            var bitmap=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppRgb);
            using(var g=Graphics.FromImage(bitmap)) {
                IntPtr dc=g.GetHdc();
                try {
                    var sky=model??new Sky(0);
                    using(var canvas=new Direct2D(IntPtr.Zero,size,sky,true,dc)) canvas.Draw(sky,time,origin);
                } finally {g.ReleaseHdc(dc);}
            }
            return bitmap;
        }
        public static void Preview(string file,string palette) {
            Look.Load(palette);
            using(var frame=Frame(new Size(1600,900),3.5)) frame.Save(file,ImageFormat.Png);
        }
    }
}
