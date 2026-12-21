// SPDX-License-Identifier: MIT
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

static class GuardTests {
    static void Check(bool valid,string name){
        if(!valid)throw new InvalidOperationException(name);
    }
    // Deterministic clock, invented readings and in-memory network substitutes.
    public static void Run(){
        int alerts=0,notes=0;
        var g=new GuardEngine();
        var s=new GuardSettings();
        g.Notice=(text,motion)=>{if(motion)alerts++;else notes++;};
        g.Arm(10,1);g.Arm(90,30);
        Check(g.Wave(20,true)==WaveState.Exit && g.Wave(20,false)==WaveState.Offline,"countdown colors");
        Check(g.Delay==5&&g.Deadline==310&&g.Left(10)==300,"minimum exit");
        for(int i=0;i<3000;i++){
            double t=10+i*.1;g.Tick(t,true,true,s);g.Motion(t,-50,10,s);
        }
        Check(!g.Watching&&alerts==0&&notes==0&&g.Left(309.99)==1,"exit must be quiet");
        g.Tick(310,true,true,s);
        Check(g.Wave(310,true)==WaveState.Armed,"armed color");
        Check(g.Watching&&g.Left(310)==0&&notes==1,"activation");
        g.Motion(310,-53,2,s);g.Motion(314,-51,2,s);
        Check(alerts==0,"old events expired");
        Check(g.Wave(314,true)==WaveState.Armed,"unconfirmed motion keeps armed background");
        g.Motion(314.8,-53,2,s);g.Motion(315.7,-51,2,s);
        Check(alerts==1,"balanced and cooldown");
        Check(g.Wave(315.7,true)==WaveState.Alarm && g.Wave(317,true)==WaveState.Armed,"alarm and recovery");
        g.Motion(338,-54,3,s);g.Motion(345,-56,2,s);
        Check(alerts==2,"reminder");
        g.Tick(376,true,true,s);g.Tick(377,true,true,s);
        Check(notes==2,"one end message");
        g.Motion(378,-50,6,s);Check(alerts==3,"large step");
        g.Tick(379,false,false,s);g.Tick(386,false,false,s);g.Motion(390,-65,15,s);
        Check(!g.Watching&&g.Lost&&alerts==3&&notes==3,"disconnect");
        g.Tick(392,false,true,s);Check(!g.Watching,"recalibration");
        g.Tick(401,true,true,s);Check(g.Watching&&notes==4,"recovery");
        g.Disarm();g.Tick(420,true,true,s);g.Motion(420,-55,8,s);Check(alerts==3,"disarm");
        Check(g.Wave(420,true)==WaveState.Normal,"disarmed color");
        var tint=new WaveTint();
        tint.Step(WaveState.Normal,0,0);tint.Step(WaveState.Armed,.016,.016);
        Check(tint.green>0 && tint.green<.1,"gradual transition");
        using(var renderer=new Waves()){
            int time=0;
            foreach(WaveState state in Enum.GetValues(typeof(WaveState))){
                renderer.State=state;
                var image=renderer.Render(++time,10,10,0);
                long r=0,green=0,b=0;
                for(int y=0;y<image.Height;y+=4)for(int x=0;x<image.Width;x+=4){
                    var p=image.GetPixel(x,y);r+=p.R-8;green+=p.G-10;b+=p.B-18;
                }
                Check(state==WaveState.Normal?b>green && green>r:
                      state==WaveState.Armed?green>b && b>r:
                      state==WaveState.Exit?r>green && green>b:
                      state==WaveState.Alarm?r>3*green:
                      Math.Abs(b-r)<.35*r,"software color "+state);
            }
        }
        s.Mode=2;g.Arm(420,8);g.Tick(900,true,true,s);
        g.Motion(900,-51,3,s);g.Motion(901,-54,3,s);Check(alerts==3,"conservative pair");
        g.Motion(902,-51,3,s);Check(alerts==4,"conservative group");
        g.ClearGroup();g.Motion(903,-61,10,s);Check(alerts==5,"conservative large");
        s.Mode=0;g.ClearGroup();g.Motion(904,-62,1,s);Check(alerts==6,"sensitive");
        var a=new GuardAccess();
        var code=a.Challenge(1).Split(' ').Last();
        Check(!a.Confirm(code,62),"expired code");
        code=a.Challenge(90).Split(' ').Last();
        Check(a.Confirm(code,91)&&!a.Confirm(code,92),"single use");
        string json=@"{""ok"":true,""result"":[{""update_id"":17,""message"":{""date"":50,""text"":""/arm"",""from"":{""id"":42,""is_bot"":false},""chat"":{""id"":42,""type"":""private""}}}]}";
        var msg=GuardNetwork.Parse<BotUpdate[]>(Encoding.UTF8.GetBytes(json))[0].message;
        Check(GuardAccess.Allowed(msg,42,48,55),"private owner");
        Check(!GuardAccess.Allowed(msg,43,48,55)&&!GuardAccess.Allowed(msg,42,51,55)
            &&!GuardAccess.Allowed(msg,42,1,140),"other users and stale commands");
        msg.chat.type="group";Check(!GuardAccess.Allowed(msg,42,48,55),"group");
        msg.chat.type="private";msg.from.is_bot=true;Check(!GuardAccess.Allowed(msg,42,48,55),"bot");
        msg.from.is_bot=false;msg.forward_origin=new object();Check(!GuardAccess.Allowed(msg,42,48,55),"forwarded");
        Check(!GuardSettings.TokenOK("../test")&&!GuardSettings.TokenOK(""),"invalid token");
        s.Mail=s.Telegram=true;
        int tg=0,mail=0;
        Func<GuardSettings,string,CancellationToken,Task> fallback=(o,t,c)=>{mail++;return Task.FromResult(1);};
        var ct=CancellationToken.None;
        Check(GuardNetwork.Deliver(s,"",ct,(o,t,c)=>{tg++;return Task.FromResult(1);},fallback).Result!=null
            &&tg==1&&mail==0,"primary only");
        Check(GuardNetwork.Deliver(s,"",ct,(o,t,c)=>{tg++;throw new IOException();},fallback).Result!=null
            &&mail==1,"email after Telegram error");
        s.Telegram=false;
        Check(GuardNetwork.Deliver(s,"",ct,null,fallback).Result!=null &&mail==2,"email only");
        Check(GuardNetwork.Deliver(s,"",ct,null,(o,t,c)=>{throw new IOException();}).Result==null,"both failed");
        var data=GuardNetwork.Plot(new[]{-48,-50,-50,-57});
        Check(data.Length>1000 && data[0]==137,"signal chart");
    }
    public static void Privacy(){
        var s=new GuardSettings{Minutes=17,Password=Guid.NewGuid().ToString("N")};
        var bytes=GuardSettings.Seal(s);
        var read=GuardSettings.Unseal(bytes);
        Check(read.Minutes==17 && read.Password==s.Password && !Encoding.UTF8.GetString(bytes).Contains(s.Password),"DPAPI");
    }
}
