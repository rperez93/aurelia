using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Aurelia {
    sealed class Scene : Control {
        readonly Timer timer;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Point origin;
        double frameTime;
        public int Interval {get; private set;}
        readonly bool miniature;
        Sky sky;
        Direct2D canvas;
        int failures;
        bool waiting,preparing;
        async void PreparePreview() {
            preparing=true;
            var model=sky;
            try {
                await System.Threading.Tasks.Task.Run((Action)model.PreparePreview);
            } catch(Exception) {
                // Fall back to normal texture generation on the next paint.
            }
            if(IsDisposed) return;
            waiting=preparing=false;
            if(Visible) Invalidate();
            timer.Start();
        }

        public Scene(bool small=false) : this(new Sky(0),Point.Empty) {
            miniature=small;
            timer=new Timer {Interval=40};
            timer.Tick+=delegate { if(Visible) Invalidate(); };
            waiting=!small;
            if(!waiting) timer.Start();
        }
        public Scene(Sky model,Point position) {
            SetStyle(ControlStyles.Opaque|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|
                     ControlStyles.ResizeRedraw,true);
            sky=model;
            origin=position;
        }
        public void NextFrame(double seconds) {
            frameTime=seconds;
            Invalidate();
        }
        public void Recolor() {
            sky=new Sky(0);
            Release();
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e) {
            if(ClientSize.Width<1 || ClientSize.Height<1) return;
            if(waiting) {
                e.Graphics.Clear(Color.FromArgb(6,12,25));
                TextRenderer.DrawText(e.Graphics,"Preparing preview…",Font,ClientRectangle,
                    Color.FromArgb(249,210,154),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
                if(!preparing) PreparePreview();
                return;
            }
            try {
                if(canvas!=null && canvas.Size!=ClientSize) Release();
                if(canvas==null) {
                    canvas=new Direct2D(Handle,ClientSize,sky,failures>1);
                    bool battery=SystemInformation.PowerStatus.PowerLineStatus==PowerLineStatus.Offline;
                    Interval=miniature?80:!canvas.Hardware?41:battery?32:16;
                    if(timer!=null) timer.Interval=Interval;
                }
                canvas.Draw(sky,timer==null?frameTime:clock.Elapsed.TotalSeconds,origin);
                failures=0;
            } catch(COMException) {
                // Recreate device resources after a display driver reset. Back off on repeated errors.
                Release();
                failures++;
                Interval=failures>2?1000:80;
                if(timer!=null) timer.Interval=Interval;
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
            if(disposing) {if(timer!=null) timer.Dispose(); Release();}
            base.Dispose(disposing);
        }
    }
}
