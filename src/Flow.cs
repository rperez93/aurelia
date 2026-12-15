using System;
using System.Collections.Generic;
using System.Drawing;

namespace Aurelia {
    // Guide the ribbon through the part of each shared edge that is actually visible.
    // Coordinates are normalized in the direction of travel, including stacked displays.
    sealed class Flow {
        struct Bend {
            public double Position, Shift, Width;
            public Bend(double position,double shift,double width) {
                Position=position; Shift=shift; Width=width;
            }
        }
        readonly Bend[] bends;
        public Flow(Rectangle desktop,IEnumerable<Rectangle> displays,bool vertical) {
            var cuts=new SortedDictionary<int,List<Rectangle>>();
            foreach(var r in displays) {
                var local=new Rectangle(r.X-desktop.X,r.Y-desktop.Y,r.Width,r.Height);
                if(vertical) local=new Rectangle(local.Y,local.X,local.Height,local.Width);
                foreach(int x in new[]{local.Left,local.Right}) {
                    if(!cuts.ContainsKey(x)) cuts[x]=new List<Rectangle>();
                    cuts[x].Add(local);
                }
            }
            var points=new List<Bend>();
            points.Add(new Bend(0,0,1));
            foreach(var edge in cuts) {
                int start=0,length=0;
                foreach(var a in edge.Value) foreach(var b in edge.Value) {
                    if(a.Right!=edge.Key || b.Left!=edge.Key) continue;
                    int top=Math.Max(a.Top,b.Top),overlap=Math.Min(a.Bottom,b.Bottom)-top;
                    if(overlap>length) {start=top;length=overlap;}
                }
                if(length==0) continue;
                double position=edge.Key/(double)(vertical?desktop.Height:desktop.Width);
                double span=vertical?desktop.Width:desktop.Height;
                double mid=(start+.5*length)/span;
                double width=length/span;
                double baseline=.84-.54*position;
                // Wide joins preserve the full sweep. Narrow joins concentrate the central stream.
                double margin=.17*width;
                double shift=Math.Max(mid-margin,Math.Min(mid+margin,baseline))-baseline;
                points.Add(new Bend(position,shift,Math.Min(1,1.26*width)));
            }
            points.Add(new Bend(1,0,1));
            bends=points.ToArray();
        }
        public double Guide(double x,double y) {
            if(x<=0 || x>=1) return y;
            int i=1;
            while(x>bends[i].Position) i++;
            var a=bends[i-1]; var b=bends[i];
            double t=(x-a.Position)/(b.Position-a.Position);
            t=t*t*(3-2*t);
            double center=.84-.54*x;
            return center+a.Shift+(b.Shift-a.Shift)*t+(y-center)*(a.Width+(b.Width-a.Width)*t);
        }
    }
}
