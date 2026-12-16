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
        static readonly Color Ink=Color.FromArgb(10,15,28), Gold=Color.FromArgb(249,210,154),
            Muted=Color.FromArgb(181,194,219), Field=Color.FromArgb(31,40,60);
        readonly float scale;
        readonly bool experimental;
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
        Button ActionButton(string title,int x,int y,int w,bool primary=false) {
            var button=new Button {Text=title,Bounds=Box(x,y,w,39),Font=Face(15,true),
                ForeColor=primary?Ink:Color.White,BackColor=primary?Gold:Ink,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand};
            button.FlatAppearance.BorderColor=primary?Gold:Color.FromArgb(87,102,128);
            button.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,226,184):Field;
            Controls.Add(button);
            return button;
        }
        NumericUpDown Seconds(string title,int x,int y,int width,uint max) {
            Caption(title,x,y,width,25,14,Muted);
            var number=new NumericUpDown {AccessibleName=title,Maximum=max,Font=Face(18),
                ForeColor=Color.White,BackColor=Field,Bounds=Box(x,y+30,width,34)};
            Controls.Add(number);
            return number;
        }
        void Rule(int y) {Controls.Add(new Panel {BackColor=Field,Bounds=Box(30,y,700,1)});}

        public WindowsDialog(bool logon) {
            experimental=logon;
            using(var g=Graphics.FromHwnd(IntPtr.Zero)) {
                var area=Screen.FromPoint(Cursor.Position).WorkingArea;
                scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-32)/760f,(area.Height-40)/568f));
            }
            AutoScaleMode=AutoScaleMode.None;
            ClientSize=Box(0,0,760,logon?340:568).Size;
            FormBorderStyle=FormBorderStyle.None;
            BackColor=Ink;
            StartPosition=logon?FormStartPosition.CenterScreen:FormStartPosition.CenterParent;
            Text=logon?"Experimental logon settings":"Windows settings";
            MouseDown+=Welcome.DragWindow;
            var close=new WindowButton(true) {Bounds=Box(714,0,46,36)};
            close.Click+=delegate {Close();};
            Controls.Add(close);
            Caption(Text,30,14,670,43,27,Color.White);
            Caption(logon?"Administrator  /  System account  /  Changes affect the entire PC."
                :"Restore returns only the fields Aurelia changed to their original values.",30,58,700,26,15,Muted);
            Rule(98);
            if(logon) {
                SaverRow(true,112);
                Caption("Windows 11 may ignore this legacy setting. It cannot replace the Win+L screen.",
                    30,278,561,44,14,Gold);
            } else {
                PowerRow();
                Rule(261);
                SaverRow(false,274);
                Rule(425);
                Caption("Experimental logon settings",30,438,475,30,18,Gold);
                Caption("Built-in Windows savers only. Windows may ignore this setting.",30,470,505,24,14,Muted);
                ActionButton("Open as admin…",548,448,182).Click+=OpenLogon;
                Rule(509);
            }
            var done=ActionButton("Done",610,logon?282:519,120);
            done.Click+=delegate {Close();};
            CancelButton=done;
        }
        void PowerRow() {
            var heading=Caption("Display after Win+L",30,112,700,30,19,Gold);
            Caption("Seconds until displays turn off while locked. Set either timer to 0 for never.",30,145,700,24,15,Muted);
            try {
                var group=new LockDisplay();
                var values=group.Read();
                heading.Text+="   ·   "+group.PlanName;
                var ac=Seconds("Plugged in (seconds)",30,178,205,uint.MaxValue);
                var dc=Seconds("On battery (seconds)",254,178,205,uint.MaxValue);
                Bind(group,values,"lock display timers",178,delegate(string[] data) {
                    ac.Value=uint.Parse(data[0]);
                    dc.Value=uint.Parse(data[1]);
                },delegate {return new[]{ac.Value.ToString("0"),dc.Value.ToString("0")};});
            } catch(Exception ex) {Caption(ex.Message,30,180,700,60,15,Gold);}
        }
        sealed class Choice {
            public string Name,Path;
            public override string ToString() {return Name;}
        }
        void SaverRow(bool logon,int y) {
            Caption(logon?"Legacy sign-in screensaver":"Your desktop screensaver",30,y,700,30,19,Gold);
            Caption(logon?"Only built-in Windows savers. The timer applies to the old logon screen."
                :"Starts after inactivity before locking. Your sign-in preference stays unchanged.",
                30,y+33,700,24,15,Muted);
            try {
                var group=new SaverSettings(logon);
                var values=group.Read();
                Caption("Screensaver",30,y+66,247,25,14,Muted);
                var list=new ComboBox {AccessibleName="Screensaver",DropDownStyle=ComboBoxStyle.DropDownList,
                    Font=Face(17),FlatStyle=FlatStyle.Flat,BackColor=Field,ForeColor=Color.White,
                    Bounds=Box(30,y+96,247,36),DropDownWidth=D(360)};
                Controls.Add(list);
                list.Items.Add(new Choice {Name="None"});
                if(!logon && File.Exists(Setup.Target)) list.Items.Add(new Choice {Name="Aurelia",Path=Setup.Target});
                foreach(var path in SaverSettings.WindowsSavers()) {
                    string name=Path.GetFileNameWithoutExtension(path);
                    if(name=="scrnsave") name="Blank";
                    if(name=="ssText3d") name="3D Text";
                    if(name=="PhotoScreensaver") name="Photos";
                    list.Items.Add(new Choice {Name=name,Path=path});
                }
                var wait=Seconds("Wait (seconds)",295,y+66,164,86400);
                list.SelectedIndexChanged+=delegate {wait.Enabled=list.SelectedIndex>0;};
                Bind(group,values,logon?"system logon settings":"desktop screensaver",y+66,delegate(string[] data) {
                    if(!logon && !string.IsNullOrEmpty(data[0]) && !list.Items.Cast<Choice>().Any(c=>Package.SamePath(c.Path,data[0])))
                        list.Items.Add(new Choice {Name=Path.GetFileName(data[0].Trim('"')),Path=data[0]});
                    list.SelectedIndex=0;
                    if(data[2]=="1" && !string.IsNullOrEmpty(data[0])) {
                        foreach(Choice c in list.Items)
                            if(Package.SamePath(c.Path,data[0])) list.SelectedItem=c;
                        if(list.SelectedIndex==0) throw new IOException("Unrecognized logon saver. Editing is disabled.");
                    }
                    uint seconds;
                    if(!uint.TryParse(data[1],out seconds)) seconds=60;
                    wait.Maximum=Math.Max(seconds,86400u);
                    wait.Value=seconds;
                },delegate {
                    var choice=(Choice)list.SelectedItem;
                    if(choice.Path==null) {
                        if(values[2]!="1" || string.IsNullOrEmpty(values[0])) return values;
                        if(MessageBox.Show(this,"Disable the screensaver? This can prevent automatic locking through the screensaver.",
                            Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)
                            return null;
                        return new string[]{null,values[1],"0"};
                    }
                    if(wait.Value<1) throw new IOException("Choose a wait time of at least one second.");
                    if(!File.Exists(choice.Path.Trim('"'))) throw new IOException("The selected screensaver is missing.");
                    string path=Package.SamePath(choice.Path,values[0]) ? values[0] : choice.Path;
                    return new[]{path,wait.Value.ToString("0"),"1"};
                });
            } catch(Exception ex) {Caption(ex.Message,30,y+65,700,65,15,Gold).BringToFront();}
        }

        void Bind(SettingsGroup group,string[] values,string section,int y,Action<string[]> fill,Func<string[]> selection) {
            fill(values);
            bool hasBackup=group.HasBackup;
            var restore=ActionButton("Restore",484,y+23,116);
            var apply=ActionButton("Apply",610,y+23,120,true);
            restore.AccessibleName="Restore "+section;
            apply.AccessibleName="Apply "+section;
            restore.Enabled=hasBackup;
            EventHandler change=delegate(object sender,EventArgs e) {
                try {
                    bool undo=sender==restore;
                    if(undo && MessageBox.Show(this,"Restore the original "+section+"? This replaces later edits to those fields.",
                        Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                    var target=undo ? null : selection();
                    if(!undo && target==null) return;
                    group.Change(values,target);
                    group.Read().CopyTo(values,0);
                    fill(values);
                    MessageBox.Show(this,undo?"Original settings restored.":experimental
                        ?"Registry values saved. Windows may ignore these settings.":"Settings saved.",Text);
                } catch(Exception ex) {MessageBox.Show(this,ex.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                try {restore.Enabled=group.HasBackup;} catch(Exception) {restore.Enabled=false;}
            };
            restore.Click+=change;
            apply.Click+=change;
        }
        public static bool Administrator {
            get {using(var user=WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(user).IsInRole(WindowsBuiltInRole.Administrator);}
        }
        async void OpenLogon(object sender,EventArgs args) {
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
