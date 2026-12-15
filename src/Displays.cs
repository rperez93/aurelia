using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Aurelia {
    sealed class Displays : IDisposable {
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
        public Displays(bool visible) {this.visible=visible;}
        public int Count {get {return windows.Count;}}
        public Form Window(string device) {return windows[device];}
        public bool Refresh(SortedDictionary<string,Rectangle> current) {
            // Transient empty layouts can occur during a dock or driver transition.
            if(current.Count==0) return false;
            bool changed=false;
            foreach(string id in new List<string>(windows.Keys)) {
                if(current.ContainsKey(id)) continue;
                windows[id].Dispose();
                windows.Remove(id);
                layout.Remove(id);
                changed=true;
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
                Rectangle old;
                bool created=!layout.TryGetValue(id,out old);
                if(!created && old==area && (!visible || form.Bounds==area)) continue;
                changed=true;
                if(created || old.Size!=area.Size) {
                    if(form.Controls.Count!=0) form.Controls[0].Dispose();
                    var scene=new Scene(seeds[id]) {Dock=DockStyle.Fill};
                    scene.MouseDown+=delegate {Application.ExitThread();};
                    form.Controls.Add(scene);
                }
                form.Bounds=area;
                if(visible && created) form.Show();
                form.Bounds=area;
                layout[id]=area;
            }
            return changed;
        }
        public void Dispose() {
            foreach(var f in windows.Values) f.Dispose();
            windows.Clear();
        }
    }
}
