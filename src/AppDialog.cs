using System;
using System.Drawing;
using System.Windows.Forms;

namespace Aurelia {
    // Only app dialogs use this frame. Never draw window chrome on a display surface.
    class AppDialog : Form {
        internal static readonly Icon AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        internal static readonly Color Edge=Color.FromArgb(216,181,128);
        readonly float scale;
        readonly int line;
        internal int D(int value) {return (int)Math.Round(value*scale);}
        protected Rectangle Box(int x,int y,int w,int h) {return new Rectangle(D(x),D(y),D(w),D(h));}
        protected Font Face(int px,bool strong=false) {
            return new Font(strong?"Segoe UI Semibold":"Segoe UI",D(px),GraphicsUnit.Pixel);
        }
        public AppDialog(string title,int width,int height,bool standalone=false,bool resizable=false) {
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            using(var g=Graphics.FromHwnd(IntPtr.Zero))
                scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-32)/(float)width,(area.Height-60)/(float)height));
            line=Math.Max(2,D(2));
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=resizable?FormBorderStyle.Sizable:FormBorderStyle.None;
            ClientSize=Box(0,0,width,height).Size;
            BackColor=AureliaButton.Ink;
            ForeColor=Color.White;
            Font=Face(15);
            Text=title;
            Icon=AppIcon;
            ShowIcon=true;
            StartPosition=standalone?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
            DoubleBuffered=true;
            ResizeRedraw=true;
            Padding=new Padding(line);
            if(resizable) return;

            MouseDown+=Welcome.DragWindow;
            var close=new WindowButton(true) {Bounds=new Rectangle(ClientSize.Width-line-D(46),line,D(46),D(36))};
            close.Click+=delegate {Close();};
            Controls.Add(close);
            CancelButton=close;
            AddLogo(this,Box(32,21,34,34));
            var label=new Label {Bounds=Box(78,17,width>=680?400:width-146,42),Text=title,UseMnemonic=false,
                TextAlign=ContentAlignment.MiddleLeft,Font=Face(width>=680?26:21,true),AutoEllipsis=true};
            label.MouseDown+=Welcome.DragWindow;
            Controls.Add(label);
        }
        internal static void AddLogo(Control parent,Rectangle bounds) {
            var logo=new PictureBox {Bounds=bounds,Image=AppIcon.ToBitmap(),
                SizeMode=PictureBoxSizeMode.Zoom,AccessibleName="Aurelia"};
            logo.MouseDown+=Welcome.DragWindow;
            logo.Disposed+=delegate {logo.Image.Dispose();};
            parent.Controls.Add(logo);
        }
        protected override void OnPaint(PaintEventArgs e) {
            base.OnPaint(e);
            const ButtonBorderStyle solid=ButtonBorderStyle.Solid;
            ControlPaint.DrawBorder(e.Graphics,ClientRectangle,Edge,line,solid,Edge,line,solid,
                                    Edge,line,solid,Edge,line,solid);
        }
    }

    // The native color picker owns its frame. Supply icons for its Windows caption
    // and task switcher without replacing its controls or keyboard handling.
    sealed class AureliaColors : ColorDialog {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr kind,IntPtr icon);
        protected override IntPtr HookProc(IntPtr hwnd,int message,IntPtr wp,IntPtr lp) {
            IntPtr result=base.HookProc(hwnd,message,wp,lp);
            if(message==0x0110) { // WM_INITDIALOG
                SendMessage(hwnd,0x0080,IntPtr.Zero,AppDialog.AppIcon.Handle);
                SendMessage(hwnd,0x0080,new IntPtr(1),AppDialog.AppIcon.Handle);
            }
            return result;
        }
    }

    // Keep confirmation prompts owned by the calling window, with No as the safe default.
    sealed class Prompt : AppDialog {
        internal Prompt(string message,string title,bool confirm,bool standalone)
            : base(title,532,380,standalone) {
            ShowInTaskbar=standalone;
            string text=message.Replace("\r\n","\n").Replace("\n",Environment.NewLine);
            int height=TextRenderer.MeasureText(text,Font,new Size(D(450),int.MaxValue),
                TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.TextBoxControl).Height+D(12);
            int body=Math.Min(D(226),Math.Max(height,D(50)));
            ClientSize=new Size(ClientSize.Width,D(154)+body);
            var content=new TextBox {ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,
                BackColor=BackColor,ForeColor=ForeColor,Text=text,TabStop=false,AccessibleName=title,
                Bounds=new Rectangle(D(32),D(70),D(468),body),ScrollBars=height>D(226)?ScrollBars.Vertical:ScrollBars.None};
            Controls.Add(content);
            // Long paths can wrap differently in a native edit control.
            if(content.GetPositionFromCharIndex(text.Length).Y+content.Font.Height>body)
                content.ScrollBars=ScrollBars.Vertical;
            int y=ClientSize.Height-D(64);
            var safe=new AureliaButton(true) {Text=confirm?"No":"OK",DialogResult=confirm?DialogResult.No:DialogResult.OK,
                Bounds=new Rectangle(D(388),y,D(112),D(40))};
            Controls.Add(safe);
            AcceptButton=CancelButton=safe;
            if(confirm) Controls.Add(new AureliaButton {Text="Yes",DialogResult=DialogResult.Yes,
                Bounds=new Rectangle(D(264),y,D(112),D(40))});
            ActiveControl=safe;
        }
        public static void Notify(Form owner,string message,string title) {
            using(var dialog=new Prompt(message,title,false,owner==null)) dialog.ShowDialog(owner);
        }
        public static bool Confirm(Form owner,string message,string title) {
            using(var dialog=new Prompt(message,title,true,owner==null)) return dialog.ShowDialog(owner)==DialogResult.Yes;
        }
    }
}
