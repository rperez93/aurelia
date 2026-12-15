using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Aurelia {
    sealed class Scene : Control {
        readonly Timer timer;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly int index;
        readonly bool miniature;
        Sky sky;
        Direct2D canvas;
        int failures;

        public Scene(int seed,bool small=false) {
            index=seed;
            miniature=small;
            SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|
                     ControlStyles.ResizeRedraw,true);
            sky=new Sky(seed);
            timer=new Timer {Interval=40};
            timer.Tick+=delegate { if(Visible) Invalidate(); };
            timer.Start();
        }
        public void Recolor() {
            sky=new Sky(index);
            Release();
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            if(ClientSize.Width<1 || ClientSize.Height<1) return;
            try {
                if(canvas!=null && canvas.Size!=ClientSize) Release();
                if(canvas==null) {
                    canvas=new Direct2D(Handle,ClientSize,sky,failures>1);
                    bool battery=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline;
                    timer.Interval=miniature?80:!canvas.Hardware?41:battery?32:16;
                }
                canvas.Draw(sky,clock.Elapsed.TotalSeconds);
                failures=0;
            } catch(COMException) {
                // Recreate device resources after a display driver reset. Back off on repeated errors.
                Release();
                failures++;
                timer.Interval=failures>2?1000:80;
            }
        }
        void Release() {
            if(canvas!=null) canvas.Dispose();
            canvas=null;
        }
        protected override void OnHandleDestroyed(EventArgs e) {
            Release();
            base.OnHandleDestroyed(e);
        }
        protected override void Dispose(bool disposing) {
            if(disposing) {timer.Dispose(); Release();}
            base.Dispose(disposing);
        }
    }
}
