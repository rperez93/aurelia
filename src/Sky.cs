using System;
using System.Drawing;

namespace Aurelia {
    // Deterministic, independent motion for each display. No full-frame allocation per tick.
    sealed class Sky {
        public const int Shapes=4, Colors=6;
        readonly Color[] palette=new Color[Colors];
        readonly double offset;
        readonly Random rng;
        readonly Mote[] dust;
        readonly PointLight[] lights;
        PointLight[] current,next;
        long sample=long.MinValue;
        const int SamplesPerSecond=8;
        readonly bool vertical;
        readonly Flow flow;
        readonly double brightness=Look.Haze/100.0;
        readonly double speed=1;
        readonly double unit;
        double preparedAt=double.NaN;
        public readonly Rectangle Desktop;
        struct PointLight {
            public double X,Y,Lum;
        }
        readonly bool bokeh=Look.Bokeh, black=Look.Black;
        const double Tau = Math.PI * 2;
        struct Mote {
            public double X, Y, Speed, Phase, Drift, Orbit, Glow, Size, Depth, Pulse;
            public int Color, Layer;
        }

        // Share generated pixels during initial GPU uploads only. Each display keeps
        // its own Direct2D textures and the last upload releases the staging arrays.
        sealed class Upload {
            public int[] Pixels;
            public int Width,Height,Remaining;
        }
        Upload[] uploads;
        readonly int views;
        // Prepare only CPU data off the UI thread. Direct2D resources stay on the UI thread.
        public void PreparePreview() {
            var pixels=new Upload[1+Shapes*Colors];
            for(int id=0;id<pixels.Length;id++) {
                var item=new Upload {Remaining=1};
                item.Pixels=Generate(id,out item.Width,out item.Height);
                pixels[id]=item;
            }
            uploads=pixels;
        }
        public int[] Texture(int id,out int w,out int h) {
            if(uploads==null) return Generate(id,out w,out h);
            var item=uploads[id];
            if(item==null) {
                item=new Upload {Remaining=views};
                item.Pixels=Generate(id,out item.Width,out item.Height);
                uploads[id]=item;
            }
            w=item.Width;
            h=item.Height;
            if(--item.Remaining==0) {
                uploads[id]=null;
                if(id==uploads.Length-1) uploads=null;
            }
            return item.Pixels;
        }

        // Filterable, premultiplied BGRA textures. The low alpha gives the glow an additive component.
        int[] Generate(int id, out int w, out int h) {
            if(id==0 && black && brightness==0) {w=h=1; return new[]{Color.Black.ToArgb()};}
            if(id==0) {w=448; h=252; return Haze(w,h);}
            int style=(id-1)/Colors;
            Color color=palette[(id-1)%Colors];
            w=h=style==1?128:64;
            int[] data=new int[w*h];
            for(int j=0;j<h;j++) for(int i=0;i<w;i++) {
                double x=(i+.5)*2/w-1,y=(j+.5)*2/h-1,d=x*x+y*y,a;
                if(style==3) {
                    a=Math.Exp(-6.2*(Math.Abs(x)+Math.Abs(y))-90*Math.Min(Math.Abs(x),Math.Abs(y)));
                } else if(style==1) {
                    double r=Math.Sqrt(d);
                    a=.82/(1+Math.Exp(17*(r-.67)))+.11*Math.Exp(-48*(r-.61)*(r-.61));
                } else if(style==2) {
                    a=.48*Math.Exp(-370*d)+.29*Math.Exp(-48*d)+.23*Math.Exp(-5*d);
                } else {
                    a=.76*Math.Exp(-8*d)+.24*Math.Exp(-4*d);
                }
                a*=Math.Min(1,Math.Max(0,(1-d)*6));
                data[j*w+i]=Channel(a*90)<<24|Channel(a*color.R)<<16|Channel(a*color.G)<<8|Channel(a*color.B);
            }
            return data;
        }
        double Rand() {return rng.NextDouble();}
        double Normal() {return Math.Sqrt(-2*Math.Log(1-Rand()))*Math.Cos(Tau*Rand());}
        static double Fog(double x,double y,double sx,double sy) {
            return Math.Exp(-x*x/(sx*sx)-y*y/(sy*sy));
        }
        static int Channel(double v) {return Math.Min(255,Math.Max(0,(int)v));}
        int[] Haze(int w,int h) {
            var backdrop=new int[w*h];
            var tint=palette[0];
            var noiseSource=new Random(7);
            for(int iy=0;iy<h;iy++) for(int ix=0;ix<w;ix++) {
                double x=ix/(double)w, y=iy/(double)h;
                double deep=Fog(x-.57,y-.52,.53,.79);
                double sky=Fog(x-.63,y-.52,.44,.79);
                double dx=x-.128-.145*y, spread=.048+.245*y;
                double beam=Math.Exp(-dx*dx/(spread*spread)-y*2.05);
                double ray=beam*(.69+.24*Math.Cos(dx/spread*3.1)+.07*Math.Cos(dx/spread*8.7));
                double low=Fog(x-.05,y-.95,.32,.33);
                double mist=Fog(x-.31,y-.56,.28,.65);
                double rim=Fog(x-.137,y+.022,.045,.09);
                if(black) {
                    // Keep the local light sources. Outside their falloff there is no sky or noise.
                    double direct=.211*ray+.08*low+.27*rim;
                    double fill=.068*ray+.085*low+.09*rim;
                    double edge=Math.Max(0,Math.Min(1,(direct+fill-.012)*14));
                    double gain=brightness*edge*edge*(3-2*edge)*(bokeh?.52:1);
                    double dither=noiseSource.NextDouble()*gain;
                    backdrop[iy*w+ix]=Color.FromArgb(
                        Channel(gain*(direct*tint.R+fill*178)+dither),
                        Channel(gain*(direct*tint.G+fill*190)+dither),
                        Channel(gain*(direct*tint.B+fill*218)+dither)).ToArgb();
                    continue;
                }
                double light=bokeh ? .026*deep : .211*ray+.065*mist+.08*low+.27*rim;
                double haze=bokeh ? .011*sky : .068*ray+.085*low+.05*mist+.09*rim;
                light*=brightness;
                haze*=brightness;
                double noise=noiseSource.NextDouble()*1.7;
                int r=Channel(1+2*deep+light*tint.R+haze*178+noise);
                int g=Channel(2+sky*(bokeh?17:6)+light*tint.G+haze*190+noise);
                int b=Channel(7+deep*6+sky*(bokeh?29:9)+light*tint.B+haze*218+noise);
                backdrop[iy*w+ix]=Color.FromArgb(r,g,b).ToArgb();
            }
            return backdrop;
        }

        public Sky(int index,Rectangle desktop=default(Rectangle),Size largest=default(Size),
                   System.Collections.Generic.IEnumerable<Rectangle> areas=null,int views=1) {
            Desktop=desktop;
            this.views=views;
            if(views>1) uploads=new Upload[1+Shapes*Colors];
            double density=1;
            if(!desktop.IsEmpty) {
                double across=desktop.Width/(double)largest.Width;
                double down=desktop.Height/(double)largest.Height;
                density=Math.Min(8,across*down);
                vertical=down>across;
                if(areas!=null) flow=new Flow(desktop,areas,vertical);
                speed=1/Math.Max(across,down);
                unit=Math.Min(largest.Height,largest.Width*1.15);
            }
            offset=index*6.42;
            rng=new Random(42007+index*211);
            var tint=Look.Tint;
            for(int i=0;i<Colors-1;i++) {
                double silver=i/(double)(Colors-2);
                palette[i]=Color.FromArgb((int)(tint.R+(208-tint.R)*silver),
                    (int)(tint.G+(224-tint.G)*silver),(int)(tint.B+(255-tint.B)*silver));
            }
            palette[Colors-1]=Color.FromArgb((int)(tint.R*.52),(int)(tint.G*.63+58),(int)(tint.B*.53+95));
            int batch=bokeh?355:1540;
            dust=new Mote[(int)Math.Round(batch*density)];
            lights=new PointLight[dust.Length];
            current=new PointLight[dust.Length];
            next=new PointLight[dust.Length];
            for(int i=0;i<dust.Length;i++) {
                Mote a=new Mote();
                a.X=Rand(); a.Y=Normal();
                a.Phase=Tau*Rand(); a.Orbit=Tau*Rand();
                a.Pulse=.25+Rand()*.71;
                a.Depth=Rand();
                double chance=Rand();
                a.Layer=bokeh?0:(chance<.22?0:chance<.54?1:chance<.94?2:3);
                a.Size=1.55+Math.Pow(Rand(),3)*3.1;
                a.Speed=.003+.006*a.Depth+.002*Rand();
                a.Glow=.12+.73*Math.Pow(Rand(),3);
                a.Drift=.01+.027*Rand();
                if(a.Layer==0) {a.Y=Rand(); a.Speed*=.73; a.Glow*=bokeh?1.05:.59;}
                if(a.Layer==2) {a.Size*=.78; a.Drift*=.65;}
                if(i%batch<(bokeh?86:88)) {
                    a.Layer=4; a.Size=4+Math.Pow(a.Depth,2)*16;
                    a.Glow=(.16+.70*Rand())*Math.Pow(6/a.Size,.93);
                    a.Speed*=1.1; a.Drift*=1.55; a.Y*=1.28;
                }
                if(i%batch<(bokeh?13:5)) {
                    a.Layer=5;
                    a.Size=(bokeh?74:48)+Rand()*(bokeh?141:62);
                    if(black && bokeh) a.Size*=.60;
                    a.Glow=(bokeh?.102:.024)+.035*Rand();
                    a.Y=Rand(); a.Speed*=.83; a.Drift*=1.7;
                }
                double tone=Rand();
                double silver=tone<.24?1:tone<.61?Rand()*.68:0;
                a.Color=a.Layer==5?Colors-1:(int)Math.Round(silver*(Colors-2));
                dust[i]=a;
            }
        }
        // All views use the same positions and brightness at a given tick.
        void Prepare(double seconds) {
            if(seconds==preparedAt) return;
            preparedAt=seconds;
            // The drift is slow. Share two nearby motion samples across all displays
            // and interpolate at the actual presentation time, including after a stall.
            double position=seconds*SamplesPerSecond;
            long tick=(long)Math.Floor(position);
            if(tick!=sample) {
                if(tick==sample+1) {
                    var temp=current;
                    current=next;
                    next=temp;
                } else Sample(current,tick/(double)SamplesPerSecond);
                Sample(next,(tick+1)/(double)SamplesPerSecond);
                sample=tick;
            }
            double f=position-tick;
            for(int i=0;i<lights.Length;i++) {
                var a=current[i]; var b=next[i];
                double dx=b.X-a.X,dy=b.Y-a.Y;
                // Wrapped motes teleport between off-screen margins, never across the picture.
                if(dx<-.5 || dy<-.5) {lights[i]=a;continue;}
                lights[i]=new PointLight {X=a.X+dx*f,Y=a.Y+dy*f,Lum=a.Lum+(b.Lum-a.Lum)*f};
            }
        }
        void Sample(PointLight[] result,double seconds) {
            double t=seconds+offset;
            for(int i=0;i<dust.Length;i++) {
                Mote a=dust[i];
                double u=a.X+t*a.Speed*speed;
                double x=(u-Math.Floor(u))*1.18-.09;
                double y=.84-.54*x+.035*Math.Sin(x*6.1+t*.12-.92)+.034*Math.Sin(x*8.1-t*.095);
                double f=Math.Sin(x*5.2+t*.13+a.Orbit);
                switch(a.Layer) {
                    case 0: y=a.Y*1.22-.12+.054*Math.Sin(a.Phase+t*.096); break;
                    case 1: y+=a.Y*(.09+.023*Math.Sin(x*5-t*.1)); break;
                    case 2: y+=a.Y*.042+.027*Math.Sin(5*x+a.Orbit-t*.088); break;
                    case 3: y+=a.Y*.185; break;
                    case 4: y+=a.Y*(bokeh?.26:.14); break;
                    case 5:
                        x=.50+.405*Math.Sin(a.Phase+t*.042);
                        y=.5+.415*Math.Cos(a.Orbit+t*.044); break;
                }
                y+=a.Drift*(f+.57*Math.Cos(t*.21+a.Phase));
                if(flow!=null && a.Layer>=1 && a.Layer<=4) y=flow.Guide(x,y);
                double lum=(.61+.39*Math.Sin(t*a.Pulse+a.Phase))*a.Glow;
                double spec=Math.Max(0,Math.Cos(t*.59+a.Orbit));
                double square=spec*spec, fourth=square*square, eighth=fourth*fourth;
                double shine=eighth*eighth*square;
                if(a.Layer<4) lum*=1.05+1.31*shine;
                if(a.Layer==5) lum=a.Glow*(.70+.25*Math.Sin(a.Phase+t*.16));
                result[i]=new PointLight { X=vertical?y:x, Y=vertical?x:y, Lum=lum };
            }
        }

        public void Draw(Direct2D canvas,double seconds,Rectangle world) {
            Prepare(seconds);
            double scale=(unit>0?unit:Math.Min(world.Height,world.Width*1.15))/900.0;
            for(int i=0;i<dust.Length;i++) {
                double px=lights[i].X*world.Width+world.X,py=lights[i].Y*world.Height+world.Y;
                double size=dust[i].Size*scale;
                // Cull only when the complete glow is outside this viewport.
                double extent=Math.Max(6,Math.Max(18*scale,size*6));
                if(px < -extent || py < -extent || px>canvas.Size.Width+extent || py>canvas.Size.Height+extent) continue;
                Mote a=dust[i];
                double lum=lights[i].Lum;
                if(a.Layer>=4) {
                    canvas.Light(1,a.Color,px,py,Math.Max(2.2,size),lum);
                    if(a.Layer==4) canvas.Light(0,a.Color,px,py,size*1.9,lum*.45);
                } else {
                    double radius=Math.Sqrt(size*size+3.3);
                    canvas.Light(0,a.Color,px,py,radius,lum*(.62+.38*size/radius));
                    if(lum>.18) canvas.Light(2,a.Color,px,py,Math.Max(6,size*6),lum*.76*Math.Min(1,(lum-.18)*4));
                    if(lum>.88 && a.Size>2.1) canvas.Light(3,a.Color,px,py,scale*18,(lum-.88)*.66);
                }
            }
        }
    }
}
