// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class RemoveAstra {
    [STAThread] static void Main(){
        try{
            Process.Start(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x {2E51F98C-1307-475B-885B-77F562DB7406} /norestart");
        }catch(Exception ex){MessageBox.Show(ex.Message,"آسترا");}
    }
}
