using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace Aurelia {
    static class Bench {
        public static void Run() {
            var forms=new List<Form>();
            var renderers=new List<Direct2D>();
            var layout=Displays.Read();
            var sky=Displays.Panorama(layout.Values);
            var origins=new List<System.Drawing.Point>();
            try {
                foreach(var rect in layout.Values) {
                    var form=new Form {FormBorderStyle=FormBorderStyle.None,ClientSize=rect.Size};
                    forms.Add(form);
                    origins.Add(rect.Location);
                    var target=new Direct2D(form.Handle,rect.Size,sky);
                    renderers.Add(target);
                    Console.WriteLine("{0} hardware={1}",rect.Size,target.Hardware);
                    target.Draw(sky,0,rect.Location);
                }
                GC.Collect();
                var p=Process.GetCurrentProcess();
                var cpu=p.TotalProcessorTime;
                var clock=Stopwatch.StartNew();
                int frames=0;
                while(clock.Elapsed.TotalSeconds<8) {
                    double time=clock.Elapsed.TotalSeconds;
                    for(int i=0;i<renderers.Count;i++) renderers[i].Draw(sky,time,origins[i]);
                    frames++;
                    int wait=(int)(frames*1000/60.0-clock.Elapsed.TotalMilliseconds);
                    if(wait>0) Thread.Sleep(wait);
                }
                double dt=clock.Elapsed.TotalSeconds;
                p.Refresh();
                Console.WriteLine("{0:F1} frames/s, {1:F2}% CPU, {2:F1} MiB working set, {3:F1} MiB private",
                    frames/dt,(p.TotalProcessorTime-cpu).TotalSeconds*100/(dt*Environment.ProcessorCount),
                    p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0);
            } finally {
                foreach(var d in renderers) d.Dispose();
                foreach(var f in forms) f.Dispose();
            }
        }
    }
}
