using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Aurelia {
    // Keep native button focus, keyboard activation and accessibility with custom chrome.
    sealed class WindowButton : Button {
        readonly bool close;
        bool hover;

        public WindowButton(bool close) {
            this.close=close;
            AccessibleName=close?"Close":"Minimize";
            FlatStyle=FlatStyle.Flat;
            FlatAppearance.BorderSize=0;
            BackColor=Color.FromArgb(10,15,28);
            ForeColor=Color.White;
            DoubleBuffered=true;
        }

        protected override void OnMouseEnter(System.EventArgs e) {
            hover=true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(System.EventArgs e) {
            hover=false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e) {
            var g=e.Graphics;
            g.Clear(hover ? (close?Color.FromArgb(187,44,62):Color.FromArgb(45,57,78)) : BackColor);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            float x=Width*.5f,y=Height*.5f,r=Height*.15f;
            using(var pen=new Pen(ForeColor,Height*.04f)) {
                if(close) {
                    g.DrawLine(pen,x-r,y-r,x+r,y+r);
                    g.DrawLine(pen,x-r,y+r,x+r,y-r);
                } else g.DrawLine(pen,x-r,y,x+r,y);
            }
            if(Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-3,-3),ForeColor,BackColor);
        }
    }
}
