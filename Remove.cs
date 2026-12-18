using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class RemoveAstra {
    [STAThread] static void Main(){
        try{
            Process.Start(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x {1073DF28-AC61-4B36-9919-96AB02FA203D} /norestart");
        }catch(Exception ex){MessageBox.Show(ex.Message,"آسترا");}
    }
}
