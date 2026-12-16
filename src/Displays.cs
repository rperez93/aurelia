using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Aurelia {
    // Coalesce driver notifications and retry once after the dock or driver settles.
    sealed class DisplayChanges {
        int pending;
        int? retry;
        public void Notify() {System.Threading.Interlocked.Exchange(ref pending,1);}
        public bool Due(int now) {
            if(System.Threading.Interlocked.Exchange(ref pending,0)!=0) {
                retry=unchecked(now+750);
                return true;
            }
            if(!retry.HasValue || unchecked(now-retry.Value)<0) return false;
            retry=null;
            return true;
        }
    }

    sealed class Displays : IDisposable {
        public Func<bool> ShouldExit;
        public bool PointerMoved;
        [StructLayout(LayoutKind.Sequential)]
        struct Edges { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Details {
            public int Size;
            public Edges Monitor, Work;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Device;
        }
        delegate bool Visitor(IntPtr handle,IntPtr dc,IntPtr rect,IntPtr data);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,Visitor callback,IntPtr data);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor,ref Details info);

        // Take a fresh Windows snapshot, including portrait and negative-origin displays.
        public static SortedDictionary<string,Rectangle> Read() {
            var bounds=new SortedDictionary<string,Rectangle>(StringComparer.Ordinal);
            bool complete=EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr handle,IntPtr dc,IntPtr rect,IntPtr data) {
                Details d=new Details { Size=Marshal.SizeOf(typeof(Details)) };
                if(!GetMonitorInfo(handle,ref d)) return false;
                Edges b=d.Monitor;
                if(b.Right>b.Left && b.Bottom>b.Top)
                    bounds[d.Device]=Rectangle.FromLTRB(b.Left,b.Top,b.Right,b.Bottom);
                return true;
            },IntPtr.Zero);
            if(!complete) bounds.Clear();
            return bounds;
        }

        readonly Dictionary<string,Form> windows=new Dictionary<string,Form>();
        readonly Dictionary<string,int> seeds=new Dictionary<string,int>();
        readonly Dictionary<string,Rectangle> layout=new Dictionary<string,Rectangle>();
        readonly bool visible;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Timer timer=new Timer {Interval=16};
        public Displays(bool visible) {
            this.visible=visible;
            timer.Tick+=delegate {
                if(ShouldExit!=null && ShouldExit()) {Application.ExitThread();return;}
                double time=clock.Elapsed.TotalSeconds;
                int interval=16;
                foreach(var form in windows.Values) {
                    var view=(Scene)form.Controls[0];
                    view.NextFrame(time);
                    interval=Math.Max(interval,view.Interval);
                }
                // Submit the complete set of views in this tick. Avoid independent WM_PAINT delays.
                foreach(var form in windows.Values) form.Controls[0].Update();
                if(timer.Interval!=interval) timer.Interval=interval;
            };
        }
        public static Sky Panorama(IEnumerable<Rectangle> areas) {
            Rectangle desktop=Rectangle.Empty;
            Size largest=Size.Empty;
            int views=0;
            foreach(var rect in areas) {
                views++;
                desktop=desktop.IsEmpty?rect:Rectangle.Union(desktop,rect);
                largest.Width=Math.Max(largest.Width,rect.Width);
                largest.Height=Math.Max(largest.Height,rect.Height);
            }
            return new Sky(0,desktop,largest,areas,views);
        }
        public int Count {get {return windows.Count;}}
        public Form Window(string device) {return windows[device];}
        public bool Refresh(SortedDictionary<string,Rectangle> current) {
            // Transient empty layouts can occur during a dock or driver transition.
            if(current.Count==0) return false;
            bool changed=layout.Count!=current.Count;
            foreach(var pair in current) {
                Rectangle old;
                if(!layout.TryGetValue(pair.Key,out old) || old!=pair.Value ||
                   (visible && windows[pair.Key].Bounds!=pair.Value)) changed=true;
            }
            if(!changed) return false;
            timer.Stop();
            var panorama=Look.Span && current.Count>1 ? Panorama(current.Values) : null;
            foreach(string id in new List<string>(windows.Keys)) {
                if(current.ContainsKey(id)) continue;
                windows[id].Dispose();
                windows.Remove(id);
                layout.Remove(id);
            }
            foreach(var entry in current) {
                string id=entry.Key;
                Rectangle area=entry.Value;
                Form form;
                if(!windows.TryGetValue(id,out form)) {
                    if(!seeds.ContainsKey(id)) seeds[id]=seeds.Count;
                    form=new Form { Text="Aurelia", BackColor=Color.Black,
                        StartPosition=FormStartPosition.Manual, FormBorderStyle=FormBorderStyle.None,
                        AutoScaleMode=AutoScaleMode.None, Bounds=area, TopMost=visible,
                        ShowInTaskbar=false, KeyPreview=true };
                    form.FormClosing+=delegate(object sender,FormClosingEventArgs e) {
                        if(e.CloseReason==CloseReason.UserClosing) Application.ExitThread();
                    };
                    form.KeyDown+=delegate {Application.ExitThread();};
                    form.MouseWheel+=delegate {Application.ExitThread();};
                    form.MouseDown+=delegate {Application.ExitThread();};
                    windows[id]=form;
                }
                bool created=!layout.ContainsKey(id);
                if(form.Controls.Count!=0) form.Controls[0].Dispose();
                var scene=new Scene(panorama??new Sky(seeds[id]),panorama==null?Point.Empty:area.Location) {
                    Dock=DockStyle.Fill
                };
                scene.MouseDown+=delegate {Application.ExitThread();};
                scene.MouseMove+=delegate {PointerMoved=true;};
                form.Controls.Add(scene);
                form.Bounds=area;
                if(visible && created) form.Show();
                form.Bounds=area;
                layout[id]=area;
            }
            if(visible) timer.Start();
            return true;
        }
        public void Dispose() {
            timer.Dispose();
            foreach(var f in windows.Values) f.Dispose();
            windows.Clear();
        }
    }
}
