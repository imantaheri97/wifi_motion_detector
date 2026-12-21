// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Three-dimensional ripples projected onto a shallow viewing plane.
// Light from nearby particles adds up before tone mapping and bloom.
sealed class Waves : IDisposable {
    const int W=1080,H=380,Q=W/4,N=Q*(H/4);
    readonly float[] light=new float[W*H], halo=new float[N],buffer=new float[N];
    readonly int[] pixels=new int[W*H],palette=new int[4096];
    readonly Bitmap frame=new Bitmap(W,H,PixelFormat.Format32bppPArgb);
    const int Steps=360;
    readonly double[] sn=new double[Steps],cs=new double[Steps];
    readonly float[] jitter=new float[65536];
    readonly double[] starts=new double[4], amplitudes=new double[4];
    int next;
    public void Reset(){Array.Clear(amplitudes,0,amplitudes.Length);}
    public void Launch(double time,double strength){
        starts[next]=time;amplitudes[next]=strength;
        next=(next+1)%starts.Length;
    }
    public Waves(){
        var rnd=new Random(7);
        for(int i=0;i<jitter.Length;i++)jitter[i]=(float)(rnd.NextDouble()+rnd.NextDouble()+rnd.NextDouble()-1.5);
        for(int i=0;i<Steps;i++){sn[i]=Math.Sin(i*Math.PI*2/Steps);cs[i]=Math.Cos(i*Math.PI*2/Steps);}
    }
    void Dot(double x,double y,double amount){
        int ix=(int)x, iy=(int)y;
        if(ix<1||ix>=W-2||iy<1||iy>=H-2)return;
        int k=iy*W+ix;
        float u=(float)(x-ix),v=(float)(y-iy),a=(float)amount;
        light[k]+=a*(1-u)*(1-v);light[k+1]+=a*u*(1-v);
        light[k+W]+=a*(1-u)*v;light[k+W+1]+=a*u*v;
        halo[(iy>>2)*Q+(ix>>2)]+=a*.0625f;
    }
    void Blur(int radius){
        float scale=1f/(radius*2+1);
        for(int row=0;row<N;row+=Q){
            float sum=0;
            for(int x=-radius;x<Q;x++){
                if(x+radius<Q)sum+=halo[row+x+radius];
                if(x>radius)sum-=halo[row+x-radius-1];
                if(x>=0)buffer[row+x]=sum*scale;
            }
        }
        for(int x=0;x<Q;x++){
            float sum=0;
            for(int y=-radius;y<H/4;y++){
                if(y+radius<H/4)sum+=buffer[(y+radius)*Q+x];
                if(y>radius)sum-=buffer[(y-radius-1)*Q+x];
                if(y>=0)halo[y*Q+x]=sum*scale;
            }
        }
    }
    static int Tone(double x){return (int)(247*(1-Math.Exp(-x)));}
    public WaveState State {get;set;}
    readonly WaveTint colors=new WaveTint();
    double last;
    void Finish(double heat){
        Blur(2); Blur(4); Blur(3);
        for(int i=0;i<palette.Length;i++){
            double s=i/200.0;
            double r=(1-heat)*(.12*s+.07*s*s)+heat*1.5*s;
            double g=(1-heat)*(.56*s)+heat*(.23*s+.027*s*s);
            double b=(1-heat)*(1.18*s)+heat*(.016*s+.006*s*s);
            double green=colors.green*(1-heat),gold=colors.gold*colors.Brightness;
            double original=Math.Max(0,1-green-colors.gold-colors.silver-colors.red);
            r=r*original+s*(green*(.012+.049*s)+gold*1.32+colors.silver*.29+colors.red*1.55);
            g=g*original+s*(green*1.18+gold*.72+colors.silver*.32+colors.red*.044);
            b=b*original+s*(green*(.36+.052*s)+gold*.063+colors.silver*.36+colors.red*.03);
            palette[i]=unchecked((int)0xff000000)|((8+Tone(r))<<16)|((10+Math.Min(245,Tone(g)))<<8)|(Math.Min(255,18+Tone(b)));
        }
        for(int y=0;y<H;y++){
            int k=y*W;
            int l=(y>>2)*Q;
            float fade=Math.Min(1f,Math.Max(0,Math.Min(y,H-1-y)-32)/48f);
            for(int x=0;x<W;x++,k++){
                float a=light[k]; int j=l+(x>>2),nx=x<W-4?1:0,ny=y<H-4?Q:0;
                float fx=(x&3)*.25f,fy=(y&3)*.25f;
                float h=(halo[j]*(1-fx)+halo[j+nx]*fx)*(1-fy)+(halo[j+ny]*(1-fx)+halo[j+ny+nx]*fx)*fy;
                float local=x>0&&x<W-1&&y>0&&y<H-1?(light[k-1]+light[k+1]+light[k+W]+light[k-W])*.115f:0;
                int ix=(int)((a+local+1.40f*h)*200*fade);
                pixels[k]=palette[ix<0?0:ix>4095?4095:ix];
            }
        }
        var bits=frame.LockBits(new Rectangle(0,0,W,H),ImageLockMode.WriteOnly,frame.PixelFormat);
        try{Marshal.Copy(pixels,0,bits.Scan0,pixels.Length);}finally{frame.UnlockBits(bits);}
    }
    public Bitmap Render(double time,double age,double ripple,double strength){
        colors.Step(State,time-last,time);last=time;
        Array.Clear(light,0,light.Length);Array.Clear(halo,0,halo.Length);
        double heat=age<0?0:Math.Min(1,Math.Max(0,(1.83-age)*1.95))*(1-Math.Exp(-age*26));
        double burst=heat*strength*Math.Exp(-age*3.1);
        double flicker=ripple>=0&&ripple<.62?Math.Sin(ripple*5.067)*Math.Exp(-ripple*3):0;
        double t=time*1.55;
        int ri=0;
        // The broad wave continues to move even when the radio repeats one reading.
        for(int i=0;i<490;i++){
            double x=(i-245)*2.26;
            double drift=32*Math.Sin(.009*x-t*.53)+14*Math.Sin(.017*x+t*.85);
            double fade=Math.Pow(Math.Max(0,1-x*x/290000),1.5);
            for(int j=0;j<42;j++){
                double z=(j-21)*2.3;
                double y=218+drift+z+9*Math.Sin(z*.067+x*.024+t)+7*jitter[ri++&65535];
                Dot(540+x+3*jitter[ri++&65535],y,fade*(.27+.18*cs[(j*5)%Steps]));
            }
        }
        for(int i=0;i<Steps;i++){
            double a=i*Math.PI*2/Steps, u=cs[i],v=sn[i];
            double wobble=6*Math.Sin(3*a+t)+5*Math.Cos(5*a-t*1.3)+3*Math.Sin(11*a+t*2);
            double ridge=12*Math.Sin(3*a+t*.66)+7*Math.Cos(6*a-t)+4*Math.Sin(9*a+t*.5);
            double side=Math.Pow(Math.Abs(u),8);
            double surge=(side*18+ridge*.45+9)*burst;
            double twinkle=.65+.35*Math.Cos(5*a-2*t);
            for(int layer=0;layer<2;layer++){
                double radius=layer==0?111+wobble+8*Math.Sin(t)+flicker*12:
                    190+wobble*1.6+14*Math.Cos(t*.65);
                double x=540+radius*u+6*Math.Cos(t*.6);
                double y=195+radius*v*.30+ridge*(layer==0?1:1.5)-surge;
                double density=layer==0?.71+twinkle*.61:(.27+side*.44)*(1-.9*heat);
                double width=layer==0?6+3*twinkle:13+burst*9;
                int count=layer==0?38:33;
                for(int j=0;j<count;j++){
                    double m=jitter[ri++&65535],n=jitter[ri++&65535];
                    double fuzz=1+Math.Abs(n)*1.2;
                    double rise=(18+burst*32)*j*j/(count*count);
                    Dot(x+m*width*fuzz,y+n*width+rise,density*(.45+twinkle)*(.82+.35*m));
                }
            }
        }
        // Keep the jitter indices of the stationary rings independent of
        // the number of travelling fronts, even when two events overlap.
        for(int slot=0;slot<starts.Length;slot++){
            double elapsed=time-starts[slot], power=amplitudes[slot];
            if(power<=0 || elapsed<0 || elapsed>=1.92)continue;
            double q=elapsed/1.92, path=q*(1.16-.16*q);
            double envelope=power*Math.Min(1,elapsed*7)*Math.Min(1,(1.92-elapsed)*.9);
            double rise=Math.Min(1,elapsed*2.6)*Math.Min(1,(1.92-elapsed)*.82);
            ri=slot*12403;
            for(int i=0;i<Steps;i++){
                double a=i*Math.PI*2/Steps,u=cs[i],v=sn[i];
                double curl=13*Math.Sin(3*a+t*.71)+8*Math.Cos(5*a-t)+4*Math.Sin(9*a+t);
                double side=u*u*u*u;
                double radius=110+path*(374+58*power)+curl;
                double x=540+radius*u;
                double y=191+radius*v*(.30-path*.12)-curl-rise*power*(15+42*side+curl*.7);
                for(int j=0;j<52;j++){
                    double m=jitter[ri++&65535],n=jitter[ri++&65535],skirt=j/52.0;
                    double offset=m*(11+24*path+skirt*42);
                    Dot(x+u*offset+4*n,y+n*(11+path*19)+v*offset*.24+skirt*skirt*(25+rise*45),
                        envelope*(.40+.44*side)*(1-.55*skirt));
                }
            }
        }
        Finish(heat);return frame;
    }
    // The points already have subpixel weights and a blur at native resolution.
    // Avoid the slow GDI+ bilinear enlargement path on large displays.
    public static void Draw(Graphics g,Bitmap image,float x,float y,float width,float height){
        if(width<=image.Width){
            g.DrawImage(image,x,y,width,height);return;
        }
        var saved=g.Save();
        try{
            g.InterpolationMode=InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.CompositingMode=CompositingMode.SourceCopy;
            g.DrawImage(image,x,y,width,height);
        }finally{g.Restore(saved);}
    }
    public void Dispose(){frame.Dispose();}
}

