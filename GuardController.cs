// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

partial class Astra {
    readonly GuardEngine guard=new GuardEngine();
    readonly GuardAccess access=new GuardAccess();
    GuardSettings settings=new GuardSettings();
    CancellationTokenSource session=new CancellationTokenSource();
    readonly List<Tuple<DateTime,string>> history=new List<Tuple<DateTime,string>>();
    string lastDelivery="",botStatus="";
    int revision;
    double lastReading=-100;
    bool shuttingDown,awake;
    NotifyIcon tray;
    static readonly string StartupLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"Astra Wi-Fi Motion.lnk");
    [DllImport("kernel32.dll")]static extern uint SetThreadExecutionState(uint flags);
    double Now {get{return clock.Elapsed.TotalSeconds;}}
    bool Connected {get{return !demo && d.values.Count>0 && Now-lastReading<3;}}
    bool Ready {get{return Connected && d.remaining==0;}}
    internal static string Persian(object v){return Fa(v);}
    internal static System.Drawing.Font UiFont(float size,bool bold=false){
        return new System.Drawing.Font(fonts.Families[0],size,bold?System.Drawing.FontStyle.Bold:System.Drawing.FontStyle.Regular,System.Drawing.GraphicsUnit.Pixel);
    }
    void InitGuard(){
        guard.Notice=Notify;
        try{
            if(File.Exists(GuardSettings.PathName))settings=GuardSettings.Unseal(File.ReadAllBytes(GuardSettings.PathName));
        }catch{lastDelivery="خواندن تنظیمات ممکن نشد. دوباره تنظیم کنید.";}
        settings.StartAtLogin=File.Exists(StartupLink);
        tray=new NotifyIcon{Icon=Icon,Text="آسترا | نگهبان"};
        tray.DoubleClick+=(o,e)=>{ShowInTaskbar=true;Show();WindowState=FormWindowState.Normal;Activate();};
        RestartBot();
    }
    void KeepRunning(){
        bool need=guard.Enabled && settings.KeepAwake && !shuttingDown;
        if(need==awake)return;
        if(SetThreadExecutionState(need?0x80000001u:0x80000000u)!=0)awake=need;
    }
    void StopGuard(){
        shuttingDown=true;session.Cancel();KeepRunning();
        if(tray!=null)tray.Dispose();
        session.Dispose();
    }
    void TrayState(){
        if(tray==null)return;
        bool hide=settings.Background && WindowState==FormWindowState.Minimized;
        tray.Visible=hide;
        if(hide && Visible)Hide();
    }
    void ShowGuard(){
        using(var dialog=new GuardPanel(this))dialog.ShowDialog(this);
        Invalidate();
    }
    // A visible per-user Startup shortcut, explicitly opt-in. The MSI removes
    // this exact shortcut during uninstall. No service or scheduled task.
    static void LoginShortcut(bool enable){
        if(!enable){File.Delete(StartupLink);return;}
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        try{
            dynamic file=shell.CreateShortcut(StartupLink);
            try{
                file.TargetPath=Application.ExecutablePath;
                file.WorkingDirectory=Application.StartupPath;
                file.Arguments="--background";
                file.Save();
            }finally{Marshal.FinalReleaseComObject(file);}
        }finally{Marshal.FinalReleaseComObject(shell);}
    }
    void SaveSettings(GuardSettings next){
        if(next.StartAtLogin!=settings.StartAtLogin){
            LoginShortcut(next.StartAtLogin);
            try{next.Save();}
            catch{LoginShortcut(settings.StartAtLogin);throw;}
        }else next.Save();
        bool restart=next.Telegram!=settings.Telegram||next.Token!=settings.Token||
            next.Owner!=settings.Owner||next.Remote!=settings.Remote||next.Mail!=settings.Mail||
            next.Sender!=settings.Sender||next.Recipient!=settings.Recipient||next.Password!=settings.Password;
        if(next.Mode!=settings.Mode||next.Window!=settings.Window)guard.ClearGroup();
        settings=next;revision++;
        if(!settings.History)history.Clear();
        if(restart)RestartBot();
        KeepRunning();
    }
    void GuardTick(){
        if(shuttingDown || measuring || !guard.Enabled)return;
        guard.Tick(Now,Ready,Connected,settings);
    }
    string ActivateGuard(){
        if(guard.Enabled)return guard.State(Now);
        if(demo)return "ابتدا به پایش زنده برگردید.";
        if(!Connected)return "ابتدا رایانه را به وای‌فای وصل کنید.";
        guard.Arm(Now,settings.Minutes);
        access.Cancel();KeepRunning();
        return "برای ترک محیط "+guard.Delay+" دقیقه فرصت دارید. "+(!settings.Telegram&&!settings.Mail?"ارسال به گوشی خاموش است.":"");
    }
    string DeactivateGuard(){
        guard.Disarm();access.Cancel();KeepRunning();
        return "نگهبان خاموش است.";
    }
    string StatusText(){
        return guard.State(Now)+"\n"+(demo?"نمایش آزمایشی":!Connected?"دریافت سیگنال قطع است":!Ready?"در حال تنظیم محیط":
            "قدرت سیگنال "+d.values.Last()+" dBm")+"\nحالت "+GuardSettings.Modes[settings.Mode]+
            "\nتعداد هشدارهای این دوره "+guard.Alerts;
    }
    string Recent(bool report){
        if(!settings.History)return "تاریخچه خاموش است.";
        var rows=history.Where(x=>x.Item1>=DateTime.Now.AddHours(-24)).ToArray();
        if(report)return StatusText()+"\nهشدارهای حرکتی ثبت‌شده در ۲۴ ساعت اخیر این اجرا "+rows.Length+
            (rows.Length>0?"\nآخرین هشدار "+rows.Last().Item1.ToString("HH:mm:ss"):"");
        if(rows.Length==0)return "در این اجرا هشداری در ۲۴ ساعت اخیر ثبت نشده است.";
        return String.Join("\n",rows.Reverse().Take(10).Select(x=>x.Item1.ToString("HH:mm:ss")+"   "+x.Item2));
    }
    async void Notify(string detail,bool motion){
        var when=DateTime.Now;
        if(motion){
            if(settings.Sound)ThreadPool.QueueUserWorkItem(delegate{PlayAlarm();});
            if(settings.History){
                history.Add(Tuple.Create(when,detail.Split('\n')[0]+"   "+d.values.LastOrDefault()+" dBm"));
                if(history.Count>1000)history.RemoveAt(0);
            }
        }
        var s=settings.Copy();
        if(!s.Telegram&&!s.Mail){lastDelivery="فقط هشدار محلی · ارسال به گوشی خاموش است";return;}
        var ct=session.Token;
        string text="آسترا | نگهبان\n"+when.ToString("yyyy-MM-dd HH:mm:ss")+"\n"+detail;
        lastDelivery="در حال ارسال…";
        try{
            string channel=await GuardNetwork.Deliver(s,text,ct,GuardNetwork.Send,GuardNetwork.Email);
            if(ct.IsCancellationRequested)return;
            lastDelivery=when.ToString("HH:mm:ss")+"   "+(channel==null?"ارسال ناموفق بود":"ارسال از طریق "+channel);
        }catch(Exception){if(!ct.IsCancellationRequested)lastDelivery="ارسال انجام نشد.";}
    }
    static void PlayAlarm(){
        // Short two-tone alarm at the existing Windows volume.
        try{
            const int hz=16000,n=3*hz;
            using(var stream=new MemoryStream())
            using(var w=new BinaryWriter(stream)){
                w.Write(0x46464952);w.Write(36+n*2);w.Write(0x45564157);
                w.Write(0x20746d66);w.Write(16);w.Write((short)1);w.Write((short)1);
                w.Write(hz);w.Write(2*hz);w.Write((short)2);w.Write((short)16);
                w.Write(0x61746164);w.Write(2*n);
                for(int i=0;i<n;i++){
                    int j=i%4000;
                    double gain=Math.Min(1,Math.Min(j,3999-j)/160.0);
                    w.Write((short)(8000*gain*Math.Sin(2*Math.PI*(i%8000<4000?690:930)*j/hz)));
                }
                stream.Position=0;
                using(var player=new System.Media.SoundPlayer(stream))player.PlaySync();
            }
        }catch(Exception){System.Media.SystemSounds.Exclamation.Play();}
    }
    void RestartBot(){
        session.Cancel();session.Dispose();session=new CancellationTokenSource();
        access.Cancel();botStatus="";
        if(settings.Telegram&&settings.Remote){
            // The poller never needs the email credentials.
            var bot=new GuardSettings{Telegram=true,Remote=true,Token=settings.Token,Owner=settings.Owner};
            Listen(bot,session.Token);
        }
    }
    async void Listen(GuardSettings bot,CancellationToken ct){
        long offset=0,started=GuardNetwork.UnixNow()+1;
        botStatus="در حال اتصال به ربات…";
        while(!ct.IsCancellationRequested){
            try{
                var batch=await GuardNetwork.Poll(bot.Token,offset,ct);
                if(ct.IsCancellationRequested)return;
                botStatus="کنترل تلگرام متصل است";
                foreach(var update in batch){
                    if(ct.IsCancellationRequested)return;
                    if(update.update_id<offset)continue;
                    offset=update.update_id+1;
                    if(!GuardAccess.Allowed(update.message,bot.Owner,started,GuardNetwork.UnixNow()))continue;
                    await Reply(bot,update.message.text.Trim(),ct);
                    await Task.Delay(1050,ct);
                }
                continue;
            }catch(Exception ex){
                if(ct.IsCancellationRequested)return;
                botStatus=GuardNetwork.Failure(ex);
            }
            try{await Task.Delay(10000,ct);}catch(OperationCanceledException){return;}
        }
    }
    async Task Reply(GuardSettings bot,string text,CancellationToken ct){
        string result;
        switch(text){
            case "/status":case "وضعیت":result=StatusText();break;
            case "/arm":case "فعال‌سازی":result=ActivateGuard();break;
            case "/disarm":case "خاموش کردن":result=guard.Enabled?access.Challenge(Now):guard.State(Now);break;
            case "/history":case "تاریخچه":result=Recent(false);break;
            case "/report":case "گزارش":result=Recent(true);break;
            case "/chart":case "نمودار":
                if(Connected&&d.values.Count>1){await GuardNetwork.Chart(bot,d.values.ToArray(),ct);return;}
                result="نمودار زنده در دسترس نیست.";break;
            case "/test":case "تست هشدار":
                result="پیام آزمایشی آسترا · ارتباط دوطرفه برقرار است.";break;
            case "/sensitivity":case "حساسیت":
                result="حالت فعلی "+GuardSettings.Modes[settings.Mode]+"\nحساس /sensitivity high\nمتعادل /sensitivity balanced\nمحافظه‌کارانه /sensitivity low";break;
            case "/sensitivity high":case "/sensitivity balanced":case "/sensitivity low":
                var next=settings.Copy();next.Mode=text.EndsWith("high")?0:text.EndsWith("low")?2:1;
                try{SaveSettings(next);result="حالت هشدار "+GuardSettings.Modes[next.Mode];}
                catch{result="تنظیمات ذخیره نشد.";}
                break;
            default:
                if(text.StartsWith("/disarm ",StringComparison.Ordinal)){
                    result=access.Confirm(text.Substring(8),Now)?DeactivateGuard():"تأیید معتبر نیست. دوباره درخواست دهید.";
                }else result="نگهبان آسترا\n/status وضعیت\n/arm شروع فرصت خروج\n/disarm خاموش کردن با تأیید\n/chart نمودار\n/history هشدارها\n/report گزارش\n/sensitivity حساسیت\n/test تست ارتباط";
                break;
        }
        await GuardNetwork.Send(bot,result,ct);
    }
}
