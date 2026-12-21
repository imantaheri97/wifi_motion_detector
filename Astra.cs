// SPDX-License-Identifier: MIT
using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;
[assembly: System.Reflection.AssemblyCopyright("Copyright (c) 2026 Astra Wi-Fi Motion contributors | MIT License")]
[assembly: System.Reflection.AssemblyTitle("Astra Wi-Fi Motion")]
[assembly: System.Reflection.AssemblyProduct("Astra Wi-Fi Motion")]
[assembly: System.Reflection.AssemblyVersion("1.2.1.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.1.0")]

class Radio {
    [DllImport("wlanapi.dll")] static extern int WlanOpenHandle(int ver, IntPtr reserved,out int negotiated,out IntPtr handle);
    [DllImport("wlanapi.dll")] static extern int WlanEnumInterfaces(IntPtr handle,IntPtr reserved,out IntPtr list);
    [DllImport("wlanapi.dll")] static extern int WlanQueryInterface(IntPtr handle,ref Guid guid,int op,IntPtr reserved,out int size,out IntPtr data, IntPtr type);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr data);
    [DllImport("wlanapi.dll")] static extern int WlanCloseHandle(IntPtr handle,IntPtr reserved);
    static readonly IntPtr Z=IntPtr.Zero;
    static void Check(int rc) { if(rc!=0) throw new System.ComponentModel.Win32Exception(rc); }
    public static int Read(out string source){
        source="RSSI";
        IntPtr h,list,data;
        int ver,size;
        Check(WlanOpenHandle(2,Z,out ver,out h));
        try {
            Check(WlanEnumInterfaces(h,Z,out list));
            try {
                // WLAN_INTERFACE_INFO contains GUID, WCHAR[256] and WLAN_INTERFACE_STATE.
                int count=Marshal.ReadInt32(list);
                if(count==0) throw new Exception("کارت وای‌فای پیدا نشد");
                for(int i=0;i<count;i++){
                    IntPtr p=IntPtr.Add(list,8+i*532);
                    if(Marshal.ReadInt32(p,528)!=1) continue;
                    Guid id=(Guid)Marshal.PtrToStructure(p,typeof(Guid));
                    // Windows 11 WLAN_REALTIME_CONNECTION_QUALITY: 24-byte header,
                    // then the first link's RSSI at offset 12 in LINK_INFO.
                    const int realtimeQuality=19;
                    if(WlanQueryInterface(h,ref id,realtimeQuality,Z,out size,out data,Z)==0){
                        try {
                            if(size>=40 && Marshal.ReadInt32(data,20)>0){
                                int signal=Marshal.ReadInt32(data,36);
                                if(signal<0 && signal>=-110){
                                    source="Real-time RSSI";
                                    return signal;
                                }
                            }
                        } finally { WlanFreeMemory(data); }
                    }
                    const int wlan_intf_opcode_rssi=0x10000102;
                    Check(WlanQueryInterface(h,ref id,wlan_intf_opcode_rssi,Z,out size,out data,Z));
                    try {
                        if(size<4) throw new Exception("داده ناقص است");
                        int value=Marshal.ReadInt32(data);
                        if(value>=0 || value< -110) throw new Exception("قدرت سیگنال معتبر نیست");
                        return value;
                    } finally {WlanFreeMemory(data);}
                }
                return 0;
            } finally {WlanFreeMemory(list);}
        } finally {WlanCloseHandle(h,Z);}
    }
}

class Detector {
    public const int Hz=10,BaseCount=8*Hz;
    public readonly List<int> values=new List<int>();
    public readonly List<int> markers=new List<int>();
    int noisySteps;
    public int eventSize;
    public int level=2, events, remaining=BaseCount, still, total, delta;
    public string lastEvent="—";
    int last=-999, candidate, quiet;
    public int Limit { get{return Math.Max(1,3-level)+(noisySteps*8>=BaseCount?1:0);} }
    public bool active {get{return total-last<20;}}
    public void Add(int x){
        delta=values.Count==0?0:x-values.Last();
        total++;
        int prior=still;
        still=delta==0?still+1:0;
        values.Add(x);
        if(values.Count>60*Hz)values.RemoveAt(0);
        markers.RemoveAll(m=>total-m>=60*Hz);
        if(remaining>0){
            if(delta!=0)noisySteps++;
            remaining--;return;
        }
        // A single small change must persist for a second reading. Larger steps
        // register on arrival. Baseline chatter raises the threshold.
        int step=Math.Abs(delta);
        bool trigger=step>=Math.Max(2,Limit);
        if(step==0 && candidate!=0 && still==1 && quiet>=4)trigger=true;
        if(step!=0){candidate=step==1 && Limit==1?delta:0;quiet=prior;}
        if(!trigger || total-last<6)return;
        eventSize=Math.Max(1,step);markers.Add(total); events++; last=total;
        lastEvent=DateTime.Now.ToString("HH:mm:ss");
    }
}
partial class Astra:Form {
    static System.Drawing.Text.PrivateFontCollection fonts=new System.Drawing.Text.PrivateFontCollection();
    static System.Reflection.Assembly assembly=typeof(Astra).Assembly;
    static Image logo;
    static void Assets(){
        foreach(string name in new[]{"Regular","Bold"}){
            using(var stream=assembly.GetManifestResourceStream("Vazirmatn-"+name+".ttf"))
            using(var reader=new System.IO.BinaryReader(stream)){
                var bytes=reader.ReadBytes((int)stream.Length);
                var address=Marshal.AllocHGlobal(bytes.Length);
                Marshal.Copy(bytes,0,address,bytes.Length);
                fonts.AddMemoryFont(address,bytes.Length);
            }
        }
        logo=Image.FromStream(assembly.GetManifestResourceStream("Astra.png"));
    }
    Aurora surface;
    bool measuring,softwareOnly;
    int step;
    long stage;
    string report;
    void LayoutField(){
        if(surface==null)return;
        float scale=ScaleUI;
        int top=full&&!measuring&&(guard.Enabled||demo||d.values.Count==0||d.remaining>0)?64:0;
        surface.Bounds=full?new Rectangle(0,top,ClientSize.Width,Math.Max(1,ClientSize.Height-top)):new Rectangle((int)(ClientSize.Width*.5-500*scale),(int)(ClientSize.Height*.5-277*scale),Math.Max(1,(int)(1000*scale)),Math.Max(1,(int)(286*scale)));
    }
    void Animate(){
        if(!measuring)Poll();
        if(surface==null)return;
        surface.paused=WindowState==FormWindowState.Minimized;
        if(surface.failed){
            if(measuring){System.IO.File.WriteAllText("gpu-test.txt",surface.message);Close();return;}
            Controls.Remove(surface);surface.Dispose();surface=null;
            timer.Interval=16;Invalidate();return;
        }
        if(measuring){Measure();if(IsDisposed)return;}
        if(full && !measuring){
            LayoutField();
            if(surface.Top>0)Invalidate(new Rectangle(0,0,ClientSize.Width,64));
        }
        if(!full&&!surface.paused)Invalidate();
    }
    void Measure(){
        if(!surface.running||clock.ElapsedMilliseconds<stage)return;
        if(step==0){
            report=surface.renderer+Environment.NewLine;
            surface.capture="gpu-blue.png";
            stage=clock.ElapsedMilliseconds+600;
        }else if(step==1){
            TestPulse(1.1f);stage=clock.ElapsedMilliseconds+520;
        }else if(step==2){
            surface.capture="gpu-fire.png";stage=clock.ElapsedMilliseconds+280;
        }else if(step==3){
            TestPulse(.95f);stage=clock.ElapsedMilliseconds+700;
        }else if(step==4){
            TestPulse(1.35f);stage=clock.ElapsedMilliseconds+750;
        }else if(step==5){
            report+="Window: "+surface.fps+" fps p95 "+surface.p95+" ms"+Environment.NewLine;
            Toggle();stage=clock.ElapsedMilliseconds+600;
        }else if(step==6 || step==7 || step==8){
            TestPulse(step==7?.95f:1.35f);stage=clock.ElapsedMilliseconds+710;
        }else{
            report+="Full: "+surface.fps+" fps p95 "+surface.p95+" ms"+Environment.NewLine;
            System.IO.File.WriteAllText("gpu-test.txt",report);Toggle();Close();return;
        }
        step++;
    }
    void TestPulse(float weight){
        surface.force=weight;surface.ripple=surface.impact=(float)clock.Elapsed.TotalSeconds;
    }
    readonly Waves waves=new Waves();
    double rippleStart=-20,eventStart=-20,strength;
    static string Fa(object input){
        return new string(input.ToString().Select(c=>c>='0'&&c<='9'?(char)('۰'+c-'0'):c=='-'?'−':c).ToArray());
    }
    void AcceptSignal(int x){
        int before=d.events;
        d.Add(x);
        if(!demo && !measuring){
            lastReading=Now;
            GuardTick();
            if(d.events>before && (d.delta!=0 || Now-guard.Deadline>.20))
                guard.Motion(Now,x,d.eventSize,settings);
        }
        if(d.delta!=0){
            rippleStart=clock.Elapsed.TotalSeconds;
            if(surface!=null)surface.ripple=(float)rippleStart;
        }
        if(d.events>before){
            eventStart=clock.Elapsed.TotalSeconds;
            strength=Math.Min(1.35,.62+Math.Abs(d.delta)*.14);
            waves.Launch(eventStart,strength);
            if(surface!=null){surface.force=(float)strength;surface.impact=(float)eventStart;}
        }
    }
    int hover=-1;
    float ScaleUI {get{return Math.Min(ClientSize.Width/1000f,ClientSize.Height/700f);}}

    Detector d=new Detector();
    bool demo,busy,full;
    Rectangle oldBounds; FormWindowState oldState;
    int tick,epoch;
    string error="در حال بررسی اتصال";
    Stopwatch clock=Stopwatch.StartNew();
    long due;
    Timer timer=new Timer{Interval=33};
    Color gold=Color.FromArgb(255,181,82), muted=Color.FromArgb(164,173,194);
    static int Sample(int n){
        int k=n%60;
        return -52+(n>=Detector.BaseCount && k>=21 && k<36?-5:0);
    }
    void Reset(){
        epoch++; tick=0; due=0; rippleStart=eventStart=-10;strength=0;
        d=new Detector{level=d.level};waves.Reset();
        if(surface!=null)surface.impact=surface.ripple=-20;
        error="در حال بررسی اتصال";
        // Demo data has a known baseline. Do not make the user wait through
        // the live radio's calibration when previewing the animation.
        if(demo){
            for(int i=0;i<Detector.BaseCount;i++)d.Add(-52);
            tick=((Detector.BaseCount+59)/60)*60;
        }
    }
    async void Poll(){
        if(busy || clock.ElapsedMilliseconds<due)return;
        busy=true;
        int stamp=epoch;
        due=Math.Max(due+100,clock.ElapsedMilliseconds+65);
        try {
            string kind="Demo";
            int x=demo?Sample(tick++):await Task.Run(()=>Radio.Read(out kind));
            if(stamp!=epoch || IsDisposed || Disposing)return;
            if(x==0) throw new Exception("وای‌فای را روشن کن و به مودم وصل شو");

            AcceptSignal(x);
        }catch(Exception ex){
            if(stamp!=epoch || IsDisposed || Disposing)return;
            if(d.values.Count>0)Reset();
            var e=ex as System.ComponentModel.Win32Exception;
            error=ex is DllNotFoundException || ex is EntryPointNotFoundException
                ?"سرویس وای‌فای ویندوز در دسترس نیست"
                :e==null?ex.Message:e.NativeErrorCode==5?"مجوز مکان ویندوز را برای برنامه‌های دسکتاپ بررسی کن":
                e.NativeErrorCode==1062?"سرویس وای‌فای ویندوز متوقف است":"خطای وای‌فای ویندوز  "+e.NativeErrorCode;
            due=clock.ElapsedMilliseconds+2000;
        }finally {busy=false;}
    }
    public Astra(){
        Text="آسترا   |   پایش حرکت با وای‌فای";
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        RightToLeft=RightToLeft.Yes;
        ClientSize=new Size(1000,700); MinimumSize=new Size(790,600);
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(8,10,18);
        DoubleBuffered=true; ResizeRedraw=true;
        timer.Tick+=(s,e)=>{
            GuardTick();
            var state=guard.Wave(Now,Connected||demo||measuring);
            waves.State=state;
            if(surface!=null)surface.state=state;
            if(surface==null){Poll();if(WindowState!=FormWindowState.Minimized)Invalidate();}
            else Animate();
        };
        Resize+=(s,e)=>{LayoutField();TrayState();};
        Shown+=(s,e)=>{
            if(!measuring)InitGuard();
            if(softwareOnly){timer.Interval=16;timer.Start();return;}
            surface=new Aurora(clock){diagnostic=measuring};
            surface.Click+=(a,b)=>{if(full)Toggle();};
            LayoutField();Controls.Add(surface);timer.Start();
        };
        FormClosing+=(s,e)=>{
            if(guard.Enabled && e.CloseReason==CloseReason.UserClosing)
                e.Cancel=MessageBox.Show("با خروج از آسترا پایش نگهبان متوقف می‌شود. خارج می‌شوید؟","نگهبان",
                    MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2,
                    MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading)!=DialogResult.Yes;
        };
        FormClosed+=(s,e)=>{StopGuard();timer.Dispose();waves.Dispose();};
        KeyPreview=true;
        KeyDown+=(s,e)=>{
            if(e.KeyCode==Keys.F11 || (full&&e.KeyCode==Keys.Escape))Toggle();
        };
    }
    void Toggle(){
        if(!full){
            oldState=WindowState;oldBounds=oldState==FormWindowState.Normal?Bounds:RestoreBounds;
            Rectangle area=Screen.FromControl(this).Bounds;
            WindowState=FormWindowState.Normal;
            FormBorderStyle=FormBorderStyle.None;Bounds=area;
        }else{
            FormBorderStyle=FormBorderStyle.Sizable;Bounds=oldBounds;WindowState=oldState;
        }
        full=!full;LayoutField();hover=-1;Invalidate();
    }
    int Hit(Point p){
        if(full)return 4;
        float x=(p.X-ClientSize.Width/2f)/ScaleUI+500,y=(p.Y-ClientSize.Height/2f)/ScaleUI+350;
        if(y>=18 && y<=68 && x>=36 && x<=214)return 4;
        if(y>=18 && y<=68 && x>=226 && x<=462)return 5;
        if(y>=620 && y<=674)
            for(int i=0;i<4;i++)if(x>=40+i*232&&x<260+i*232)return i;
        return -1;
    }
    protected override void OnMouseMove(MouseEventArgs e){hover=Hit(e.Location);Cursor=hover>=0?Cursors.Hand:Cursors.Default;}
    protected override void OnMouseClick(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left)return;
        switch(Hit(e.Location)){
            case 5: ShowGuard();break;
            case 0:
                if(guard.Enabled){ShowGuard();break;}
                demo=!demo;Reset();break;
            case 1:
                try{Process.Start("ms-settings:network-wifi");}
                catch(System.ComponentModel.Win32Exception){
                    MessageBox.Show(this,"تنظیمات وای‌فای را از منوی ویندوز باز کنید.","آسترا",
                        MessageBoxButtons.OK,MessageBoxIcon.Information,MessageBoxDefaultButton.Button1,
                        MessageBoxOptions.RightAlign|MessageBoxOptions.RtlReading);
                }
                break;
            case 2: Reset();break;
            case 3: d.level=(d.level+1)%3;break;
            case 4: Toggle();break;
        }
    }
    static void Label(Graphics g,string str,float x,float y,float size,Color c,bool bold=false){
        using(var f=new Font(fonts.Families[0],size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(c))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
            g.DrawString(Fa(str),f,b,new PointF(x,y),fmt);
    }
    static void Rtl(Graphics g,string text,float right,float y,float size,Color color,bool bold=false){
        using(var f=new Font(fonts.Families[0],size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))
        using(var fmt=new StringFormat(StringFormatFlags.DirectionRightToLeft|StringFormatFlags.NoWrap){Alignment=StringAlignment.Near,LineAlignment=StringAlignment.Center})
            {
                if(!text.Any(c=>c>=0x600 && c<=0x6ff)){
                    fmt.FormatFlags=StringFormatFlags.NoWrap;
                    fmt.Alignment=StringAlignment.Far;
                }
                g.DrawString(Fa(text),f,b,new PointF(right,y),fmt);
            }
    }
    static void Panel(Graphics g,int x,int y,int w,int h,Color c){
        using(var a=new GraphicsPath())
        using(var b=new SolidBrush(c)){
            a.AddArc(x,y,24,24,180,90);a.AddArc(x+w-24,y,24,24,270,90);
            a.AddArc(x+w-24,y+h-24,24,24,0,90);a.AddArc(x,y+h-24,24,24,90,90);
            a.CloseFigure();g.FillPath(b,a);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;
        if(ClientSize.Width==0||ClientSize.Height==0)return;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        bool has=d.values.Count>0;
        double now=clock.Elapsed.TotalSeconds;
        bool hot=has && now-eventStart<2;
        var white=Color.FromArgb(244,247,255);
        var blue=Color.FromArgb(119,203,255);
        var mint=Color.FromArgb(95,224,180);
        var card=Color.FromArgb(22,27,41);
        var line=Color.FromArgb(42,49,66);
        var frame=surface==null?waves.Render(now,now-eventStart,now-rippleStart,strength):null;
        if(full){
            float w=Math.Min(ClientSize.Width*1.14f,ClientSize.Height*2.3f),h=w*380/1080;
            if(frame!=null)Waves.Draw(g,frame,(ClientSize.Width-w)/2,(ClientSize.Height-h)/2,w,h);
            if(guard.Enabled)Rtl(g,guard.State(now),ClientSize.Width-32,35,18,guard.Watching?mint:gold,true);
            else if(!measuring&&(demo||!has||d.remaining>0))Rtl(g,demo?"نمایش آزمایشی":has?"در حال تنظیم محیط":error,ClientSize.Width-32,35,18,muted);
            return;
        }
        if(frame!=null)Waves.Draw(g,frame,(ClientSize.Width-1000*ScaleUI)/2,ClientSize.Height*.5f-292*ScaleUI,1000*ScaleUI,352*ScaleUI);
        g.TranslateTransform((ClientSize.Width-1000*ScaleUI)/2,(ClientSize.Height-700*ScaleUI)/2);
        g.ScaleTransform(ScaleUI,ScaleUI);
        g.DrawImage(logo,913,19,48,48);
        Rtl(g,"آسترا",901,42,25,white,true);
        using(var pen=new Pen(line))g.DrawLine(pen,812,29,812,55);
        using(var dot=new SolidBrush(demo?gold:has?mint:muted))g.FillEllipse(dot,785,38,9,9);
        Rtl(g,demo?"نمایش آزمایشی":has?"پایش زنده":"بدون اتصال",775,42,16,demo?gold:has?mint:muted,true);
        Panel(g,226,21,236,43,hover==5?line:guard.Enabled?Color.FromArgb(24,57,58):card);
        var accent=guard.Enabled&&!guard.Watching?gold:mint;
        using(var shield=new Pen(accent,2)){
            g.DrawPolygon(shield,new Point[]{new Point(437,31),new Point(447,35),new Point(445,47),new Point(437,54),new Point(429,47),new Point(427,35)});
            g.DrawLines(shield,new Point[]{new Point(433,42),new Point(436,45),new Point(441,39)});
        }
        Label(g,guard.Enabled?guard.State(now):"نگهبان",326,43,16,accent,true);
        Panel(g,40,21,172,43,hover==4?line:card);
        Rtl(g,"نمای تمام‌صفحه",195,42,16,white,true);
        using(var pen=new Pen(blue,1.8f)){
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                int x=64+8*i,y=42+8*j;
                g.DrawLines(pen,new[]{new Point(x-6*i,y),new Point(x,y),new Point(x,y-6*j)});
            }
        }
        string title=!has?"اتصال برقرار نیست":d.remaining>0?"در حال تنظیم محیط":hot?"حرکت احتمالی":d.still>=100?"سیگنال ثابت است":"در حال پایش";
        string desc=!has?error:d.remaining>0?"محیط را آرام نگه دار  ·  "+Math.Ceiling(d.remaining/10.0)+" ثانیه مانده":demo?"این تصویر با داده‌های ساختگی ساخته شده است":hot?"ممکن است حرکت باعث تغییر سیگنال شده باشد":d.still>=100?"کارت وای‌فای تغییری گزارش نکرده است":"با تغییر سیگنال، موج‌های نور واکنش نشان می‌دهند";
        if(guard.Left(now)>0){
            title=guard.State(now);
            desc="برای ترک محیط "+guard.Delay+" دقیقه فرصت دارید. هشدار حرکت هنوز فعال نیست.";
        }
        Label(g,title,500,379,26,hot?gold:white,true);
        Label(g,desc,500,414,16,muted);
        if(has&&d.remaining>0){
            using(var p=new Pen(line,3))g.DrawLine(p,365,442,635,442);
            using(var p=new Pen(blue,3))g.DrawLine(p,635-270*(1-d.remaining/(float)Detector.BaseCount),442,635,442);
        }
        Panel(g,40,460,916,136,Color.FromArgb(16,20,32));
        Rtl(g,"قدرت سیگنال",932,493,16,muted);
        Rtl(g,"آخرین رویداد",724,493,16,muted);
        Rtl(g,"رویدادها",517,493,16,muted);
        Rtl(g,"یک دقیقهٔ اخیر",340,493,15,muted);
        Label(g,has?d.values.Last().ToString():"—",907,543,29,blue,true);
        Rtl(g,"دسی‌بل میلی‌وات",867,546,14,muted);
        Rtl(g,d.lastEvent,724,543,23,white,true);
        Rtl(g,d.events.ToString(),517,543,25,hot?gold:white,true);
        using(var p=new Pen(line)){
            foreach(int x in new[]{753,562,384})g.DrawLine(p,x,485,x,569);
            g.DrawLine(p,68,563,344,563);
            if(d.values.Count>1){
                int low=d.values.Min()-1,high=d.values.Max()+1;
                var points=d.values.Select((v,i)=>new PointF(344-(d.values.Count-1-i)*276f/599,523+38f*(high-v)/(high-low))).ToArray();
                p.Color=blue;p.Width=1.65f;g.DrawLines(p,points);
                using(var dot=new SolidBrush(gold))foreach(int m in d.markers){
                    var pt=points[points.Length-1-(d.total-m)];
                    g.FillEllipse(dot,pt.X-3,pt.Y-3,6,6);
                }
            }
        }
        string[] buttons={demo?"بازگشت به پایش زنده":"نمایش آزمایشی","تنظیمات وای‌فای","تنظیم دوبارهٔ محیط","حساسیت  ·  "+new[]{"کم","متوسط","زیاد"}[d.level]};
        for(int i=0;i<4;i++){
            int x=40+i*232;
            bool focus=demo?i==0:has?i==3:i==1;
            Panel(g,x,620,220,54,focus?(hover==i?Color.FromArgb(57,83,108):Color.FromArgb(29,48,68)):hover==i?line:card);
            Label(g,buttons[i],x+110,647,17,focus?blue:white,true);
        }
    }
    [STAThread] static int Main(string[] args){
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        System.Threading.Thread.CurrentThread.CurrentCulture=System.Globalization.CultureInfo.InvariantCulture;
        Application.EnableVisualStyles(); Assets();
        if(args.Contains("--privacy-test")){
            try{GuardTests.Privacy();return 0;}catch{return 12;}
        }
        if(args.Contains("--test")){
            try{GuardTests.Run();}catch(Exception ex){
                System.IO.File.WriteAllText("guard-test-error.txt",ex.GetType().Name+" "+ex.Message);return 11;
            }
            var test=new Detector();
            for(int i=0;i<160;i++)test.Add(-52);
            if(test.events!=0)return 1;
            test.Add(-51);test.Add(-52);
            if(test.events!=0)return 2;
            for(int i=0;i<20;i++)test.Add(-52);
            test.Add(-53);test.Add(-53);
            if(test.events!=1)return 3;
            for(int i=0;i<620;i++)test.Add(-53);
            if(test.markers.Count!=0 || test.values.Count!=600)return 4;
            test.Add(-57);
            if(!test.active || test.events!=2)return 5;
            var noisy=new Detector();
            for(int i=0;i<200;i++)noisy.Add(-52+i%2);
            if(noisy.events!=0)return 6;
            using(var app=new Astra())
            using(var img=new Bitmap(app.Width,app.Height)){
                app.demo=true;
                if(app.ActivateGuard()==null || app.guard.Enabled)return 13;
                for(int i=0;i<445;i++)app.AcceptSignal(Sample(i));
                app.eventStart=app.clock.Elapsed.TotalSeconds-.38;
                app.waves.Reset();app.waves.Launch(app.eventStart,app.strength);
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("preview.png");
                app.demo=false;app.Reset();
                for(int i=0;i<160;i++)app.AcceptSignal(-52);
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("flat.png");
                app.guard.Arm(app.Now,5);
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("exit-test.png");
                app.guard.Disarm();
                // Exercise the real detector and Guardian bridge without any
                // network transport, personal settings or live radio readings.
                int alerts=0;
                app.guard.Notice=(text,motion)=>{if(motion)alerts++;};
                app.guard.Arm(app.Now-301,5);
                app.AcceptSignal(-59);
                if(alerts!=1)return 14;
                app.guard.Disarm();
                app.full=true;
                app.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("focus.png");
            }
            return 0;
        }
        if(args.Contains("--probe")){
            try{string src;return Radio.Read(out src)==0?10:0;}
            catch(System.ComponentModel.Win32Exception ex){return 1000+ex.NativeErrorCode;}
            catch{return 99;}
        }
        var window=new Astra{measuring=args.Contains("--gpu-test"),softwareOnly=args.Contains("--software")};
        if(args.Contains("--demo")&&!window.measuring){window.demo=true;window.Reset();}
        if(args.Contains("--background"))window.Shown+=(o,e)=>window.WindowState=FormWindowState.Minimized;
        if(args.Contains("--guard-preview")){
            using(var panel=new GuardPanel(window)){
                panel.StartPosition=FormStartPosition.Manual;panel.Location=new Point(-5000,-5000);
                panel.ShowInTaskbar=false;panel.Show();Application.DoEvents();
                using(var img=new Bitmap(panel.Width,panel.Height)){
                    for(int i=0;i<4;i++){
                        panel.Tab(i);Application.DoEvents();
                        panel.DrawToBitmap(img,new Rectangle(Point.Empty,img.Size));img.Save("guardian"+i+".png");
                    }
                }
            }
            return 0;
        }
        if(window.measuring){Application.Run(window);return 0;}
        bool created;
        using(var instance=new System.Threading.Mutex(true,@"Local\AstraWifiMotion.Guardian",out created)){
            if(!created){MessageBox.Show("آسترا در حال اجراست. پنجره یا نماد کنار ساعت را بررسی کنید.","آسترا");return 0;}
            Application.Run(window);
        }
        return 0;
    }
}





