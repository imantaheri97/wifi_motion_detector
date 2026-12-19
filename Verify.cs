// SPDX-License-Identifier: MIT
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Reflection;
class Verify {
    [STAThread] static int Main(string[] args) {
        var app=Assembly.LoadFrom(args.Length>0?args[0]:"Astra.exe").GetType("Astra");
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        Application.EnableVisualStyles();
        app.GetMethod("Assets",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,null);
        using(var f=(Form)Activator.CreateInstance(app)){
            for(int i=0;i<160;i++)app.GetMethod("AcceptSignal",flags).Invoke(f,new object[]{-52});
            using(var a=new Bitmap(f.Width,f.Height))
            using(var b=new Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(a,new Rectangle(Point.Empty,a.Size));
                System.Threading.Thread.Sleep(650);
                f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));
                int diff=0, fixedDiff=0;
                for(int y=140;y<600;y++)for(int x=60;x<960;x++){
                    if(a.GetPixel(x,y)!=b.GetPixel(x,y)){
                        if(y<380)diff++;
                        if(y>500)fixedDiff++;
                    }
                }
                Console.WriteLine("Fixed -52 dBm, 650 ms apart. Animation pixels changed: {0}, status panel pixels changed: {1}",diff,fixedDiff);
                return diff>500 && fixedDiff==0?0:1;
            }
        }
    }
}

