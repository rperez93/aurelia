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
            var origins=new List<System.Drawing.Point>();
            Look.Load(null);
            var p=Process.GetCurrentProcess();
            var startup=p.TotalProcessorTime;
            var init=Stopwatch.StartNew();
            var sky=Displays.Panorama(layout.Values);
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
                Console.WriteLine("First frame {0:F1} ms, {1:F1} CPU ms, preset {2}",init.Elapsed.TotalMilliseconds,
                    (p.TotalProcessorTime-startup).TotalMilliseconds,Look.Value);
                GC.Collect();
                var costs=new double[480];
                var cpu=p.TotalProcessorTime;
                var clock=Stopwatch.StartNew();
                int frames=0;
                double total=0;
                while(frames<costs.Length) {
                    double time=clock.Elapsed.TotalSeconds;
                    for(int i=0;i<renderers.Count;i++) renderers[i].Draw(sky,time,origins[i]);
                    double duration=clock.Elapsed.TotalMilliseconds-time*1000;
                    costs[frames++]=duration;
                    total+=duration;
                    int wait=(int)(frames*1000/60.0-clock.Elapsed.TotalMilliseconds);
                    if(wait>0) Thread.Sleep(wait);
                }
                double dt=clock.Elapsed.TotalSeconds;
                var used=p.TotalProcessorTime-cpu;
                Array.Sort(costs);
                p.Refresh();
                Console.WriteLine("{0:F1} frames/s, {1:F2}% CPU, {2:F1} MiB working set, {3:F1} MiB private",
                    frames/dt,used.TotalSeconds*100/(dt*Environment.ProcessorCount),
                    p.WorkingSet64/1048576.0,p.PrivateMemorySize64/1048576.0);
                Console.WriteLine("Frame submission mean {0:F3} ms, p95 {1:F3} ms, p99 {2:F3} ms, CPU {3:F3} ms/frame",
                    total/frames,costs[frames*95/100],costs[frames*99/100],used.TotalMilliseconds/frames);
            } finally {
                foreach(var d in renderers) d.Dispose();
                foreach(var f in forms) f.Dispose();
            }
        }
    }
}
