// SPDX-License-Identifier: MIT
using System;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
class Demo {
    [STAThread] static int Main(string[] args){
        using(var wave=new Aurora(Stopwatch.StartNew())){
            wave.Size=new Size(1920,1080);
            if(args.Length>2){
                wave.Size=new Size(int.Parse(args[0]),int.Parse(args[1]));
                wave.stills=Array.ConvertAll(args.Skip(2).ToArray(),int.Parse);
            }
            wave.output=Console.OpenStandardOutput();
            var handle=wave.Handle;
            while(!wave.complete && !wave.failed){
                Application.DoEvents();System.Threading.Thread.Sleep(5);
            }
            if(wave.failed){Console.Error.WriteLine(wave.message);return 1;}
            return 0;
        }
    }
}
