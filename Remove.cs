// SPDX-License-Identifier: MIT
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
class RemoveAstra {
    [STAThread] static void Main(){
        try{
            Process.Start(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),"/x {9A9D8E38-A335-46E7-A431-F032DB57783F} /norestart");
        }catch(Exception ex){MessageBox.Show(ex.Message,"آسترا");}
    }
}
