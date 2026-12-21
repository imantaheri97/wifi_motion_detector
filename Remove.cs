// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class RemoveAstra {
    [STAThread] static void Main(){
        try{
            Process.Start(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x {A236C0C0-51AD-426E-8FC1-42E5A90C6ADA} /norestart");
        }catch(Exception ex){MessageBox.Show(ex.Message,"آسترا");}
    }
}
