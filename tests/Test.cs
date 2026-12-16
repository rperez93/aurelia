using System;
using System.Text;
using System.IO;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
namespace Aurelia {
    static class Test {
        static void Check(bool condition,[System.Runtime.CompilerServices.CallerLineNumber] int line=0) {
            if(!condition) throw new Exception("Aurelia check failed at Test.cs line "+line);
        }
        static void CheckPanorama(Rectangle first, Rectangle second) {
            var sky=Displays.Panorama(new[]{first,second});
            var desktop=Rectangle.Union(first,second);
            Check(sky.Desktop==desktop);
            foreach(double time in new[]{0.0,.061,.187,8.25,2.018}) {
                using(var whole=Export.Frame(desktop.Size,time,sky,desktop.Location)) {
                    foreach(var monitor in new[]{first,second}) {
                        using(var part=Export.Frame(monitor.Size,time,sky,monitor.Location)) {
                            int mismatches=0;
                            for(int y=0;y<part.Height;y++) for(int x=0;x<part.Width;x++) {
                                var a=whole.GetPixel(monitor.Left-desktop.Left+x,monitor.Top-desktop.Top+y);
                                var b=part.GetPixel(x,y);
                                if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>5) mismatches++;
                            }
                            // Allow small interpolation differences between Direct2D targets.
                            Check(mismatches<part.Width*part.Height/1000);
                        }
                    }
                }
            }
        }

        static void CheckBlack(string preset) {
            Look.Load(preset);
            Check(Look.Black && Look.Span && Look.Value==preset);
            int w,h;
            var bg=new Sky(0).Texture(0,out w,out h);
            Check(w>1 && h>1);
            Check(Color.FromArgb(bg[w/8]).B>20);
            Check(bg[h/2*w+w-1]==Color.Black.ToArgb());
            using(var dark=Export.Frame(new Size(640,360),1)) {
                int count=0;
                for(int y=0;y<360;y+=4) for(int x=0;x<640;x+=4)
                    if(dark.GetPixel(x,y).ToArgb()==Color.Black.ToArgb()) count++;
                Console.WriteLine("Black samples for "+preset+": "+count+" of 14400");
                Check(count>7200 && count<14400);
                Check(dark.GetPixel(84,6).B>20);
            }
        }

        static void CheckFlow(bool vertical) {
            var a=new Rectangle(-200,0,200,100);
            var b=new Rectangle(0,90,200,100);
            if(vertical) {
                a=new Rectangle(0,-200,100,200);
                b=new Rectangle(90,0,100,200);
            }
            var guide=new Flow(Rectangle.Union(a,b),new[]{a,b},vertical);
            foreach(double y in new[]{.45,.57,.70}) {
                double join=guide.Guide(.5,y);
                Check(join*190>90 && join*190<100);
                double left=guide.Guide(.49999,y),right=guide.Guide(.50001,y);
                Check(Math.Abs(left-right)<.0001 && Math.Abs(left+right-2*join)<1e-8);
            }
            CheckPanorama(a,b);
        }

        static void CheckHaze() {
            int w,h;
            Look.Load("264BEFF-0");
            Check(Look.Haze==0 && Look.Value=="264BEFF-0");
            var off=new Sky(0).Texture(0,out w,out h);
            Check(Array.TrueForAll(off,p=>p==Color.Black.ToArgb()));
            Look.Load("264BEFF");
            Check(Look.Haze==100);
            var normal=new Sky(0).Texture(0,out w,out h);
            Look.Load("264BEFF-200");
            var bright=new Sky(0).Texture(0,out w,out h);
            Check(Color.FromArgb(bright[w/8]).G>Color.FromArgb(normal[w/8]).G);
            Check(bright[w*h-1]==Color.Black.ToArgb());
            foreach(string bad in new[]{"0112233-201","0112233--1","0112233-","0112233-1-2"}) {
                Look.Load(bad);
                Check(Look.Value=="264BEFF-200");
            }
        }

        static void CheckFrame(AppDialog dialog) {
            Check(dialog.ShowIcon && dialog.Icon==AppDialog.AppIcon && dialog.Icon!=null);
            Check(dialog.Padding.All>=2);
            using(var bitmap=new Bitmap(dialog.Width,dialog.Height)) {
                dialog.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
                if(dialog.FormBorderStyle==FormBorderStyle.None) {
                    int w=dialog.Width-1,h=dialog.Height-1;
                    foreach(Point p in new[]{new Point(0,0),new Point(w,0),new Point(0,h),new Point(w,h)})
                        Check(bitmap.GetPixel(p.X,p.Y).ToArgb()==AppDialog.Edge.ToArgb());
                    Check(bitmap.GetPixel(w/2,h/2).ToArgb()!=AppDialog.Edge.ToArgb());
                }
            }
            foreach(Control item in dialog.Controls)
                if(item is WindowButton) Check(item.Top>=dialog.Padding.Top && item.Right<=dialog.ClientSize.Width-dialog.Padding.Right);
        }
        static void CheckPrompts() {
            using(var ask=new Prompt("Restore the original settings?","Aurelia",true,false)) {
                CheckFrame(ask);
                Check(ask.AcceptButton.DialogResult==DialogResult.No && ask.CancelButton.DialogResult==DialogResult.No);
            }
            using(var info=new Prompt(new string('x',2048),"Aurelia setup",false,true)) {
                CheckFrame(info);
                Check(info.AcceptButton.DialogResult==DialogResult.OK);
            }
            foreach(bool logon in new[]{false,true}) using(var settings=new WindowsDialog(logon)) CheckFrame(settings);
            Console.WriteLine("Dialog icon, border, close button clearance and safe confirmation defaults passed");
        }
        static void CheckUpdates() {
            var current=new Version(1,1,0,0);
            string json="{\"tag_name\":\"v1.3.0\",\"body\":\"Fallback\",\"assets\":[{\"name\":\"AureliaSetup.exe\","+
                "\"size\":3,\"digest\":\"sha256:ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad\"}]}";
            var release=Release.Parse(Encoding.UTF8.GetBytes(json));
            Check(release.Available && release.Notes=="Fallback" && release.Version>current);
            using(var dialog=release.ChangesDialog()) {
                CheckFrame(dialog);
                dialog.Size=dialog.MinimumSize;
                dialog.PerformLayout();
                foreach(Control item in dialog.Controls) Check(dialog.DisplayRectangle.Contains(item.Bounds));
                CheckFrame(dialog);
                Check(dialog.FormBorderStyle==FormBorderStyle.Sizable && dialog.CancelButton.DialogResult==DialogResult.Cancel);
            }
            release.Verify(Encoding.UTF8.GetBytes("abc"));
            try {release.Verify(Encoding.UTF8.GetBytes("abd"));Check(false);} catch(InvalidDataException) {}
            foreach(string bad in new[]{"v1.3.0-beta","v1.3.0/../bad"}) {
                try {Release.Parse(Encoding.UTF8.GetBytes(json.Replace("v1.3.0",bad)));Check(false);}
                catch(InvalidDataException) {}
            }
            Check(!Release.Parse(Encoding.UTF8.GetBytes(json.Replace("sha256","sha1"))).Available);
            string log="## Unreleased\nFuture\n## 1.4.0\nFuture\n## 1.3.0\n**Haze**\n## [1.2.0]\nSpan\n## 1.1.0\nOld";
            string changes=Release.Changes(log,current,release.Version);
            Check(changes.Contains("Haze") && changes.Contains("Span") && !changes.Contains("Future") &&
                !changes.Contains("Old") && !changes.Contains("**"));
            Check(Release.Changes(log,release.Version,release.Version)=="");
        }

        // Explicit integration test only. Never launch a downloaded executable.
        static void CheckGitHub() {
            var release=Release.Check(new Version(1,0,0,0)).GetAwaiter().GetResult();
            Console.WriteLine(release.Tag+"\n"+release.Notes);
            Check(release.Notes.Contains("Version "+release.Version.ToString(3)) && release.Notes.Contains("Version 1.1.0"));
            var folder=Path.Combine(Path.GetTempPath(),"AureliaTest-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try {
                var path=release.Download(folder).GetAwaiter().GetResult();
                release.Verify(File.ReadAllBytes(path));
                Console.WriteLine("GitHub download, assembly version and SHA-256 passed");
                if(release.Version<Release.Current) Check(Setup.OlderVersion(path)==release.Version);
            } finally {Directory.Delete(folder,true);}
        }

        [STAThread]
        public static void Main(string[] args) {
            Program.SetProcessDpiAwarenessContext(new IntPtr(-4));
            if(args.Length>0 && args[0]=="bench") {Bench.Run();return;}
            if(args.Length>0 && args[0]=="github") {CheckGitHub();return;}
            if(args.Length>0 && args[0]=="settings") {WindowsSettingsTest.ReadOnly();return;}
            WindowsSettingsTest.Run();
            var model=new Sky(0);
            var ready=System.Threading.Tasks.Task.Run((Action)model.PreparePreview);
            var original=new Sky(0);
            ready.GetAwaiter().GetResult();
            for(int id=0;id<=Sky.Shapes*Sky.Colors;id++) {
                int w,h,x,y;
                var expected=original.Texture(id,out w,out h);
                var actual=model.Texture(id,out x,out y);
                Check(w==x && h==y && System.Linq.Enumerable.SequenceEqual(expected,actual));
            }
            Console.WriteLine("Preview worker produced identical texture data");
            var changes=new DisplayChanges();
            Check(!changes.Due(0));
            changes.Notify();
            changes.Notify();
            Check(changes.Due(5) && !changes.Due(6));
            Check(!changes.Due(754) && changes.Due(755) && !changes.Due(9999));
            changes.Notify();
            Check(changes.Due(int.MaxValue) && !changes.Due(int.MinValue) && changes.Due(int.MinValue+750));
            using(var icon=Icon.ExtractAssociatedIcon(Path.GetFullPath("AureliaSetup.exe"))) Check(icon!=null);
            var shared=Displays.Panorama(new[]{new Rectangle(0,0,200,160),new Rectangle(200,0,200,160)});
            int width,height;
            var texture=shared.Texture(1,out width,out height);
            Check(ReferenceEquals(texture,shared.Texture(1,out width,out height)));
            Check(!ReferenceEquals(texture,shared.Texture(1,out width,out height)));
            CheckPrompts();
            CheckUpdates();
            CheckHaze();
            CheckFlow(false);
            CheckFlow(true);
            Console.WriteLine("Changelog, installer verification, haze and narrow joins passed");
            Look.Load("764BEFF");
            Check(Look.Black && Look.Bokeh && !Look.Span && Look.Value=="764BEFF");
            CheckBlack("264BEFF");
            CheckPanorama(new Rectangle(-264,0,264,160),new Rectangle(0,34,240,160));
            CheckBlack("3FEBB55");
            CheckPanorama(new Rectangle(30,-204,150,204),new Rectangle(0,0,228,150));
            Console.WriteLine("Horizontal and vertical panorama crops matched at samples, between samples and after time jumps");
            Look.Load("1FEBB55");
            Check(!Look.Black);
            Check(Look.Bokeh && Look.Value=="1FEBB55");
            Look.Load("0FFC075");
            Check(!Look.Bokeh && Look.Value=="0FFC075");
            using(var s=new Displays(false)) {
                // WinForms caps window sizes to the host desktop, including on CI.
                var grid=new SortedDictionary<string,Rectangle>();
                grid["A"]=new Rectangle(0,0,640,360);
                Check(s.Refresh(grid) && s.Count==1);
                var first=s.Window("A");
                grid["B"]=new Rectangle(-640,0,640,360);
                grid["C"]=new Rectangle(640,-100,360,640);
                Check(s.Refresh(grid) && s.Count==3);
                Check(!s.Refresh(grid));
                Check(s.Window("A")==first);
                var b=s.Window("B");
                var previous=s.Window("C").Controls[0];
                grid["C"]=new Rectangle(0,-360,640,360);
                grid.Remove("B");
                Check(s.Refresh(grid) && s.Count==2 && b.IsDisposed && previous.IsDisposed);
                Check(s.Window("C").Bounds==grid["C"]);
                grid["A"]=new Rectangle(-150,45,640,360);
                Check(s.Refresh(grid) && s.Window("A").Bounds==grid["A"]);
                grid.Remove("C");
                Check(s.Refresh(grid) && s.Count==1);
                grid.Clear();
                Check(!s.Refresh(grid) && s.Count==1);
                var physical=Displays.Read();
                if(physical.Count>0) {
                    Check(s.Refresh(physical));
                    Check(s.Count==physical.Count);
                } else Check(!s.Refresh(physical) && s.Count==1);
                Console.WriteLine("Display transitions passed. Active monitors: "+physical.Count);
                foreach(var item in physical) Console.WriteLine(item.Key+" "+item.Value);
            }
            foreach(bool installed in new[]{false,true}) using(var form=new Welcome(installed)) {
                Check(form.FormBorderStyle==FormBorderStyle.None && form.Icon==AppDialog.AppIcon);
                int buttons=0;
                bool updates=false,launch=false,slider=false,settings=false;
                foreach(Control c in form.Controls) {
                    if(c.Text=="Check for updates") updates=true;
                    if(c.Text=="Windows settings…") settings=true;
                    if(c.Text=="Start now" || c.Text=="Enable") launch=true;
                    if(c is TrackBar) {
                        var haze=(TrackBar)c;
                        Check(haze.Value==100 && haze.Minimum==0 && haze.Maximum==200);
                        haze.Value=75;
                        Check(Look.Haze==75);
                        haze.Value=100;
                        slider=true;
                    }
                    if(c is WindowButton) {
                        Check(c.AccessibleName=="Minimize" || c.AccessibleName=="Close");
                        buttons++;
                    }
                }
                Check(buttons==2 && updates && settings && slider && launch==installed);
            }
            using(var frame=Export.Frame(new Size(640,360),0)) {
                Check(frame.GetPixel(190,90)!=frame.GetPixel(590,350));
            }
            using(var window=new Form {ClientSize=new Size(1280,720)}) {
                var sky=new Sky(0);
                foreach(bool force in new[]{false,true}) {
                    using(var renderer=new Direct2D(window.Handle,window.ClientSize,sky,force)) {
                        Check(!force || !renderer.Hardware);
                        for(int i=0;i<8;i++) renderer.Draw(sky,i/60.0);
                        Console.WriteLine("Direct2D frames passed. Hardware = "+renderer.Hardware);
                    }
                }
            }
            Export.Preview("light-stream.png","0FFC075");
            Export.Preview("soft-focus.png","164BEFF");
            Export.Preview("true-black.png","264BEFF");
            using(var host=new Form {ClientSize=new Size(210,130)}) {
                var hwnd=host.Handle;
                using(var mini=Process.Start(new ProcessStartInfo("AureliaSetup.exe","/p "+hwnd.ToInt64()) {UseShellExecute=false})) {
                    var watch=Stopwatch.StartNew();
                    while(watch.ElapsedMilliseconds<1400) {
                        Application.DoEvents();
                        System.Threading.Thread.Sleep(15);
                    }
                    Check(!mini.HasExited);
                    host.Dispose();
                    if(!mini.WaitForExit(3500)) {
                        mini.Kill();
                        throw new Exception("Miniature did not exit.");
                    }
                    Check(mini.ExitCode==0);
                }
            }
            Console.WriteLine("Hidden initialization and hosted preview lifecycle passed");
        }
    }
}
