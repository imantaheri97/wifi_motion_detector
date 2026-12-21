// SPDX-License-Identifier: MIT
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

// A dedicated WGL surface. Only the rendering thread owns its context.
sealed class Aurora : Control {
    const string GL="opengl32.dll";
    [StructLayout(LayoutKind.Sequential)]
    struct Format {
        public ushort size,version;
        public uint flags;
        public byte type,bits,red,rs,green,gs,blue,bs,alpha,ash,accum,ar,ag,ab,aa,depth,stencil,aux,layer,res;
        public uint mask,visible,damage;
    }
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr w);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr w, IntPtr dc);
    [DllImport("gdi32")] static extern int ChoosePixelFormat(IntPtr dc,ref Format f);
    [DllImport("gdi32")] static extern bool SetPixelFormat(IntPtr dc,int n,ref Format f);
    [DllImport("gdi32")] static extern bool SwapBuffers(IntPtr dc);
    [DllImport(GL)] static extern IntPtr wglCreateContext(IntPtr dc);
    [DllImport(GL)] static extern bool wglDeleteContext(IntPtr rc);
    [DllImport(GL)] static extern bool wglMakeCurrent(IntPtr dc,IntPtr rc);
    [DllImport(GL,CharSet=CharSet.Ansi,ExactSpelling=true)] static extern IntPtr wglGetProcAddress(string name);
    [DllImport(GL)] static extern void glEnable(int x);
    [DllImport(GL)] static extern void glDisable(int x);
    [DllImport(GL)] static extern void glBlendFunc(int a,int b);
    [DllImport(GL)] static extern void glDrawArrays(int mode,int first,int count);
    [DllImport(GL)] static extern void glViewport(int x,int y,int w,int h);
    [DllImport(GL)] static extern void glClear(int mask);
    [DllImport(GL)] static extern void glGenTextures(int n,out int id);
    [DllImport(GL)] static extern void glBindTexture(int kind,int id);
    [DllImport(GL)] static extern void glTexParameteri(int kind,int param,int value);
    [DllImport(GL)] static extern void glTexImage2D(int target,int level,int format,int w,int h,int border,int colors,int type,IntPtr data);
    [DllImport(GL)] static extern void glReadPixels(int x,int y,int w,int h,int colors,int type,IntPtr data);
    [DllImport(GL)] static extern IntPtr glGetString(int which);
    delegate int CreateShader(int kind);
    delegate int CreateProgram();
    delegate void ShaderSource(int id,int count,ref IntPtr src,IntPtr length);
    delegate void Single(int id);
    delegate void Pair(int id,int value);
    delegate void Gen(int n,out int id);
    delegate void Attach(int kind,int attachment,int target,int texture,int level);
    delegate int Status(int target);
    delegate void Get(int id,int name,out int value);
    delegate void Log(int id,int size,out int length,System.Text.StringBuilder s);
    delegate void Set4(int location,float x,float y,float z,float w);
    delegate int UniformLocation(int id,string name);
    delegate bool Interval(int n);
    static T Fn<T>(string name) where T:class {
        IntPtr p=wglGetProcAddress(name);
        if(p==new IntPtr(-1) || (p.ToInt64()>=0 && p.ToInt64()<4))throw new Exception("Missing "+name);
        return (T)(object)Marshal.GetDelegateForFunctionPointer(p,typeof(T));
    }
    static string Read(string file){
        using(var sr=new StreamReader(typeof(Aurora).Assembly.GetManifestResourceStream(file)))return sr.ReadToEnd();
    }
    static void Check(int id,bool linked){
        string kind=linked?"Program":"Shader";
        int ok;
        Fn<Get>("glGet"+kind+"iv")(id,linked?0x8B82:0x8B81,out ok);
        if(ok!=0)return;
        var sb=new System.Text.StringBuilder(4096);
        Fn<Log>("glGet"+kind+"InfoLog")(id,4096,out ok,sb);
        throw new Exception(sb.ToString());
    }
    static int Program(string vertex,string fragment){
        int id=Fn<CreateProgram>("glCreateProgram")();
        for(int i=0;i<2;i++){
            int shader=Fn<CreateShader>("glCreateShader")(i==0?0x8B31:0x8B30);
            IntPtr txt=Marshal.StringToHGlobalAnsi(Read(i==0?vertex:fragment));
            try{Fn<ShaderSource>("glShaderSource")(shader,1,ref txt,IntPtr.Zero);}
            finally{Marshal.FreeHGlobal(txt);}
            Fn<Single>("glCompileShader")(shader);Check(shader,false);
            Fn<Pair>("glAttachShader")(id,shader);
            Fn<Single>("glDeleteShader")(shader);
        }
        Fn<Single>("glLinkProgram")(id);Check(id,true);return id;
    }
    readonly Stopwatch clock;
    volatile int width,height;
    volatile bool stop;
    public volatile bool paused;
    public volatile bool failed;
    public volatile string message;
    public volatile float impact=-20,ripple=-20,force;
    public volatile int fps;
#if MOVIE
    public System.IO.Stream output;
    public volatile bool complete;
    public int[] stills;
    int frame;
    byte[] rgb;
#endif
    public volatile float p95;
    public volatile bool running;
    public bool diagnostic;
    Thread worker;
    public Aurora(Stopwatch watch){
        clock=watch;
        SetStyle(ControlStyles.Opaque|ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint,true);
        TabStop=false;
    }
    protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ClassStyle|=32;return p;}}
    protected override void OnPaint(PaintEventArgs e){}
    protected override void OnResize(EventArgs e){base.OnResize(e);width=Width;height=Height;}
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);width=Width;height=Height;
        var window=Handle;
        stop=false;
        worker=new Thread(()=>Run(window)){IsBackground=true,Name="Astra OpenGL"};
        worker.Start();
    }
    protected override void OnHandleDestroyed(EventArgs e){
        stop=true;
        if(worker!=null)worker.Join();
        base.OnHandleDestroyed(e);
    }
    void Run(IntPtr window){
        var dc=GetDC(window);IntPtr rc=IntPtr.Zero;
        try {
            var format=new Format{size=(ushort)Marshal.SizeOf(typeof(Format)),version=1,flags=0x25,bits=32,alpha=8};
            int pf=ChoosePixelFormat(dc,ref format);
            if(pf==0||!SetPixelFormat(dc,pf,ref format))throw new Exception("Pixel format");
            rc=wglCreateContext(dc);
            if(rc==IntPtr.Zero||!wglMakeCurrent(dc,rc))throw new Exception("OpenGL context");
            RenderLoop(dc);
        }catch(Exception ex){message=ex.ToString();failed=true;}
        finally{
            running=false;wglMakeCurrent(IntPtr.Zero,IntPtr.Zero);
            if(rc!=IntPtr.Zero)wglDeleteContext(rc);
            ReleaseDC(window,dc);
        }
    }
    public volatile string renderer;
    public volatile WaveState state;
    void RenderLoop(IntPtr dc){
        renderer=Marshal.PtrToStringAnsi(glGetString(0x1F01));
        int field=Program("flow.vert","point.frag"),resolve=Program("screen.vert","light.frag");
        var bind=Fn<Pair>("glBindFramebuffer");
        var use=Fn<Single>("glUseProgram");
        var mip=Fn<Single>("glGenerateMipmap");
        var uniform=Fn<Set4>("glUniform4f");
        var loc=Fn<UniformLocation>("glGetUniformLocation");
        int scene=loc(field,"scene"),paramsId=loc(field,"dynamics"),tone=loc(resolve,"tone");
        int tintId=loc(field,"tint");
        var colors=new WaveTint();
        // Some otherwise compatible drivers omit the swap-control extension.
        var swap=wglGetProcAddress("wglSwapIntervalEXT");
        bool synced=swap!=new IntPtr(-1) && (swap.ToInt64()<0 || swap.ToInt64()>3)
            && Fn<Interval>("wglSwapIntervalEXT")(1);
        int fbo,texture;
        Fn<Gen>("glGenFramebuffers")(1,out fbo);
        glGenTextures(1,out texture);
        const int F=0x8D40,T=0xDE1;
        glBindTexture(T,texture);
        glTexParameteri(T,0x2801,0x2703);glTexParameteri(T,0x2800,0x2601);
        glTexParameteri(T,0x2802,0x812F);glTexParameteri(T,0x2803,0x812F);
        glTexParameteri(T,0x813D,6);
        glEnable(0x8861);glEnable(0x8642);glBlendFunc(1,1);
        int w=0,h=0,count=0;
        double last=clock.Elapsed.TotalSeconds;
        double[] samples=new double[512];
        // A later reading must not erase a wave that's still travelling.
        // The detector spaces events at least six samples apart.
        const int slots=4;
        float[] starts=new float[slots],powers=new float[slots];
        float previous=-20,heat=0,kick=0,pulse=0;
        double phase=0;
        int next=0;
        while(!stop){
            if(paused||width<=1||height<=1){Thread.Sleep(30);last=clock.Elapsed.TotalSeconds;count=0;continue;}
            if(w!=width||h!=height){
                w=width;h=height;count=0;
                glViewport(0,0,w,h);
                glBindTexture(T,texture);
                glTexImage2D(T,0,0x881A,w,h,0,0x1908,0x1406,IntPtr.Zero);
                bind(F,fbo);Fn<Attach>("glFramebufferTexture2D")(F,0x8CE0,T,texture,0);
                if(Fn<Status>("glCheckFramebufferStatus")(F)!=0x8CD5)throw new Exception("HDR framebuffer");
            }
            double now=clock.Elapsed.TotalSeconds;
            float dt=(float)Math.Min(.04,now-last);
            if(count<samples.Length)samples[count++]=(now-last)*1000;
            last=now;
            float seconds=(float)now,hit=impact,small=seconds-ripple;
            #if MOVIE
            dt=1f/60;
            seconds=frame*dt;
            state=seconds<1?WaveState.Normal:seconds<2.35?WaveState.Exit:
                seconds<4.85?WaveState.Armed:seconds<6.3?WaveState.Alarm:
                seconds<7.05?WaveState.Armed:WaveState.Offline;
            hit=seconds>=4.85f?4.85f:seconds>=3.75f?3.75f:-20;
            small=seconds-hit;force=seconds>=4.85f?1.28f:.84f;
#endif
            if(previous!=hit){
                previous=hit;
                if(hit<0)Array.Clear(powers,0,slots);
                else {
                    starts[next]=hit;powers[next]=force;next=(next+1)%slots;
                }
            }
            float age=Math.Max(0,seconds-hit);
            float goal=Math.Max(0,Math.Min(1,(1.54f-age)*1.46f));
            heat+=(goal-heat)*(1-(float)Math.Exp(-dt*26));
            kick+=((float)(force*Math.Exp(-age*3.1))-kick)*(1-(float)Math.Exp(-dt*19));
            float swell=small>=0 && small<.62f?(float)(Math.Sin(small*5.067)*Math.Exp(-small*3)):0;
            pulse+=(swell-pulse)*(1-(float)Math.Exp(-dt*18));
            phase+=dt*(1+.72f*kick);
            colors.Step(state,dt,phase);
#if MOVIE
            if(stills!=null && Array.IndexOf(stills,frame)<0){
                if(++frame>stills.Max()){complete=true;return;}
                continue;
            }
#endif
            float time=(float)phase;
            bind(F,fbo);glBindTexture(T,0);glClear(0x4000);glEnable(0x0BE2);
            use(field);
            uniform(tintId,colors.green,colors.gold,colors.silver,colors.red);
            uniform(scene,w,h,time,heat);
            uniform(paramsId,age,kick,pulse,0);
            glDrawArrays(0,0,178000);
            for(int i=0;i<slots;i++){
                float travel=seconds-starts[i];
                if(powers[i]<=0 || travel<0 || travel>=1.92f)continue;
                uniform(paramsId,travel,kick,pulse,powers[i]);
                glDrawArrays(0,178000,84000);
            }
            bind(F,0);glDisable(0x0BE2);
            glBindTexture(T,texture);mip(T);
            use(resolve);uniform(tone,w,h,time,kick);glDrawArrays(4,0,3);
#if MOVIE
            if(stills!=null)Save("still-"+frame+".png",w,h);
            else{
                if(rgb==null)rgb=new byte[w*h*4];
                var handle=GCHandle.Alloc(rgb,GCHandleType.Pinned);
                try{glReadPixels(0,0,w,h,0x80E1,0x1401,handle.AddrOfPinnedObject());}
                finally{handle.Free();}
                output.Write(rgb,0,rgb.Length);
            }
            if(++frame>=480){complete=true;return;}
#endif
            if(diagnostic&&capture!=null){
                string path=capture;Save(path,w,h);capture=null;
            }
            if(!SwapBuffers(dc))throw new Exception("SwapBuffers");
            running=true;
            if(count>=samples.Length||count>=120){
                Array.Sort(samples,0,count);
                fps=(int)Math.Round(1000/samples.Take(count).Average());
                p95=(float)samples[(int)(count*.95)];
                count=0;
            }
            if(!synced){
                int wait=(int)(1000*(1.0/60-(clock.Elapsed.TotalSeconds-now)));
                if(wait>0)Thread.Sleep(wait);
            }else if(dt<.002)Thread.Sleep(2);
        }
    }
    public volatile string capture;
    static void Save(string path,int w,int h){
        using(var bmp=new Bitmap(w,h,PixelFormat.Format32bppRgb)){
            var bits=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
            glReadPixels(0,0,w,h,0x80E1,0x1401,bits.Scan0);
            bmp.UnlockBits(bits);bmp.RotateFlip(RotateFlipType.RotateNoneFlipY);bmp.Save(path,ImageFormat.Png);
        }
    }
}

