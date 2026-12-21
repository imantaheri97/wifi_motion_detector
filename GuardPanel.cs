// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Linq;

partial class Astra {
    sealed class GuardPanel:Form {
        static readonly Color Canvas=Color.FromArgb(9,12,21),Card=Color.FromArgb(17,23,37),
            Field=Color.FromArgb(29,39,58),Ink=Color.FromArgb(240,245,255),
            Dim=Color.FromArgb(162,179,203),Sky=Color.FromArgb(121,209,255),
            Mint=Color.FromArgb(105,233,191),Amber=Color.FromArgb(255,188,100);
        readonly Astra app;
        readonly Timer refresh=new Timer{Interval=250};
        readonly System.Windows.Forms.Panel[] pages=new System.Windows.Forms.Panel[4];
        readonly Button[] tabs=new Button[4],modes=new Button[3];
        readonly Label status,feedback,explanation,pairInfo,pairCode,activity,transport,method;
        readonly Button arm,link;
        readonly CheckBox tg,control,mail,audio,sleep,log,background,login,connection;
        readonly TextBox token,sender,password,recipient;
        readonly NumericUpDown minutes,window,gap;
        readonly System.Threading.CancellationTokenSource life=new System.Threading.CancellationTokenSource();
        System.Threading.CancellationTokenSource pairing;
        string linkedToken;
        long owner;
        int mode,version;
        bool sending;
        static Label Note(Control p,string title,int x,int y,int w,int h,int size,Color color,bool bold=false){
            var l=new Label{Text=title,AutoSize=false,RightToLeft=RightToLeft.Yes,
                UseCompatibleTextRendering=true,TextAlign=ContentAlignment.MiddleLeft,ForeColor=color,
                Font=UiFont(size,bold),BackColor=Color.Transparent,Padding=new Padding(0)};
            l.SetBounds(x,y,w,h);p.Controls.Add(l);return l;
        }
        static Button Action(Control p,string title,int x,int y,int w,int h,EventHandler click){
            var b=new Button{Text=title,BackColor=Field,ForeColor=Ink,FlatStyle=FlatStyle.Flat,
                UseCompatibleTextRendering=true,Font=UiFont(16,true),Cursor=Cursors.Hand,RightToLeft=RightToLeft.Yes};
            b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(39,70,94);
            b.SetBounds(x,y,w,h);b.Click+=click;p.Controls.Add(b);return b;
        }
        static CheckBox Check(Control p,string title,int x,int y,int w,bool initial){
            var c=new CheckBox{Text=title,Checked=initial,ForeColor=Ink,UseCompatibleTextRendering=true,
                RightToLeft=RightToLeft.Yes,Cursor=Cursors.Hand,Font=UiFont(16)};
            c.SetBounds(x,y,w,34);p.Controls.Add(c);return c;
        }
        static TextBox Input(Control p,string value,int y,bool secret){
            var field=new TextBox{Text=value,UseSystemPasswordChar=secret,RightToLeft=RightToLeft.No,
                BorderStyle=BorderStyle.FixedSingle,BackColor=Field,ForeColor=Ink,MaxLength=254,Font=new Font("Segoe UI",12)};
            field.SetBounds(26,y,474,32);p.Controls.Add(field);return field;
        }
        static NumericUpDown Number(Control p,string title,int y,int min,int max,int value){
            Note(p,title,160,y,340,34,16,Ink);
            var n=new NumericUpDown{Minimum=min,Maximum=max,Value=value,RightToLeft=RightToLeft.No,
                BackColor=Field,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle,
                TextAlign=HorizontalAlignment.Center,Font=new Font("Segoe UI",12)};
            n.SetBounds(26,y+2,110,32);p.Controls.Add(n);return n;
        }
        void Message(string text,bool warning=false){
            feedback.Text=text;feedback.ForeColor=warning?Amber:Mint;
        }
        public void Tab(int k){
            for(int i=0;i<pages.Length;i++){
                pages[i].Visible=i==k;tabs[i].ForeColor=i==k?Sky:Dim;tabs[i].BackColor=i==k?Field:Canvas;
            }
        }
        void Mode(int k){
            mode=k;
            for(int i=0;i<modes.Length;i++){
                modes[i].BackColor=i==k?Color.FromArgb(23,70,94):Field;
                modes[i].ForeColor=i==k?Sky:Dim;
            }
            method.Text=new[]{"هر رویداد تشخیص‌داده‌شده، با رعایت فاصلهٔ هشدارها",
                "۲ رویداد در بازهٔ بررسی یا یک تغییر حداقل ۵ دسی‌بلی",
                "۳ رویداد در بازهٔ بررسی یا یک تغییر حداقل ۸ دسی‌بلی"}[k];
        }
        public GuardPanel(Astra parent){
            app=parent;var s=app.settings;version=app.revision;
            Text="آسترا   |   نگهبان";Icon=parent.Icon;BackColor=Canvas;
            FormBorderStyle=FormBorderStyle.FixedDialog;MinimizeBox=MaximizeBox=false;
            StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
            ClientSize=new Size(738,624);DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
            Note(this,"نگهبان",546,19,123,42,25,Ink,true);
            status=Note(this,"",18,20,498,36,20,Mint,true);
            for(int i=0;i<tabs.Length;i++){
                int j=i;
                tabs[i]=Action(this,new[]{"تنظیم هشدار","تلگرام","ایمیل پشتیبان","پایش و گزارش"}[i],558,83+i*55,160,47,(o,e)=>Tab(j));
                pages[i]=new System.Windows.Forms.Panel{BackColor=Card};
                pages[i].SetBounds(20,80,522,422);Controls.Add(pages[i]);
            }
            Note(this,"تشخیص بر اساس نوسان وای‌فای است. تداخل هم ممکن است هشدار ایجاد کند.",563,324,150,126,14,Dim);
            Action(this,"بازگشت",558,460,160,42,(o,e)=>Close());
            var a=pages[0];
            Note(a,"خروج از محیط",24,12,476,37,19,Ink,true);
            minutes=Number(a,"فرصت خروج (دقیقه)",58,5,60,s.Minutes);
            explanation=Note(a,"",24,95,476,54,15,Sky);
            Note(a,"فیلتر هشدار",24,156,476,33,18,Ink,true);
            for(int i=0;i<3;i++){
                int j=i;
                modes[i]=Action(a,GuardSettings.Modes[i],347-i*161,196,153,40,(o,e)=>Mode(j));
            }
            method=Note(a,"",22,240,478,46,15,Dim);
            Mode(s.Mode);
            window=Number(a,"بازهٔ بررسی رویدادها (ثانیه)",293,2,15,s.Window);
            gap=Number(a,"فاصلهٔ هشدارهای متوالی (ثانیه)",339,5,600,s.Gap);
            audio=Check(a,"پخش آژیر سه‌ثانیه‌ای در رایانه",26,380,474,s.Sound);
            var b=pages[1];
            tg=Check(b,"ارسال هشدار به تلگرام",26,12,474,s.Telegram);
            Note(b,"در تلگرام با ‎@BotFather‎ یک ربات اختصاصی بسازید. توکن ربات را فقط در کادر زیر وارد کنید.",24,52,476,60,15,Dim);
            token=Input(b,s.Token,121,true);
            token.MaxLength=100;
            linkedToken=s.Token;owner=s.Owner;
            link=Action(b,"اتصال با کد موقت",285,167,215,42,Pair);
            Action(b,"پاک کردن اتصال",26,167,242,42,(o,e)=>{
                CancelPair();linkedToken="";owner=0;token.Clear();control.Checked=tg.Checked=false;
                pairInfo.Text="برای حذف کامل، ذخیره را بزنید.";pairCode.Text="";
            });
            pairInfo=Note(b,owner>0?"چت خصوصی جفت شده است.":"برای اتصال، ابتدا توکن را وارد کنید.",24,218,476,62,15,Sky);
            pairCode=Note(b,"",26,278,474,35,19,Amber,true);
            pairCode.RightToLeft=RightToLeft.No;pairCode.TextAlign=ContentAlignment.MiddleCenter;
            pairCode.Font=new Font("Consolas",14,FontStyle.Bold);
            token.TextChanged+=(o,e)=>{CancelPair();pairCode.Text="";pairInfo.Text="برای توکن جدید دوباره اتصال را انجام دهید.";};
            control=Check(b,"کنترل دوطرفه فقط از چت خصوصی جفت‌شده",26,319,474,s.Remote);
            Note(b,"با کنترل دوطرفه، پس از ذخیره ‎/start‎ را بفرستید. فقط زمان، وضعیت و دادهٔ سیگنال را با ربات خود به اشتراک بگذارید.",26,354,474,62,14,Dim);
            var c=pages[2];
            mail=Check(c,"ارسال از طریق جیمیل",26,12,474,s.Mail);
            Note(c,"در صورت خطای تلگرام، هشدار به این نشانی فرستاده می‌شود. اگر تلگرام خاموش باشد، ایمیل مسیر اصلی است.",24,48,476,58,15,Dim);
            Note(c,"حساب فرستندهٔ جیمیل",26,110,474,30,15,Ink);
            sender=Input(c,s.Sender,143,false);
            Note(c,"رمز برنامهٔ گوگل (۱۶ کاراکتر)",26,185,474,30,15,Ink);
            password=Input(c,s.Password,218,true);
            Note(c,"نشانی گیرندهٔ هشدار",26,260,474,30,15,Ink);
            recipient=Input(c,s.Recipient,293,false);
            Note(c,"در حساب گوگل تأیید دومرحله‌ای را فعال و رمز برنامه بسازید. رمز اصلی حساب گوگل را اینجا وارد نکنید.",26,342,474,64,15,Amber);
            var d=pages[3];
            background=Check(d,"هنگام کوچک‌سازی، کنار ساعت ویندوز بماند",26,12,474,s.Background);
            sleep=Check(d,"جلوگیری از خواب خودکار هنگام نگهبانی",26,51,474,s.KeepAwake);
            login=Check(d,"اجرای آسترا بعد از ورود به ویندوز (نگهبان خاموش)",26,90,474,s.StartAtLogin);
            connection=Check(d,"اطلاع‌رسانی قطع و بازگشت وای‌فای هنگام پایش",26,129,474,s.Connection);
            log=Check(d,"تاریخچهٔ ۲۴ ساعت اخیر فقط در حافظهٔ این اجرا",26,168,474,s.History);
            transport=Note(d,"",26,209,474,66,15,Sky);
            activity=Note(d,"",26,280,474,132,15,Dim);
            feedback=Note(this,"",20,506,698,46,15,Dim);
            arm=Action(this,"فعال‌سازی نگهبان",477,560,241,46,(o,e)=>{
                if(app.guard.Enabled){Message(app.DeactivateGuard());RefreshState();return;}
                if(app.demo||!app.Connected){Message(app.ActivateGuard(),true);return;}
                if(!Commit())return;
                Message(app.ActivateGuard(),!app.guard.Enabled||(!app.settings.Telegram&&!app.settings.Mail));RefreshState();
            });
            Action(this,"ذخیرهٔ تنظیمات",253,560,210,46,(o,e)=>{
                if(Commit())Message("تنظیمات برای حساب ویندوز شما ذخیره شد.");
            });
            Action(this,"آزمایش ارسال",20,560,219,46,Test);
            if(!s.Telegram && !s.Mail)Message("ارسال به گوشی خاموش است. تلگرام یا ایمیل را تنظیم و آزمایش کنید.",true);
            else Message("برای بررسی دریافت پیام، آزمایش ارسال را بزنید.");
            if(!String.IsNullOrEmpty(app.lastDelivery))Message(app.lastDelivery);
            Tab(0);RefreshState();
            refresh.Tick+=(o,e)=>RefreshState();
            Shown+=(o,e)=>refresh.Start();
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var p=new Pen(Mint,2.4f)){
                e.Graphics.DrawPolygon(p,new Point[]{new Point(696,23),new Point(711,29),new Point(708,46),
                    new Point(696,56),new Point(684,46),new Point(681,29)});
                e.Graphics.DrawLines(p,new Point[]{new Point(689,38),new Point(694,43),new Point(703,34)});
            }
        }
        void RefreshState(){
            bool active=app.guard.Enabled;
            status.Text=Persian(app.guard.State(app.Now));
            status.ForeColor=!active?Dim:app.guard.Watching?Mint:Amber;
            arm.Text=active?(app.guard.Left(app.Now)>0?"لغو شمارش معکوس":"خاموش کردن نگهبان"):"فعال‌سازی نگهبان";
            arm.BackColor=active?Color.FromArgb(117,51,53):Color.FromArgb(17,105,91);
            minutes.Enabled=!active;
            explanation.Text=active?(app.guard.Left(app.Now)>0?"برای ترک محیط "+Persian(app.guard.Delay)+" دقیقه فرصت دارید. در این مدت هشدار حرکتی ارسال نمی‌شود.":"فرصت خروج پایان یافته است. زمان را پس از خاموش کردن تغییر دهید."):
                "پس از فعال‌سازی "+Persian((int)minutes.Value)+" دقیقه برای ترک محیط وقت دارید. حداقل زمان خروج ۵ دقیقه است.";
            transport.Text=app.botStatus+"\n"+app.lastDelivery;
            activity.Text=String.Join("\n",app.Recent(false).Split('\n').Take(4));
        }
        GuardSettings ReadFields(){
            var s=new GuardSettings{Minutes=(int)minutes.Value,Mode=mode,Window=(int)window.Value,Gap=(int)gap.Value,
                Sound=audio.Checked,KeepAwake=sleep.Checked,Background=background.Checked,StartAtLogin=login.Checked,
                Connection=connection.Checked,History=log.Checked,Telegram=tg.Checked,Remote=tg.Checked&&control.Checked,
                Mail=mail.Checked,Sender=sender.Text.Trim(),Recipient=recipient.Text.Trim(),
                Password=password.Text.Replace(" ","").Trim(),Token=token.Text.Trim()};
            s.Owner=linkedToken==s.Token?owner:0;
            return s;
        }
        bool Commit(){
            if(version!=app.revision){Message("تنظیمات از تلگرام تغییر کرده است. این پنجره را ببندید و دوباره باز کنید.",true);return false;}
            if(pairing!=null){Message("ابتدا اتصال را کامل یا لغو کنید.",true);return false;}
            var s=ReadFields();var problem=s.Validate();
            if(problem!=null){Message(problem,true);return false;}
            if(!s.Mail){s.Sender=s.Password=s.Recipient="";}
            if(!s.Telegram){s.Token="";s.Owner=0;}
            try{
                app.SaveSettings(s);version=app.revision;
                if(!s.Telegram){
                    owner=0;linkedToken="";token.Clear();control.Checked=false;
                    pairInfo.Text="برای اتصال، ابتدا توکن را وارد کنید.";
                }
                if(!s.Mail){sender.Clear();recipient.Clear();password.Clear();}
                return true;
            }
            catch{Message("ذخیرهٔ امن تنظیمات امکان‌پذیر نبود. دسترسی حساب ویندوز را بررسی کنید.",true);return false;}
        }
        void CancelPair(){
            if(pairing!=null){pairing.Cancel();pairing=null;}
            link.Text="اتصال با کد موقت";pairCode.Text="";
        }
        async void Pair(object o,EventArgs e){
            if(pairing!=null){CancelPair();pairInfo.Text="اتصال لغو شد.";return;}
            string key=token.Text.Trim();
            if(!GuardSettings.TokenOK(key)){Message("فرمت توکن تلگرام را بررسی کنید.",true);return;}
            if(app.settings.Remote && key==app.settings.Token){
                Message("برای اتصال مجدد، اول کنترل دوطرفه را خاموش و ذخیره کنید.",true);return;
            }
            using(var cancel=System.Threading.CancellationTokenSource.CreateLinkedTokenSource(life.Token)){
                cancel.CancelAfter(120000);pairing=cancel;link.Text="لغو اتصال";
                pairInfo.Text="در حال بررسی ربات…";
                try{
                    string name=await GuardNetwork.Identify(key,cancel.Token);
                    cancel.Token.ThrowIfCancellationRequested();
                    string code="/pair "+GuardAccess.RandomCode();
                    pairCode.Text=code;
                    pairInfo.Text="این دستور را حداکثر تا ۲ دقیقه در چت خصوصی ‎"+name+"‎ بفرستید. کد را به اشتراک نگذارید.";
                    long offset=0,start=GuardNetwork.UnixNow();
                    while(true){
                        var batch=await GuardNetwork.Poll(key,offset,cancel.Token);
                        cancel.Token.ThrowIfCancellationRequested();
                        foreach(var u in batch){
                            offset=u.update_id+1;
                            if(!GuardAccess.Allowed(u.message,0,start,GuardNetwork.UnixNow())||u.message.text.Trim()!=code)continue;
                            owner=u.message.chat.id;linkedToken=key;tg.Checked=true;
                            pairInfo.Text="گفت‌وگوی خصوصی متصل شد. برای اعمال تنظیمات، ذخیره را بزنید.";
                            Message("اتصال تأیید شد. برای فرمان‌های ربات، کنترل دوطرفه را هم روشن کنید.");
                            return;
                        }
                    }
                }catch(Exception ex){
                    if(!IsDisposed&&pairing==cancel)pairInfo.Text=cancel.IsCancellationRequested?"کد منقضی شد. دوباره تلاش کنید.":GuardNetwork.Failure(ex);
                }finally{if(pairing==cancel){pairing=null;link.Text="اتصال با کد موقت";pairCode.Text="";}}
            }
        }
        async void Test(object o,EventArgs e){
            if(sending)return;
            var s=ReadFields();var problem=s.Validate();
            if(problem!=null||(!s.Telegram&&!s.Mail)){Message(problem??"ابتدا روش ارسال را روشن کنید.",true);return;}
            sending=true;Message("در حال آزمایش مسیرهای انتخابی…");
            var ct=life.Token;
            string text="آسترا | پیام آزمایشی نگهبان",result="";
            bool failed=false;
            if(s.Telegram){
                try{await GuardNetwork.Send(s,text,ct);result="تلگرام ✓  ";}
                catch(Exception ex){failed=true;result=GuardNetwork.Failure(ex)+"  ";}
            }
            if(s.Mail&&!ct.IsCancellationRequested){
                try{await GuardNetwork.Email(s,text,ct);result+="ایمیل ✓";}
                catch{failed=true;result+="ارسال ایمیل ناموفق بود.";}
            }
            if(!ct.IsCancellationRequested)Message(result,failed);
            sending=false;
        }
        protected override void Dispose(bool disposing){
            if(disposing&&!IsDisposed){
                refresh.Dispose();life.Cancel();life.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
