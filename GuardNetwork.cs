// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Mail;
using System.Text;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

public sealed class BotUser {
    public long id {get;set;}
    public bool is_bot {get;set;}
    public string type {get;set;}
    public string username {get;set;}
}
public sealed class BotMessage {
    public long date {get;set;}
    public BotUser chat {get;set;}
    public BotUser from {get;set;}
    public string text {get;set;}
    public object forward_origin {get;set;}
}
public sealed class BotUpdate {
    public long update_id {get;set;}
    public BotMessage message {get;set;}
}
public sealed class BotResult<T> {
    public bool ok {get;set;}
    public T result {get;set;}
}
sealed class BotFailure:Exception {
    public readonly int Status;
    public BotFailure(int status){Status=status;}
}
static class GuardNetwork {
    // No redirects: the bot token is part of Telegram's HTTPS endpoint.
    static readonly HttpClient http=new HttpClient(new HttpClientHandler{
        AllowAutoRedirect=false,UseCookies=false,MaxConnectionsPerServer=6
    }){Timeout=TimeSpan.FromSeconds(32),MaxResponseContentBufferSize=1024*1024};
    public static long UnixNow(){return DateTimeOffset.UtcNow.ToUnixTimeSeconds();}
    static async Task<byte[]> Post(string token,string action,HttpContent body,int seconds,CancellationToken ct){
        if(!GuardSettings.TokenOK(token))throw new BotFailure(401);
        using(body)
        using(var limit=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            limit.CancelAfter(seconds*1000);
            using(var response=await http.PostAsync("https://api.telegram.org/bot"+token+"/"+action,body,limit.Token)){
                if(!response.IsSuccessStatusCode)throw new BotFailure((int)response.StatusCode);
                return await response.Content.ReadAsByteArrayAsync();
            }
        }
    }
    internal static T Parse<T>(byte[] data){
        using(var m=new MemoryStream(data)){
            var reply=(BotResult<T>)new DataContractJsonSerializer(typeof(BotResult<T>)).ReadObject(m);
            if(reply==null || !reply.ok)throw new BotFailure(0);
            return reply.result;
        }
    }
    public static async Task<string> Identify(string token,CancellationToken ct){
        var bot=Parse<BotUser>(await Post(token,"getMe",new StringContent(""),10,ct));
        if(!bot.is_bot || String.IsNullOrEmpty(bot.username))throw new BotFailure(401);
        return "@"+bot.username;
    }
    public static async Task<BotUpdate[]> Poll(string token,long offset,CancellationToken ct){
        var body=new FormUrlEncodedContent(new Dictionary<string,string>{
            {"offset",offset.ToString()},{"timeout","18"},{"limit","20"},{"allowed_updates","[\"message\"]"}});
        return Parse<BotUpdate[]>(await Post(token,"getUpdates",body,28,ct));
    }
    const string Keyboard="{\"keyboard\":[[\"وضعیت\",\"فعال‌سازی\",\"خاموش کردن\"],[\"نمودار\",\"تاریخچه\",\"گزارش\"],[\"حساسیت\",\"تست هشدار\",\"راهنما\"]],\"resize_keyboard\":true}";
    public static async Task Send(GuardSettings s,string text,CancellationToken ct){
        var body=new FormUrlEncodedContent(new Dictionary<string,string>{
            {"chat_id",s.Owner.ToString()},{"text",text},
            {"reply_markup",s.Remote?Keyboard:"{\"remove_keyboard\":true}"}});
        Parse<BotMessage>(await Post(s.Token,"sendMessage",body,9,ct));
    }
    public static async Task Chart(GuardSettings s,int[] samples,CancellationToken ct){
        var body=new MultipartFormDataContent();
        body.Add(new StringContent(s.Owner.ToString()),"chat_id");
        body.Add(new StringContent("آخرین نمونه‌های سیگنال وای‌فای · حداکثر یک دقیقه"),"caption");
        body.Add(new ByteArrayContent(Plot(samples)),"photo","signal.png");
        Parse<BotMessage>(await Post(s.Token,"sendPhoto",body,15,ct));
    }
    internal static byte[] Plot(int[] samples){
        using(var image=new Bitmap(920,380))
        using(var g=Graphics.FromImage(image))
        using(var label=new Font("Segoe UI",15))
        using(var grid=new Pen(Color.FromArgb(44,56,76),1))
        using(var line=new Pen(Color.FromArgb(69,211,239),3))
        using(var ms=new MemoryStream()){
            g.Clear(Color.FromArgb(9,14,26));g.SmoothingMode=SmoothingMode.AntiAlias;
            g.DrawString("ASTRA    /    RSSI   (dBm)",label,Brushes.White,32,22);
            int lo=0,hi=-110;
            foreach(int x in samples){lo=Math.Min(lo,x);hi=Math.Max(hi,x);}
            lo-=2;hi+=2;
            for(int i=0;i<=4;i++){
                int y=90+60*i;
                g.DrawLine(grid,90,y,880,y);
                g.DrawString((hi-i*(hi-lo)/4.0).ToString("0.#"),label,Brushes.LightSteelBlue,18,y-14);
            }
            PointF[] points=new PointF[samples.Length];
            for(int i=0;i<samples.Length;i++)
                points[i]=new PointF(90+790f*i/Math.Max(1,samples.Length-1),90+240f*(hi-samples[i])/(hi-lo));
            if(points.Length>1)g.DrawLines(line,points);
            image.Save(ms,ImageFormat.Png);return ms.ToArray();
        }
    }
    public static Task Email(GuardSettings s,string text,CancellationToken ct){
        return Task.Run(()=>{
            ct.ThrowIfCancellationRequested();
            using(var smtp=new SmtpClient("smtp.gmail.com",587))
            using(var msg=new MailMessage(s.Sender,s.Recipient,"Astra | نگهبان",text)){
                msg.SubjectEncoding=msg.BodyEncoding=Encoding.UTF8;
                smtp.EnableSsl=true;smtp.UseDefaultCredentials=false;
                smtp.Credentials=new NetworkCredential(s.Sender,s.Password);
                smtp.Timeout=15000;smtp.DeliveryMethod=SmtpDeliveryMethod.Network;
                smtp.Send(msg);
            }
        },ct);
    }
    // Keep the routing decision independently testable without network credentials.
    internal static async Task<string> Deliver(GuardSettings s,string text,CancellationToken ct,
        Func<GuardSettings,string,CancellationToken,Task> telegram,
        Func<GuardSettings,string,CancellationToken,Task> email){
        if(s.Telegram){
            try{await telegram(s,text,ct);return "تلگرام";}catch(Exception){ct.ThrowIfCancellationRequested();}
        }
        if(s.Mail){
            try{await email(s,text,ct);return s.Telegram?"ایمیل پشتیبان":"ایمیل";}catch(Exception){ct.ThrowIfCancellationRequested();}
        }
        return null;
    }
    public static string Failure(Exception ex){
        var b=ex as BotFailure;
        if(b!=null)switch(b.Status){
            case 401:case 404:return "توکن ربات معتبر نیست.";
            case 409:return "این ربات در برنامهٔ دیگری استفاده می‌شود. ربات اختصاصی بسازید.";
            case 403:return "ربات نمی‌تواند پیام بفرستد. گفت‌وگو را بررسی کنید.";
            case 429:return "تلگرام موقتاً تعداد درخواست‌ها را محدود کرده است.";
        }
        if(ex is SmtpException)return "ارسال ایمیل ناموفق بود. اتصال و رمز برنامه را بررسی کنید.";
        return "ارتباط با تلگرام برقرار نشد. اتصال دستگاه را بررسی کنید.";
    }
}
