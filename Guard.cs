// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Mail;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

public sealed class GuardSettings {
    public int Minutes=5, Mode=1, Gap=30, Window=3;
    public bool Telegram, Remote, Mail, Sound, StartAtLogin;
    public bool KeepAwake=true, Background=true, History=true, Connection=true;
    public string Token="", Sender="", Password="", Recipient="";
    public long Owner;
    public GuardSettings Copy(){return (GuardSettings)MemberwiseClone();}
    public static readonly string[] Modes={"حساس","متعادل","محافظه‌کارانه"};
    public static bool TokenOK(string s){
        return s!=null && Regex.IsMatch(s,@"\A[0-9]{5,16}:[A-Za-z0-9_-]{25,80}\z");
    }
    static bool Address(string value){
        try{return !String.IsNullOrWhiteSpace(value) && new MailAddress(value).Address==value
            && !value.Contains("\r") && !value.Contains("\n");}catch(FormatException){return false;}
    }
    public string Validate(){
        if(Minutes<5 || Minutes>60 || Mode<0 || Mode>2 || Window<2 || Window>15 || Gap<5 || Gap>600)
            return "زمان یا حساسیت معتبر نیست.";
        if(Telegram && (!TokenOK(Token) || Owner<=0))return "ابتدا ربات را با کد موقت به گفت‌وگوی خصوصی خود وصل کنید.";
        if(Remote && !Telegram)return "برای کنترل از راه دور تلگرام را روشن کنید.";
        if(Mail && (!Address(Sender)||!Address(Recipient)||Password==null||!Regex.IsMatch(Password,@"\A[a-zA-Z0-9]{16}\z")))
            return "نشانی‌ها و رمز برنامهٔ ۱۶ کاراکتری گوگل را بررسی کنید.";
        return null;
    }
    internal static readonly string PathName=Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"AstraWifiMotion","guardian.dat");
    internal static byte[] Seal(GuardSettings s){
        using(var m=new MemoryStream()){
            new DataContractJsonSerializer(typeof(GuardSettings)).WriteObject(m,s);
            return ProtectedData.Protect(m.ToArray(),null,DataProtectionScope.CurrentUser);
        }
    }
    internal static GuardSettings Unseal(byte[] data){
        using(var m=new MemoryStream(ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser))){
            var s=(GuardSettings)new DataContractJsonSerializer(typeof(GuardSettings)).ReadObject(m);
            if(s.Validate()!=null)throw new InvalidDataException();
            return s;
        }
    }
    public void Save(){
        if(Validate()!=null)throw new InvalidDataException();
        var data=Seal(this);
        Directory.CreateDirectory(Path.GetDirectoryName(PathName));
        string tmp=PathName+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllBytes(tmp,data);
            if(File.Exists(PathName))File.Replace(tmp,PathName,null);
            else File.Move(tmp,PathName);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}

// Called from the window thread. All intervals use a monotonic clock, never local time.
sealed class GuardEngine {
    public bool Enabled {get;private set;}
    public bool Watching {get;private set;}
    public double Deadline {get;private set;}
    public int Delay {get;private set;}
    public bool Lost {get;private set;}
    public int Alerts {get;private set;}
    readonly Queue<double> recent=new Queue<double>();
    double lastSent,lastChange,missingSince;
    int count,reported;
    public WaveState Wave(double now,bool connected){
        if(!connected)return WaveState.Offline;
        if(!Enabled)return WaveState.Normal;
        if(now<Deadline)return WaveState.Exit;
        if(!Watching)return WaveState.Offline;
        return now-lastSent<1.65?WaveState.Alarm:WaveState.Armed;
    }
    public Action<string,bool> Notice;
    public int Left(double now){return Enabled ? (int)Math.Max(0,Math.Ceiling(Deadline-now)) : 0;}
    public string State(double now){
        if(!Enabled)return "نگهبان خاموش است";
        int left=Left(now);
        if(left>0)return "فرصت خروج  "+(left/60).ToString("00")+":"+(left%60).ToString("00");
        return Watching?"نگهبان فعال است":Lost?"پایش متوقف است · سیگنال قطع شد":"در انتظار سیگنال پایدار";
    }
    public void Arm(double now,int minutes){
        if(Enabled)return;
        Delay=Math.Max(5,Math.Min(60,minutes));
        Deadline=now+60*Delay; Enabled=true;Watching=Lost=false;
        Alerts=0;missingSince=-1;ClearGroup();
    }
    public void Disarm(){Enabled=Watching=Lost=false;ClearGroup();}
    public void ClearGroup(){recent.Clear();count=reported=0;lastSent=-10000;}
    void Emit(string text,bool motion){if(Notice!=null)Notice(text,motion);}
    public void Tick(double now,bool ready,bool connected,GuardSettings s){
        if(!Enabled || now<Deadline)return;
        if(!ready){
            if(Watching)ClearGroup();
            Watching=false;
            if(connected){missingSince=-1;return;}
            if(missingSince<0)missingSince=now;
            if(now-missingSince>=6 && !Lost){
                Lost=true;
                if(s.Connection)Emit("ارتباط وای‌فای قطع شد. تشخیص حرکت موقتاً متوقف شده است.",false);
            }
            return;
        }
        missingSince=-1;
        if(!Watching){
            Watching=true;
            if(!Lost || s.Connection)Emit(Lost?"سیگنال برگشت و پایش از سر گرفته شد.":"فرصت خروج تمام شد. نگهبان فعال است.",false);
            Lost=false;
        }
        if(count>0 && now-lastChange>=s.Gap){
            if(count>1)Emit("محیط آرام شد. "+count+" رویداد در این بازه ثبت شد.",false);
            ClearGroup();
        }
    }
    public void Motion(double now,int signal,int change,GuardSettings s){
        if(!Watching || !Enabled || now<Deadline)return;
        while(recent.Count>0 && now-recent.Peek()>s.Window)recent.Dequeue();
        recent.Enqueue(now);
        if(count==0){
            if(s.Mode==1 && recent.Count<2 && change<5)return;
            if(s.Mode==2 && recent.Count<3 && change<8)return;
            count=recent.Count;
        }else count++;
        lastChange=now;
        if(now-lastSent<s.Gap)return;
        string title=reported==0?"حرکت احتمالی":"ادامهٔ تغییرات سیگنال";
        lastSent=now;reported++;Alerts++;
        Emit(title+"\nتعداد رویدادها در این بازه "+count+"\nقدرت سیگنال "+signal+" dBm\nاندازهٔ تغییر "+change+" dBm",true);
    }
}

sealed class GuardAccess {
    public static string RandomCode(){
        byte[] b=new byte[6];
        using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
        return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();
    }
    string confirm;
    double until;
    public string Challenge(double now){
        confirm=RandomCode().Substring(0,8);until=now+60;
        return "برای خاموش کردن نگهبان تا یک دقیقهٔ دیگر این دستور را بفرستید\n/disarm "+confirm;
    }
    public bool Confirm(string value,double now){
        bool ok=confirm!=null && now<until && value==confirm;
        confirm=null;return ok;
    }
    public void Cancel(){confirm=null;}
    public static bool Allowed(BotMessage m,long owner,long since,long now){
        return m!=null && m.from!=null && !m.from.is_bot && m.chat!=null &&
            m.chat.type=="private" && m.chat.id>0 && m.chat.id==m.from.id &&
            (owner==0 || owner==m.chat.id) && m.date>=since && m.date>=now-60 && m.date<=now+5 &&
            m.forward_origin==null && !String.IsNullOrEmpty(m.text) && m.text.Length<=100;
    }
}
