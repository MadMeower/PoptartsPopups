using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Pop
{
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    static readonly string ExplorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
    static int DesktopPid()
    {
        int pid;
        var window = GetShellWindow();
        return window != IntPtr.Zero && GetWindowThreadProcessId(window, out pid) != 0 ? pid : 0;
    }
    static bool IsDesktop(Process shell)
    {
        using(var self = Process.GetCurrentProcess())
            return shell.SessionId == self.SessionId && shell.Id == DesktopPid()
                && CI.Equals(shell.MainModule.FileName, ExplorerPath);
    }
    static bool DesktopReady(int previous)
    {
        int pid=DesktopPid();
        if(pid==0 || pid==previous)return false;
        try { using(var p=Process.GetProcessById(pid))return IsDesktop(p) && p.Responding; }
        catch(ArgumentException){return false;}
        catch(InvalidOperationException){return false;}
    }
    static void RestartDesktop()
    {
        int pid=DesktopPid();
        if(pid==0)throw new Exception("Windows Explorer is unavailable. Try again in a moment.");
        using(var shell=Process.GetProcessById(pid))
        {
            if(!IsDesktop(shell))throw new Exception("Could not verify the Explorer process for this desktop.");
            shell.Kill();
            if(!shell.WaitForExit(5000))throw new Exception("Explorer is still closing. Wait before trying again.");
        }
        // Give Windows time to start its own replacement before launching one.
        for(int i=0;i<60;i++){
            Thread.Sleep(250);
            if(DesktopReady(pid))return;
            if(i==19 && DesktopPid()==0)
                using(Process.Start(new ProcessStartInfo(ExplorerPath){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(ExplorerPath)})){}
        }
        throw new Exception("Could not confirm that Explorer restarted. If the taskbar is missing, open Task Manager with Ctrl+Shift+Esc and run explorer.exe.");
    }

    Button restartButton;
    bool restarting;
    const string Reminder="Apply pending changes first.\nRestart Explorer once when you’re done.";
    void BuildRestartBar()
    {
        var footer=Put(new Panel(),0,582,482,76,"",9);
        footer.BackColor=Color.FromArgb(244,242,253);
        var tip=new Label{Bounds=new Rectangle(20,6,281,64),Text=Reminder,
            TextAlign=ContentAlignment.MiddleLeft,ForeColor=Ink,Font=new Font("Segoe UI",9.5f)};
        restartButton=new Button{Bounds=new Rectangle(304,17,158,42),Text="Restart Explorer",
            FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,BackColor=Color.White,ForeColor=Purple,
            Font=new Font("Segoe UI",10,FontStyle.Bold)};
        restartButton.FlatAppearance.BorderColor=Color.FromArgb(185,173,238);
        footer.Controls.Add(tip);
        footer.Controls.Add(restartButton);
        FormClosing+=(o,e)=>{if(restarting && e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
        restartButton.Click+=async (o,e)=>{
            if(restarting)return;
#if TEST
            if(!simulateYes)return;
            simulatedRestarts++;
#else
            if(MessageBox.Show(this,
                "Restart Windows Explorer now?\n\nRestarting won’t save pending choices.\n\nWait for file transfers to finish. Open folders may close, and the taskbar will briefly disappear.",
                Brand,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
#endif
            restarting=true;
            Enabled=false;
            tip.Text="Restarting Windows Explorer…";
            try{
#if TEST
                await Task.FromResult(0);
#else
                await Task.Run((Action)RestartDesktop);
#endif
                tip.Text="Checking your saved New menu choices…";
                // Explorer can rebuild Classes after its desktop becomes responsive.
                bool checkAgain;
                try { checkAgain=ReapplySavedNewMenu(); }
                catch(Exception) { checkAgain=true; } // Classes may not be available yet.
                if(checkAgain){
#if !TEST
                    await Task.Delay(5000);
#endif
                    try { ReapplySavedNewMenu(); }
                    catch(Exception ex){throw new Exception("Explorer restarted, but New menu cleanup failed. "+ex.Message,ex);}
                }
#if !TEST
                Enabled=true;
                restartSuggested=false;
                MessageBox.Show(this,"Windows Explorer restarted. Reopen the menu to check your changes.",Brand,MessageBoxButtons.OK,MessageBoxIcon.Information);
#endif
            }catch(Exception ex){Enabled=true;Error(ex);}
            finally{tip.Text=Reminder;Enabled=true;restarting=false;UpdatePending();if(activePage==9)UpdateOverview();}
        };
    }
#if TEST
    bool simulateYes;
    int simulatedRestarts;
#endif
}

