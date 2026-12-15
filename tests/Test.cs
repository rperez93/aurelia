using System;
using System.Collections.Generic;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
namespace Aurelia {
    static class Test {
        static void Check(bool condition,[System.Runtime.CompilerServices.CallerLineNumber] int line=0) {
            if(!condition) throw new Exception("Aurelia check failed at Test.cs line "+line);
        }
        [STAThread]
        public static void Main(string[] args) {
            Program.SetProcessDpiAwarenessContext(new IntPtr(-4));
            if(args.Length>0 && args[0]=="bench") {Bench.Run();return;}
            Look.Load("3FEBB55");
            Check(Look.Bokeh && Look.Black && Look.Value=="3FEBB55");
            using(var dark=Export.Frame(new Size(640,360),1)) {
                int count=0;
                for(int y=0;y<360;y+=4) for(int x=0;x<640;x+=4)
                    if(dark.GetPixel(x,y).ToArgb()==Color.Black.ToArgb()) count++;
                Check(count>7000 && count<14400);
                Console.WriteLine("True black confirmed between particles");
            }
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
            using(var form=new Welcome(false)) Check(form.Controls.Count>=6);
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
            Export.Preview("true-black.png","2FFC075");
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
