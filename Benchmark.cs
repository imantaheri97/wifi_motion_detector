// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
class Benchmark {
    static void Main(){
        using(var wave=new Waves()){
            foreach(int w in new[]{1000,2560}){
                using(var target=new Bitmap(w,w==1000?700:1440))
                using(var g=Graphics.FromImage(target)){
                    wave.Reset();
                    double[] times=new double[120];
                    var watch=Stopwatch.StartNew();
                    for(int i=-5;i<times.Length;i++){
                        double start=watch.Elapsed.TotalMilliseconds;
                        g.Clear(Color.Black);
                        if(i==0||i==42||i==84)wave.Launch(i/60.0,1);
                        var frame=wave.Render(i/60.0,(i%42)/60.0,(i%42)/60.0,1);
                        Waves.Draw(g,frame,0,0,w,w*380/1080);
                        g.Flush();
                        if(i>=0)times[i]=watch.Elapsed.TotalMilliseconds-start;
                    }
                    Array.Sort(times);Console.WriteLine("{0} width: mean {1:F2}, p95 {2:F2}, max {3:F2} ms",w,times.Average(),times[113],times.Last());
                }
            }
        }
    }
}
