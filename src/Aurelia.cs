using System;
using Microsoft.Win32;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

[assembly: AssemblyTitle("Aurelia")]
[assembly: AssemblyDescription("Midnight gold particle screensaver")]
[assembly: AssemblyProduct("Aurelia")]
[assembly: AssemblyVersion("1.5.0.0")]

namespace Aurelia {
    static class Program {
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr handle);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr handle,out Rectangle rect);
        [DllImport("user32.dll")] static extern IntPtr SetParent(IntPtr child,IntPtr parent);

        [STAThread]
        public static void Main(string[] args) {
            bool saver=Path.GetExtension(Application.ExecutablePath).Equals(".scr",StringComparison.OrdinalIgnoreCase);
            string option=args.Length==0 ? "" : args[0].ToLowerInvariant().Replace('-','/');
            if(!saver && (option=="/silent" || option=="/uninstall")) {
                bool remove=option=="/uninstall";
                bool quiet=remove ? args.Length==2 && args[1].Equals("/silent",StringComparison.OrdinalIgnoreCase) : true;
                Environment.ExitCode=args.Length==(remove && quiet?2:1) ? Package.Run(remove,quiet) : 87;
                return;
            }
            SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(option=="/logon") {
                if(saver || args.Length!=1 || !WindowsDialog.Administrator) {Environment.ExitCode=5;return;}
                Application.Run(new WindowsDialog(true));
                return;
            }
            bool installed=saver || Package.SamePath(Application.ExecutablePath,Package.Launcher);
            Look.Load((option=="/s" && args.Length==2) ? args[1] : null);
            if(option=="/s" || option=="/preview") {
                bool first;
                using(var single=new System.Threading.Mutex(false,@"Local\Aurelia.Fullscreen",out first)) {
                    if(first) Fullscreen();
                }
                return;
            }
            if(option=="/p" || option.StartsWith("/p:")) {
                long value;
                if(!long.TryParse(args.Length>1 ? args[1] : option.Substring(Math.Min(3,option.Length)),out value)) return;
                IntPtr host=new IntPtr(value);
                if(IsWindow(host)) Miniature(host);
                return;
            }

            if(option=="" || option=="/c" || option.StartsWith("/c:"))
                Application.Run(new Welcome(installed));
            else Environment.ExitCode=87;
        }

        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool GetUserObjectInformation(IntPtr handle,int index,System.Text.StringBuilder name,int bytes,out int length);
        static bool OnSaverDesktop() {
            var name=new System.Text.StringBuilder(256);
            int length;
            return GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,name.Capacity*2,out length) &&
                name.ToString().Replace("-","").Equals("ScreenSaver",StringComparison.OrdinalIgnoreCase);
        }

        static void Fullscreen() {
            using(var screens=new Displays(true)) {
                if(!screens.Refresh(Displays.Read())) return;
                Point start=Cursor.Position;
                var changes=new DisplayChanges();
                int sessionChanged=0;
                // A Windows-managed secure saver can be running on its own desktop as
                // the lock notification arrives. Let Windows handle that lock transition.
                bool secure=OnSaverDesktop();
                SessionSwitchEventHandler onSwitch=delegate(object sender,SessionSwitchEventArgs e) {
                    if(secure && e.Reason==SessionSwitchReason.SessionLock) return;
                    System.Threading.Interlocked.Exchange(ref sessionChanged,1);
                };
                EventHandler onDisplay=delegate {changes.Notify();};
                PowerModeChangedEventHandler onPower=delegate {
                    changes.Notify();
                };
                screens.ShouldExit=delegate {
                    if(System.Threading.Volatile.Read(ref sessionChanged)!=0) return true;
                    bool moved=false;
                    if(screens.PointerMoved) {
                        screens.PointerMoved=false;
                        Point p=Cursor.Position;
                        moved=Math.Abs(p.X-start.X)>4 || Math.Abs(p.Y-start.Y)>4;
                    }
                    if(changes.Due(Environment.TickCount) || moved) {
                        var layout=Displays.Read();
                        if(screens.Refresh(layout)) start=Cursor.Position;
                        else if(moved && layout.Count!=0) return true;
                    }
                    return false;
                };
                SystemEvents.SessionSwitch+=onSwitch;
                SystemEvents.DisplaySettingsChanged+=onDisplay;
                SystemEvents.PowerModeChanged+=onPower;
                Cursor.Hide();
                try {Application.Run();}
                finally {
                    Cursor.Show();
                    SystemEvents.PowerModeChanged-=onPower;
                    SystemEvents.DisplaySettingsChanged-=onDisplay;
                    SystemEvents.SessionSwitch-=onSwitch;
                }
            }
        }

        static void Miniature(IntPtr host) {
            Rectangle size;
            if(!GetClientRect(host,out size) || size.Width<=0 || size.Height<=0) return;
            using(var mini=new Form {TopLevel=false,ShowInTaskbar=false,FormBorderStyle=FormBorderStyle.None,
                Bounds=size,BackColor=Color.Black}) {
                SetParent(mini.Handle,host);
                mini.Controls.Add(new Scene(true) { Dock=DockStyle.Fill });
                using(var watch=new Timer {Interval=350}) {
                    watch.Tick+=delegate {
                        if(!IsWindow(host) || mini.IsDisposed) Application.ExitThread();
                    };
                    watch.Start();
                    mini.Show();
                    Application.Run();
                }
            }
        }
    }

    sealed class Welcome : Form {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,int message,IntPtr wp,IntPtr lp);
        internal static void DragWindow(object sender,MouseEventArgs e) {
            if(e.Button!=MouseButtons.Left) return;
            ReleaseCapture();
            // WM_NCLBUTTONDOWN, HTCAPTION. Let Windows manage movement across displays.
            SendMessage(((Control)sender).FindForm().Handle,0xA1,new IntPtr(2),IntPtr.Zero);
        }
        readonly bool installed;
        readonly float factor;
        int D(int v) {return (int)Math.Round(v*factor);}
        Rectangle Box(int x,int y,int w,int h) {return new Rectangle(D(x),D(y),D(w),D(h));}
        static Color Ink=Color.FromArgb(10,15,28);
        static Color Gold=Color.FromArgb(249,210,154);
        readonly Button[] swatches=new Button[5];
        Button stream, focus, custom;
        Scene scene;
        Label tintName;
        void SelectLook(bool recreate=true) {
            stream.BackColor=Look.Bokeh ? Ink:Gold;
            stream.ForeColor=Look.Bokeh ? Color.White:Ink;
            focus.BackColor=Look.Bokeh ? Gold:Ink;
            focus.ForeColor=Look.Bokeh ? Ink:Color.White;
            string name="#"+Look.Value.Substring(1,6);
            for(int i=0;i<swatches.Length;i++) {
                bool active=Look.Tint.ToArgb()==Look.Tints[i].ToArgb();
                if(active) name=Look.Names[i];
                swatches[i].Text=active?"✓":"";
            }
            tintName.Text=name;
            if(recreate) scene.Recolor();
        }
        public Welcome(bool settings) {
            installed=settings;
            var area=Screen.FromPoint(Cursor.Position).WorkingArea;
            using(var g=Graphics.FromHwnd(IntPtr.Zero))
                factor=Math.Min(g.DpiX/96f,Math.Min((area.Height-70)/695f,(area.Width-30)/812f));
            AutoScaleMode=AutoScaleMode.None;
            ClientSize=Box(0,0,800,688).Size;
            Text=installed?"Aurelia":"Aurelia Setup";
            BackColor=Ink;
            FormBorderStyle=FormBorderStyle.None;
            MouseDown+=DragWindow;
            KeyPreview=true;
            KeyDown+=delegate(object sender,KeyEventArgs e) { if(e.KeyCode==Keys.Escape) Close(); };
            MaximizeBox=false;
            StartPosition=FormStartPosition.CenterScreen;
            Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            var picture=Box(0,0,800,338);
            scene=new Scene() {Bounds=picture,Font=new Font("Segoe UI",D(17),FontStyle.Regular,GraphicsUnit.Pixel)};
            scene.MouseDown+=DragWindow;
            Controls.Add(scene);
            var minimize=new WindowButton(false) {Bounds=Box(708,0,46,36)};
            var close=new WindowButton(true) {Bounds=Box(754,0,46,36)};
            minimize.Click+=delegate {WindowState=FormWindowState.Minimized;};
            close.Click+=delegate {Close();};
            Controls.Add(minimize);
            Controls.Add(close);
            minimize.BringToFront();
            close.BringToFront();
            var logo=new PictureBox {Bounds=Box(32,354,42,42),Image=Icon.ToBitmap(),
                SizeMode=PictureBoxSizeMode.Zoom,AccessibleName="Aurelia"};
            logo.Disposed+=delegate {logo.Image.Dispose();};
            Controls.Add(logo);
            Caption("Aurelia",82,351,147,48,32,Color.White);
            Caption("PARTICLE SCREENSAVER   ·   v"+Release.Current.ToString(3),231,363,315,28,13,Gold);
            var windows=ButtonAt("Windows settings…",568,353,200,false);
            Caption("Motion",32,414,95,40,16,Color.White);
            stream=ButtonAt("Light stream",135,413,155,false);
            focus=ButtonAt("Soft focus",300,413,150,false);
            stream.Click+=delegate {Look.Bokeh=false; SelectLook();};
            focus.Click+=delegate {Look.Bokeh=true; SelectLook();};
            var black=new CheckBox {Text="True black",Checked=Look.Black,ForeColor=Color.White,
                Bounds=Box(472,413,125,43),Font=new Font("Segoe UI",D(16),FontStyle.Regular,GraphicsUnit.Pixel)};
            black.CheckedChanged+=delegate { Look.Black=black.Checked; scene.Recolor(); };
            Controls.Add(black);
            var span=new CheckBox {Text="Span displays",Checked=Look.Span,ForeColor=Color.White,
                Bounds=Box(610,413,160,43),Font=new Font("Segoe UI",D(16),FontStyle.Regular,GraphicsUnit.Pixel)};
            span.CheckedChanged+=delegate {Look.Span=span.Checked;};
            Controls.Add(span);
            Caption("Color",32,469,90,40,16,Color.White);
            for(int i=0;i<swatches.Length;i++) {
                int k=i;
                Button tile=ButtonAt("",135+55*i,468,43,false);
                tile.BackColor=Look.Tints[i];
                tile.ForeColor=Ink;
                tile.AccessibleName=Look.Names[i];
                tile.FlatAppearance.BorderSize=0;
                tile.FlatAppearance.MouseOverBackColor=ControlPaint.Light(Look.Tints[i]);
                tile.Click+=delegate {Look.Tint=Look.Tints[k]; SelectLook();};
                swatches[i]=tile;
            }
            custom=ButtonAt("Custom…",414,468,112,false);
            custom.Click+=delegate {
                using(var dialog=new ColorDialog {Color=Look.Tint,FullOpen=true}) {
                    if(dialog.ShowDialog(this)==DialogResult.OK) { Look.Tint=dialog.Color; SelectLook(); }
                }
            };
            tintName=new Label {Bounds=Box(540,469,220,40),TextAlign=ContentAlignment.MiddleLeft,ForeColor=Color.White,
                Font=new Font("Segoe UI",D(15),FontStyle.Regular,GraphicsUnit.Pixel)};
            Controls.Add(tintName);
            SelectLook(false);
            Caption("Haze",32,521,90,43,16,Color.White);
            var haze=new TrackBar {AccessibleName="Haze intensity",Minimum=0,Maximum=200,Value=Look.Haze,
                TickStyle=TickStyle.None,LargeChange=10,AutoSize=false,Bounds=Box(128,530,434,32)};
            var level=new Label {Bounds=Box(567,521,75,43),TextAlign=ContentAlignment.MiddleCenter,
                Text=haze.Value+"%",ForeColor=Gold,Font=tintName.Font};
            Controls.Add(haze);
            Controls.Add(level);
            var redraw=new Timer {Interval=120};
            redraw.Tick+=delegate {redraw.Stop();scene.Recolor();};
            Disposed+=delegate {redraw.Dispose();};
            haze.ValueChanged+=delegate {
                Look.Haze=haze.Value;
                level.Text=haze.Value+"%";
                redraw.Stop();
                redraw.Start();
            };
            ButtonAt("Reset haze",650,521,118,false).Click+=delegate {haze.Value=100;};
            bool update=!installed && Setup.OlderVersion(Setup.Target)!=null;
            bool enable=installed && !Package.Selected;
            const string inactive="Preview without enabling. Enable Aurelia opens Windows Screen Saver Settings.";
            const string enabledHint="Start now asks Windows to run Aurelia. Win+L shows the Windows lock screen.";
            var hint=Caption(enable ? inactive : installed ? enabledHint
                : update ? "Update keeps your Windows wait time and sign-in settings. Your previous version is backed up."
                : "Preview runs on all displays. Install selects Aurelia in Windows Screen Saver Settings.",
                32,578,742,28,15,Color.FromArgb(181,194,219));
            var preview=ButtonAt("Preview full screen",32,620,204,false);
            preview.Click+=async delegate {
                try {
                    using(var proc=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"/s "+Look.Value) {UseShellExecute=false})) {
                        Hide();
                        await System.Threading.Tasks.Task.Run((Action)proc.WaitForExit);
                    }
                } catch(Exception ex) { MessageBox.Show(ex.Message,"Preview"); }
                finally { Show(); Activate(); }
            };
            var check=ButtonAt("Check for updates",247,620,187,false);
            check.Click+=CheckUpdates;
            Button launch=null;
            if(installed) {
                launch=ButtonAt(enable?"Enable":"Start now",445,620,128,false);
                launch.Click+=delegate {
                    if(Package.Selected) StartNow();
                    else EnableSaver();
                };
            }
            windows.Click+=delegate {
                scene.Visible=false;
                try {
                    using(var dialog=new WindowsDialog(false)) dialog.ShowDialog(this);
                    if(installed) {
                        bool selected=Package.Selected;
                        launch.Text=selected?"Start now":"Enable";
                        hint.Text=selected?enabledHint:inactive;
                    }
                } finally {scene.Visible=true;}
            };
            var primary=ButtonAt(installed ? "Save settings" : update ? "Update Aurelia" : "Install Aurelia",584,620,184,true);
            primary.Click+=delegate {
                if(!installed) {Install();return;}
                try { Look.Save();Close(); }
                catch(Exception ex) { MessageBox.Show(ex.Message,"Unable to save settings"); }
            };
        }
        Label Caption(string text,int x,int y,int width,int height,int pixels,Color color,
                     ContentAlignment align=ContentAlignment.MiddleLeft) {
            var label=new Label { Text=text, ForeColor=color,TextAlign=align, Bounds=Box(x,y,width,height),
                Font=new Font("Segoe UI",D(pixels),FontStyle.Regular,GraphicsUnit.Pixel)};
            Controls.Add(label);
            return label;
        }
        Button ButtonAt(string name,int x,int y,int w,bool primary) {
            var result=new Button {Text=name,Bounds=Box(x,y,w,43),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                BackColor=primary?Gold:Ink, ForeColor=primary?Ink:Color.White,
                Font=new Font("Segoe UI Semibold",D(16),FontStyle.Regular,GraphicsUnit.Pixel)};
            result.FlatAppearance.BorderColor=primary?Gold:Color.FromArgb(87,102,128);
            result.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(255,226,184):Color.FromArgb(31,40,60);
            Controls.Add(result);
            return result;
        }
        void StartNow() {
            try {
                if(!Package.Selected) {
                    MessageBox.Show(this,"Select Aurelia in Windows Screen Saver Settings first.","Aurelia");
                    return;
                }
                // WM_SYSCOMMAND / SC_SCREENSAVE. One request, never triggered by a session change.
                if(!PostMessage(GetDesktopWindow(),0x0112,new IntPtr(0xF140),IntPtr.Zero))
                    throw new InvalidOperationException("Windows could not start the screen saver.");
                Close();
            } catch(Exception ex) {MessageBox.Show(this,ex.Message,"Start now");}
        }

        async void CheckUpdates(object sender,EventArgs e) {
            var button=(Button)sender;
            // Keep Close and Minimize available while GitHub responds.
            foreach(Control item in Controls) if(item is Button && !(item is WindowButton)) item.Enabled=false;
            button.Text="Checking…";
            try {
                var release=await Release.Check(Release.Current);
                if(IsDisposed) return;
                if(release.Version<=Release.Current) {
                    MessageBox.Show(this,"Aurelia v"+Release.Current.ToString(3)+" is up to date.","Aurelia");
                    return;
                }
                if(!release.ShowChanges(this)) return;
                button.Text="Downloading…";
                string path=await release.Download(Path.Combine(Look.Folder,"Updates"));
                if(IsDisposed) return;
                if(MessageBox.Show(this,"Aurelia "+release.Tag+" matches the SHA-256 checksum on GitHub. "+
                    "The installer is unsigned.\n\nOpen setup now? Unsaved appearance changes will be lost.\n\n"+path,
                    "Download verified",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
                using(var file=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    release.Verify(File.ReadAllBytes(path));
                    Process.Start(new ProcessStartInfo(path) {UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path)});
                }
                Close();
            } catch(Exception ex) {
                if(!IsDisposed) MessageBox.Show(this,ex.Message,"Unable to update Aurelia");
            } finally {
                if(!IsDisposed) {
                    button.Text="Check for updates";
                    foreach(Control item in Controls) if(item is Button && !(item is WindowButton)) item.Enabled=true;
                }
            }
        }
        void EnableSaver() {
            try {
                Look.Save();
                new SaverSettings(false).OpenWindowsPicker(delegate {
                    Process.Start(new ProcessStartInfo(Setup.Target) {UseShellExecute=true,Verb="install"});
                });
                Close();
            } catch(Exception ex) { MessageBox.Show(ex.Message,"Unable to enable Aurelia"); }
        }
        void Install() {
            bool update=Setup.OlderVersion(Setup.Target)!=null;
            if(Package.Run(false,false)!=0) return;
            if(!update) {EnableSaver();return;}
            try {
                Look.Save();
                MessageBox.Show(this,"Aurelia was updated to v"+Release.Current.ToString(3)+".","Update complete");
                Close();
            } catch(Exception ex) {MessageBox.Show(ex.Message,"Unable to save appearance");}
        }
    }
}
