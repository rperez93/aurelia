using System;
using System.Drawing;
using System.Windows.Forms;

namespace Aurelia {
    // Keep Button's keyboard and accessibility behavior. Paint text and background
    // together so WinForms never substitutes gray text or a light hover surface.
    sealed class AureliaButton : Button {
        internal static readonly Color Ink=Color.FromArgb(10,15,28), Gold=Color.FromArgb(249,210,154);
        static readonly Color Edge=Color.FromArgb(103,121,151);
        bool hover,down;
        public bool TabStyle,Swatch;
        public AureliaButton(bool primary=false) {
            FlatStyle=FlatStyle.Flat;
            DoubleBuffered=true;
            Cursor=Cursors.Hand;
            UseMnemonic=false;
            Highlight(primary);
        }
        public void Highlight(bool bright) {
            BackColor=bright?Gold:Ink;
            ForeColor=bright?Ink:Color.White;
        }
        protected override void OnMouseEnter(EventArgs e) {base.OnMouseEnter(e);hover=true;Invalidate();}
        protected override void OnMouseLeave(EventArgs e) {base.OnMouseLeave(e);hover=down=false;Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e) {base.OnMouseDown(e);down=e.Button==MouseButtons.Left;Invalidate();}
        protected override void OnMouseUp(MouseEventArgs e) {down=false;Invalidate();base.OnMouseUp(e);}
        protected override void OnEnabledChanged(EventArgs e) {hover=down=false;base.OnEnabledChanged(e);Invalidate();}
        internal void Palette(bool hot,bool pressed,out Color bg,out Color fg,out Color border) {
            bool active=BackColor==Gold;
            bg=BackColor;fg=ForeColor;border=Edge;
            if(!Enabled) {
                bg=Color.FromArgb(31,40,58);fg=Color.FromArgb(178,190,212);
                border=Color.FromArgb(76,89,113);
            } else if(Swatch) {
                border=hot || Text!=""?Color.White:BackColor;
            } else if(TabStyle) {
                fg=active?Gold:Color.FromArgb(211,220,237);
                bg=pressed?Color.FromArgb(45,57,78):hot?Color.FromArgb(30,40,59):Ink;
                border=active?Gold:bg;
            } else if(active) {
                bg=pressed?Color.FromArgb(222,170,102):hot?Color.FromArgb(255,228,190):Gold;
                border=bg;
            } else {
                bg=pressed?Color.FromArgb(53,68,94):hot?Color.FromArgb(35,48,70):Ink;
                border=hot?Color.FromArgb(166,188,222):Edge;
            }
        }
        protected override void OnPaint(PaintEventArgs e) {
            Color bg,fg,border;
            Palette(hover,down,out bg,out fg,out border);
            var g=e.Graphics;
            g.Clear(bg);
            int stroke=Math.Max(1,Height/20);
            using(var brush=new SolidBrush(border)) {
                if(TabStyle) g.FillRectangle(brush,0,Height-stroke,Width,stroke);
                else using(var pen=new Pen(brush,Swatch?3:1)) g.DrawRectangle(pen,0,0,Width-1,Height-1);
            }
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,fg,TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            if(Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-4,-4),fg,bg);
        }
    }
}
