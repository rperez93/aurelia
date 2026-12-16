using System;
using System.Drawing;
using System.Windows.Forms;

namespace Aurelia {
    // Store seconds in Windows, while displaying the largest exact whole unit.
    sealed class TimerField : Panel {
        static readonly uint[] Units={1,60,3600};
        static readonly string[] Labels={"sec","min","hr"};
        readonly NumericUpDown amount;
        readonly AureliaButton[] buttons=new AureliaButton[3];
        readonly Label off;
        readonly uint limit;
        int unit;
        bool setting;
        public event EventHandler Edited;

        public TimerField(string title,int width,int height,Font font,Font label,Color field,uint max) {
            limit=max;
            Size=new Size(width,height);
            BackColor=field;
            amount=new NumericUpDown {AccessibleName=title,Maximum=max,Font=font,
                ForeColor=Color.White,BackColor=field,BorderStyle=BorderStyle.None,Width=width*40/100};
            amount.Location=new Point(width/24,(height-amount.Height)/2);
            Controls.Add(amount);
            amount.ValueChanged+=delegate {Changed();};
            for(int i=0;i<3;i++) {
                int n=i;
                var button=buttons[i]=new AureliaButton {Text=Labels[i],Font=label,TabStyle=true,
                    Bounds=new Rectangle(width*(49+17*i)/100,0,width*17/100,height)};
                button.Click+=delegate {SetUnit(n,amount.Value);};
                Controls.Add(button);
            }
            off=new Label {Text="Off",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,
                Padding=new Padding(width/24,0,0,0),Font=font,ForeColor=Color.FromArgb(183,197,220),Visible=false};
            Controls.Add(off);
            off.BringToFront();
            EnabledChanged+=delegate {off.Visible=!Enabled;};
            Seconds=0;
        }
        void Changed() {
            if(!setting && Edited!=null) Edited(this,EventArgs.Empty);
        }
        public uint Seconds {
            get {return (uint)amount.Value*Units[unit];}
            set {
                int n=value==0?0:value%3600==0?2:value%60==0?1:0;
                SetUnit(n,value/Units[n]);
            }
        }
        void SetUnit(int n,decimal value) {
            // A different unit reinterprets the displayed number. Don't silently truncate.
            decimal max=limit/Units[n];
            if(value>max) {
                MessageBox.Show(FindForm(),"Enter "+max+" or less before switching to "+Labels[n]+".","Timer range");
                return;
            }
            setting=true;
            unit=n;
            amount.Maximum=max;
            amount.Value=value;
            amount.AccessibleDescription=Labels[n];
            for(int i=0;i<3;i++) {
                buttons[i].Highlight(i==unit);
                buttons[i].AccessibleName=amount.AccessibleName+" "+Labels[i]+(i==unit?", selected":"");
            }
            setting=false;
            Changed();
        }
    }
}
