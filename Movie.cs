using System;
using System.Drawing;
using System.Diagnostics;
using System.Windows.Forms;
class Demo {
    [STAThread] static int Main(){
        using(var wave=new Aurora(Stopwatch.StartNew())){
            wave.Size=new Size(1280,720);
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
