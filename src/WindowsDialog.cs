using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Windows.Forms;

namespace Aurelia {
    sealed class WindowsDialog : Form {
        static readonly Color Ink=AureliaButton.Ink, Gold=AureliaButton.Gold,
            Muted=Color.FromArgb(183,197,220), Field=Color.FromArgb(30,41,62),
            Divider=Color.FromArgb(53,68,92), Ready=Color.FromArgb(134,223,197);
        readonly float scale;
        readonly bool experimental;
        SaverSettings saver;
        LockDisplay power;
        string[] desktop,timers;
        TimerField wait,ac,dc;
        ComboBox list;
        Label status,acHint,dcHint;
        AureliaButton restorePower,restoreSaver,apply;
        bool loading;
        int D(int value) {return (int)Math.Round(value*scale);}
        Rectangle Box(int x,int y,int w,int h) {return new Rectangle(D(x),D(y),D(w),D(h));}
        Font Face(int px,bool strong=false) {
            return new Font(strong?"Segoe UI Semibold":"Segoe UI",D(px),FontStyle.Regular,GraphicsUnit.Pixel);
        }
        Label Caption(string text,int x,int y,int w,int h,int size,Color color) {
            var label=new Label {Text=text,ForeColor=color,Font=Face(size,size>=18),UseMnemonic=false,
                Bounds=Box(x,y,w,h),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
            label.MouseDown+=Welcome.DragWindow;
            Controls.Add(label);
            return label;
        }
        AureliaButton ActionButton(string title,int x,int y,int w,bool primary=false,int h=42) {
            var button=new AureliaButton(primary) {Text=title,Bounds=Box(x,y,w,h),Font=Face(h<40?14:15,true)};
            Controls.Add(button);
            return button;
        }
        void Rule(int y) {Controls.Add(new Panel {BackColor=Divider,Bounds=Box(32,y,640,1)});}
        internal static string Duration(uint seconds) {
            if(seconds==0) return "Never";
            uint h=seconds/3600,m=seconds/60%60,s=seconds%60;
            return ((h>0?h+" hr ":"")+(m>0?m+" min ":"")+(s>0?s+" sec":"")).Trim();
        }
        internal static string WindowHint(uint delay,uint display) {
            if(display==0) return "No display timeout";
            if(delay==0) return "Display off after "+Duration(display);
            if(delay==display) return "Display and saver timers coincide";
            if(delay>display) return "Display turns off before the saver";
            return "About "+Duration(display-delay)+" of animation";
        }
        TimerField TimerInput(string title,int x,int y,uint max) {
            Caption(title,x,y,308,24,15,Muted);
            var field=new TimerField(title,D(308),D(46),Face(17),Face(15,true),Field,max) {Location=new Point(D(x),D(y+30))};
            Controls.Add(field);
            field.Edited+=Edited;
            return field;
        }
        public WindowsDialog(bool logon) {
            experimental=logon;
            int height=logon?402:620;
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) {
                var area=Screen.FromPoint(Cursor.Position).WorkingArea;
                scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-32)/704f,(area.Height-40)/height));
            }
            AutoScaleMode=AutoScaleMode.None;
            ClientSize=Box(0,0,704,height).Size;
            FormBorderStyle=FormBorderStyle.None;
            BackColor=Ink;
            StartPosition=logon?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
            Text=logon?"Legacy sign-in":"Screensaver & power";
            MouseDown+=Welcome.DragWindow;
            var close=new WindowButton(true) {Bounds=Box(658,0,46,36)};
            close.Click+=delegate {Close();};
            Controls.Add(close);
            CancelButton=close;
            Caption(Text,32,17,470,42,26,Color.White);
            Caption(logon?"ADMINISTRATOR":"AURELIA",486,21,149,34,13,Gold).TextAlign=ContentAlignment.MiddleRight;
            Caption(logon?"Experimental settings for the system account before anyone signs in."
                :"Windows uses the same idle wait on your desktop and while locked.",32,58,640,30,16,Muted);
            Rule(101);
            try {
                saver=new SaverSettings(logon);
                desktop=saver.Read();
                loading=true;
                SaverRow();
                if(!logon) {
                    Rule(249);
                    try {
                        power=new LockDisplay();
                        timers=power.Read();
                        PowerRow();
                    } catch(Exception ex) {
                        power=null;
                        Caption("Locked display timers unavailable",32,270,640,35,20,Gold);
                        Caption(ex.Message,32,312,640,78,15,Muted);
                    }
                }
                Footer(height);
                loading=false;
                Edited(null,null);
            } catch(Exception ex) {
                foreach(Control child in Controls) if(child.Top>=D(102)) child.Visible=false;
                Caption("Settings unavailable",32,122,640,36,21,Color.White);
                Caption(ex.Message,32,168,640,110,16,Muted);
                ActionButton("Close",548,height-63,124).Click+=delegate {Close();};
            }
        }
        void PowerRow() {
            Caption("Display off while locked",32,264,404,34,20,Color.White);
            Caption("Active plan  ·  "+power.PlanName,32,299,640,26,15,Muted);
            restorePower=ActionButton("Restore timers",522,265,150,false,33);
            restorePower.Enabled=power.HasBackup;
            restorePower.Click+=delegate {Restore(true);};
            ac=TimerInput("Plugged in",32,336,uint.MaxValue);
            dc=TimerInput("On battery",364,336,uint.MaxValue);
            acHint=Caption("",32,416,308,28,14,Muted);
            dcHint=Caption("",364,416,308,28,14,Muted);
            LoadPower();
            Rule(455);
            var preset=ActionButton("Use preset",32,474,128,false,35);
            var aurelia=list.Items.Cast<Choice>().FirstOrDefault(c=>Package.SamePath(c.Path,Setup.Target));
            string label=aurelia==null?"20 sec wait":"Aurelia in 20 sec";
            Caption(label+"   ·   1 hr plugged in   ·   5 min on battery",180,474,492,35,15,Color.White);
            preset.Click+=delegate {
                if(aurelia==null && list.SelectedIndex==0) {
                    status.Text="Choose a screensaver or install Aurelia first.";
                    list.Focus();
                    return;
                }
                loading=true;
                if(aurelia!=null) list.SelectedItem=aurelia;
                wait.Seconds=20;ac.Seconds=3600;dc.Seconds=300;
                loading=false;
                Edited(null,null);
                status.Text="Apply to save. The 20-second wait also applies to your unlocked desktop.";
            };
        }
        void LoadPower() {
            ac.Seconds=uint.Parse(timers[0]);
            dc.Seconds=uint.Parse(timers[1]);
        }
        sealed class Choice {
            public string Name,Path;
            public override string ToString() {return Name;}
        }
        void SaverRow() {
            Caption(experimental?"System screensaver":"Idle screensaver",32,116,410,34,20,Color.White);
            restoreSaver=ActionButton("Restore saver",522,117,150,false,33);
            restoreSaver.Enabled=saver.HasBackup;
            restoreSaver.Click+=delegate {Restore(false);};
            Caption("Screensaver",32,156,308,24,15,Muted);
            var field=new Panel {BackColor=Field,Bounds=Box(32,186,308,46)};
            Controls.Add(field);
            list=new ComboBox {AccessibleName="Screensaver",DropDownStyle=ComboBoxStyle.DropDownList,
                Font=Face(17),FlatStyle=FlatStyle.Flat,BackColor=Field,ForeColor=Color.White,
                DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=D(28),Width=D(294),DropDownWidth=D(308)};
            list.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
                bool selected=(e.State&DrawItemState.Selected)!=0 && (e.State&DrawItemState.ComboBoxEdit)==0;
                using(var brush=new SolidBrush(selected?Gold:Field)) e.Graphics.FillRectangle(brush,e.Bounds);
                if(e.Index>=0) TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),list.Font,
                    Rectangle.Inflate(e.Bounds,-D(4),0),selected?Ink:Color.White,
                    TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
                if((e.State&DrawItemState.Focus)!=0) e.DrawFocusRectangle();
            };
            field.Controls.Add(list);
            list.Location=new Point(D(7),(field.Height-list.Height)/2);
            list.Items.Add(new Choice {Name="None"});
            if(!experimental && File.Exists(Setup.Target)) list.Items.Add(new Choice {Name="Aurelia",Path=Setup.Target});
            foreach(var path in SaverSettings.WindowsSavers()) {
                string name=Path.GetFileNameWithoutExtension(path);
                if(name=="scrnsave") name="Blank";
                if(name=="ssText3d") name="3D Text";
                if(name=="PhotoScreensaver") name="Photos";
                list.Items.Add(new Choice {Name=name,Path=path});
            }
            wait=TimerInput("Wait before starting",364,156,Math.Max(86400u,ParseWait()));
            list.SelectedIndexChanged+=delegate {wait.Enabled=list.SelectedIndex>0; Edited(null,null);};
            LoadSaver();
        }
        uint ParseWait() {
            uint seconds;
            return uint.TryParse(desktop[1],out seconds)?seconds:60;
        }
        void LoadSaver() {
            string path=desktop[0];
            if(!experimental && !string.IsNullOrEmpty(path) && !list.Items.Cast<Choice>().Any(c=>Package.SamePath(c.Path,path)))
                list.Items.Add(new Choice {Name=Path.GetFileName(path.Trim('"')),Path=path});
            list.SelectedIndex=0;
            if(desktop[2]=="1" && !string.IsNullOrEmpty(path)) {
                foreach(Choice c in list.Items)
                    if(Package.SamePath(c.Path,path)) list.SelectedItem=c;
                if(list.SelectedIndex==0) throw new IOException("Unrecognized logon saver. Editing is disabled.");
            }
            wait.Seconds=ParseWait();
        }
        void Footer(int height) {
            if(experimental) {
                Caption("Built-in Windows savers only. For Aurelia while locked, use the normal idle screensaver.",
                    32,244,640,46,15,Muted);
            } else {
                var legacy=ActionButton("Legacy sign-in…",32,height-64,158);
                legacy.Click+=OpenLogon;
            }
            status=Caption("",32,height-110,640,30,14,Muted);
            Rule(height-79);
            ActionButton("Close",382,height-64,112).Click+=delegate {Close();};
            apply=ActionButton("Apply",506,height-64,166,true);
            apply.Click+=Apply;
        }
        void ShowHint(Label hint,uint delay,uint display) {
            hint.Text=WindowHint(delay,display);
            hint.ForeColor=display>0 && display<=delay?Gold:delay==0?Muted:Ready;
        }
        void Edited(object sender,EventArgs e) {
            if(loading) return;
            uint delay=list.SelectedIndex>0?wait.Seconds:0;
            apply.Enabled=list.SelectedIndex==0 || delay>0;
            status.ForeColor=Muted;
            status.Text="Your Windows sign-in preference stays unchanged.";
            if(experimental) status.Text="Windows may ignore this setting. Changes affect the entire PC.";
            else if(power!=null) {
                ShowHint(acHint,delay,ac.Seconds);
                ShowHint(dcHint,delay,dc.Seconds);
                status.Text="Use 0 for no display timeout. Windows sleep settings still apply.";
                if((ac.Seconds>0 && ac.Seconds<=delay) || (dc.Seconds>0 && dc.Seconds<=delay)) {
                    status.ForeColor=Gold;
                    status.Text="To see the saver while locked, set display timers longer than the wait or use 0.";
                }
            }
            if(!apply.Enabled) {
                status.ForeColor=Gold;
                status.Text="Choose a wait of at least one second.";
            } else if(!experimental && list.SelectedIndex==0)
                status.Text="Select a screensaver to enable the wait timer.";
        }
        string[] Selection() {
            var choice=(Choice)list.SelectedItem;
            if(choice.Path==null) {
                if(desktop[2]!="1" || string.IsNullOrEmpty(desktop[0])) return desktop;
                if(MessageBox.Show(this,"Disable the screensaver? This can prevent automatic locking through the screensaver.",
                    Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                    return null;
                return new string[]{null,desktop[1],"0"};
            }
            if(wait.Seconds==0) throw new IOException("Choose a wait time of at least one second.");
            if(Package.SamePath(choice.Path,desktop[0]) && desktop[2]=="1" && desktop[1]==wait.Seconds.ToString()) return desktop;
            if(!File.Exists(choice.Path.Trim('"'))) throw new IOException("The selected screensaver is missing.");
            string path=Package.SamePath(choice.Path,desktop[0]) ? desktop[0] : choice.Path;
            return new[]{path,wait.Seconds.ToString(),"1"};
        }
        void Apply(object sender,EventArgs args) {
            try {
                var target=Selection();
                if(target==null) return;
                if(power!=null) {
                    var next=new[]{ac.Seconds.ToString(),dc.Seconds.ToString()};
                    if(next.SequenceEqual(timers)) saver.Change(desktop,target);
                    else if(target.SequenceEqual(desktop)) power.Change(timers,next);
                    else SettingsGroup.ApplyTogether(power,timers,next,saver,desktop,target);
                    timers=next;
                    restorePower.Enabled=power.HasBackup;
                } else saver.Change(desktop,target);
                desktop=target;
                restoreSaver.Enabled=saver.HasBackup;
                status.ForeColor=Ready;
                status.Text=experimental?"Registry values saved. Windows may ignore these settings.":"Settings saved.";
            } catch(Exception ex) {Failure(ex);}
        }
        void Restore(bool display) {
            string section=display?"locked display timers":experimental?"legacy system saver":"idle screensaver and wait";
            if(MessageBox.Show(this,"Restore the original "+section+"? Later changes to those fields will be replaced.",
                Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            try {
                loading=true;
                if(display) {
                    power.Change(timers,null);
                    timers=power.Read();
                    LoadPower();
                    restorePower.Enabled=false;
                } else {
                    saver.Change(desktop,null);
                    desktop=saver.Read();
                    LoadSaver();
                    restoreSaver.Enabled=false;
                }
                loading=false;
                Edited(null,null);
                status.ForeColor=Ready;
                status.Text="Restored the original "+section+".";
            } catch(Exception ex) {Failure(ex);}
            finally {loading=false;}
        }
        void Failure(Exception ex) {
            MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            try {
                restoreSaver.Enabled=saver.HasBackup;
                if(power!=null) restorePower.Enabled=power.HasBackup;
            } catch(IOException) {status.Text="Reopen settings to refresh your backups.";}
        }
        public static bool Administrator {
            get {using(var user=WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);}
        }
        async void OpenLogon(object sender,EventArgs args) {
            if(MessageBox.Show(this,"These experimental settings affect the system account before anyone signs in. Windows may ignore them.\n\nAurelia uses the normal idle wait while locked. Open legacy settings as administrator?",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            var button=(Button)sender;
            button.Enabled=false;
            try {
                string exe=Application.ExecutablePath;
                if(Path.GetExtension(exe).Equals(".scr",StringComparison.OrdinalIgnoreCase)) exe=Package.Launcher;
                if(!File.Exists(exe)) throw new IOException("Open the current Aurelia setup to access logon settings.");
                using(var child=Process.Start(new ProcessStartInfo(exe,"/logon") {
                    UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory})) {
                    await System.Threading.Tasks.Task.Run((Action)child.WaitForExit);
                    if(!IsDisposed && child.ExitCode!=0) throw new IOException("Unable to open administrator settings.");
                }
            } catch(Win32Exception ex) {
                if(ex.NativeErrorCode!=1223) MessageBox.Show(this,ex.Message,Text);
            } catch(Exception ex) {MessageBox.Show(this,ex.Message,Text);}
            finally {if(!IsDisposed) button.Enabled=true;}
        }
    }
}
