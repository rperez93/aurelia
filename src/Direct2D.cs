using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace Aurelia {
    // Only the Direct2D 1.0 interfaces used by the renderer. All pointers live on the UI thread.
    sealed class Direct2D : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct Pixels {
            public uint W,H;
            public Pixels(int w,int h) { W=(uint)w; H=(uint)h; }
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Properties {
            public int Type,Format,Alpha;
            public float DpiX,DpiY;
            public int Usage,Level;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct Window { public IntPtr Handle; public Pixels Size; public int Flags; }
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapProperties { public int Format,Alpha; public float DpiX,DpiY; }
        [StructLayout(LayoutKind.Sequential)]
        struct Box {public float Left,Top,Right,Bottom;}
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds {public int Left,Top,Right,Bottom;}

        [DllImport("d2d1.dll",ExactSpelling=true)]
        static extern int D2D1CreateFactory(int type,ref Guid iid,IntPtr options,out IntPtr factory);
        delegate int MakeWindow(IntPtr self,ref Properties props,ref Window window,out IntPtr target);
        delegate int MakeDC(IntPtr self,ref Properties props,out IntPtr target);
        delegate int BindDC(IntPtr self,IntPtr dc,ref Bounds bounds);
        delegate int MakeBitmap(IntPtr self,Pixels size,IntPtr data,uint stride,ref BitmapProperties props,out IntPtr bitmap);
        delegate void Paint(IntPtr self,IntPtr bitmap,ref Box rect,float opacity,int filter,IntPtr source);
        delegate void BeginDraw(IntPtr self);
        delegate int EndDraw(IntPtr self,IntPtr tag1,IntPtr tag2);

        static T Method<T>(IntPtr instance,int slot) where T:class {
            // The slots below include IUnknown and inherited methods in Windows SDK d2d1.h order.
            var pointer=Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(pointer,typeof(T));
        }

        // One factory per UI thread lets displays share the underlying graphics device.
        [ThreadStatic] static IntPtr sharedFactory;
        [ThreadStatic] static int owners;
        IntPtr factory,target;
        readonly IntPtr[] textures=new IntPtr[1+Sky.Shapes*Sky.Colors];
        readonly BeginDraw begin;
        readonly EndDraw end;
        readonly Paint paint;
        public readonly bool Hardware;
        public readonly Size Size;

        // A caller-supplied memory DC allows the same artwork to be exported and tested offline.
        public Direct2D(IntPtr hwnd,Size size,Sky sky,bool software=false,IntPtr dc=default(IntPtr)) {
            Size=size;
            try {
                var iid=new Guid("06152247-6f50-465a-9245-118bfd3b6007");
                if(sharedFactory==IntPtr.Zero)
                    Marshal.ThrowExceptionForHR(D2D1CreateFactory(0,ref iid,IntPtr.Zero,out sharedFactory));
                factory=sharedFactory;
                owners++;
                // BGRA8, opaque target, 96 DPI so a drawing unit is one physical pixel.
                var props=new Properties {Format=87,Alpha=3,DpiX=96,DpiY=96,Type=2};
                if(dc!=IntPtr.Zero) {
                    props.Type=1;
                    Marshal.ThrowExceptionForHR(Method<MakeDC>(factory,16)(factory,ref props,out target));
                    var rect=new Bounds {Right=size.Width,Bottom=size.Height};
                    Marshal.ThrowExceptionForHR(Method<BindDC>(target,57)(target,dc,ref rect));
                } else {
                    var window=new Window {Handle=hwnd,Size=new Pixels(size.Width,size.Height),Flags=2};
                    var create=Method<MakeWindow>(factory,14);
                    if(!software && create(factory,ref props,ref window,out target)>=0) {
                        Hardware=true;
                    } else {
                        props.Type=1;
                        Marshal.ThrowExceptionForHR(create(factory,ref props,ref window,out target));
                    }
                }
                begin=Method<BeginDraw>(target,48);
                end=Method<EndDraw>(target,49);
                paint=Method<Paint>(target,26);
                var upload=Method<MakeBitmap>(target,4);
                var bitmap=new BitmapProperties {Format=87,Alpha=1,DpiX=96,DpiY=96};
                for(int i=0;i<textures.Length;i++) {
                    int width,height;
                    var data=sky.Texture(i,out width,out height);
                    var pin=GCHandle.Alloc(data,GCHandleType.Pinned);
                    try {
                        Marshal.ThrowExceptionForHR(upload(target,new Pixels(width,height),pin.AddrOfPinnedObject(),
                            (uint)(4*width),ref bitmap,out textures[i]));
                    } finally {pin.Free();}
                }
            } catch {Dispose();throw;}
        }
        public void Draw(Sky sky,double seconds,Point origin=default(Point)) {
            var world=sky.Desktop.IsEmpty?new Rectangle(Point.Empty,Size):sky.Desktop;
            world.Offset(-origin.X,-origin.Y);
            begin(target);
            var rect=new Box {Left=world.Left,Top=world.Top,Right=world.Right,Bottom=world.Bottom};
            paint(target,textures[0],ref rect,1,1,IntPtr.Zero);
            sky.Draw(this,seconds,world);
            Marshal.ThrowExceptionForHR(end(target,IntPtr.Zero,IntPtr.Zero));
        }
        public void Light(int shape,int color,double x,double y,double radius,double intensity) {
            if(intensity<.006 || x+radius<0 || y+radius<0 || x-radius>Size.Width || y-radius>Size.Height) return;
            var box=new Box {Left=(float)(x-radius),Top=(float)(y-radius),Right=(float)(x+radius),Bottom=(float)(y+radius)};
            paint(target,textures[1+shape*Sky.Colors+color],ref box,(float)Math.Min(1,intensity),1,IntPtr.Zero);
        }
        public void Dispose() {
            for(int i=0;i<textures.Length;i++) Release(ref textures[i]);
            Release(ref target);
            if(factory!=IntPtr.Zero) {
                factory=IntPtr.Zero;
                if(--owners==0) Release(ref sharedFactory);
            }
        }
        static void Release(ref IntPtr ptr) {
            if(ptr==IntPtr.Zero) return;
            Marshal.Release(ptr);
            ptr=IntPtr.Zero;
        }
    }
}
