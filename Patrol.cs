using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pop {
    static string PatrolTask=Product+" Patrol "+Sid;
    static int PatrolMode(){
        using(var p=Registry.CurrentUser.OpenSubKey(State))return p==null?-1:(int)p.GetValue("PatrolMode",-1);
    }
    static void PatrolError(Exception e){
        try{using(var p=Registry.CurrentUser.OpenSubKey(State,true))if(p!=null)p.SetValue("PatrolError",e.Message);}catch{}
    }
    static string Digest(string s){
        using(var h=System.Security.Cryptography.SHA256.Create())
            return Convert.ToBase64String(h.ComputeHash(Encoding.UTF8.GetBytes(s)));
    }
    [DllImport("advapi32.dll")]
    static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle key,bool subtree,uint flags,Microsoft.Win32.SafeHandles.SafeWaitHandle signal,bool async);
    class PatrolSources:IDisposable {
        public AutoResetEvent Signal=new AutoResetEvent(false);
        public List<KeyValuePair<string,RegistryKey>> Keys=new List<KeyValuePair<string,RegistryKey>>();
        public Dictionary<string,string> Folders=new Dictionary<string,string>();
        List<FileSystemWatcher> watchers=new List<FileSystemWatcher>();
        void Wake(){try{Signal.Set();}catch(ObjectDisposedException){}}
        public void Open(bool watch){
#if TEST
            if(Registry.GetValue(@"HKEY_CURRENT_USER\"+State,"TestReadLive",null)==null){
            AddKey("Personal",Registry.CurrentUser,Shell);
            Folders.Add("Startup",Dir);
            }else
#endif
            {
            const string run=@"Software\Microsoft\Windows\CurrentVersion\Run";
            AddKey("Personal",Registry.CurrentUser,run);
            AddKey("All users",Registry.LocalMachine,run);
            if(Environment.Is64BitOperatingSystem)AddKey("32-bit",Registry.LocalMachine,@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run");
            Folders.Add("Startup",Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            Folders.Add("Shared",Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup));
            }
            if(!watch)return;
            foreach(string path in Folders.Values){
                var w=new FileSystemWatcher(path);
                watchers.Add(w);
                FileSystemEventHandler changed=(s,e)=>Wake();
                w.Created+=changed;w.Deleted+=changed;w.Changed+=changed;
                w.Renamed+=(s,e)=>Wake();w.Error+=(s,e)=>Wake();
                w.EnableRaisingEvents=true;
            }
            foreach(var pair in Keys){
                int rc=RegNotifyChangeKeyValue(pair.Value.Handle,false,4,Signal.SafeWaitHandle,true);
                if(rc!=0)throw new System.ComponentModel.Win32Exception(rc);
            }
        }
        void AddKey(string label,RegistryKey root,string path){
            var k=root.OpenSubKey(path);
            if(k!=null)Keys.Add(new KeyValuePair<string,RegistryKey>(label,k));
        }
        public Dictionary<string,string> ReadEntries(){
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            foreach(var pair in Keys)foreach(string name in pair.Value.GetValueNames()){
                string command=pair.Value.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                if(command!=null)result[pair.Key+" / "+name.Replace('\n',' ').Replace('\r',' ')]=Digest(command);
            }
            foreach(var pair in Folders)foreach(var file in new DirectoryInfo(pair.Value).EnumerateFiles()){
                if(!CI.Equals(file.Name,"desktop.ini"))result[pair.Key+" / "+file.Name]=Digest(file.Length+" "+file.LastWriteTimeUtc.Ticks);
            }
            return result;
        }
        public void Dispose(){
            foreach(var w in watchers)w.Dispose();
            foreach(var pair in Keys)pair.Value.Dispose();
            Signal.Dispose();
        }
    }
    static string[] PatrolList(RegistryKey p,string name){return p.GetValue(name) as string[]??new string[0];}
    static string[] Scan(PatrolSources sources){
        using(var gate=new Mutex(false,@"Local\"+Product+"PatrolScan"+Sid)){
            try{if(!gate.WaitOne(5000))throw new Exception("Patrol is busy. Try again.");}catch(AbandonedMutexException){}
            try{
                using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
                    if(p==null)throw new Exception("Save a patrol mode first.");
                    var now=sources.ReadEntries();
                    var previous=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
                    foreach(var row in PatrolList(p,"PatrolBaseline"))if(row.Length>=44)previous[row.Substring(44)]=row.Substring(0,44);
                    var delta=new List<string>();
                    if(p.GetValue("PatrolBaseline")!=null){
                        foreach(var item in now){
                            string old;
                            if(!previous.TryGetValue(item.Key,out old))delta.Add("Added   "+item.Key);
                            else if(old!=item.Value)delta.Add("Changed   "+item.Key);
                        }
                        foreach(string name in previous.Keys)if(!now.ContainsKey(name))delta.Add("Removed   "+name);
                    }
                    string stamp=DateTime.Now.ToString("MMM d, HH:mm:ss");
                    if(delta.Count>0){
                        RecordActivity("Startup",delta.ToArray());
                        p.SetValue("PatrolLog",delta.Select(d=>stamp+"   "+d).Concat(PatrolList(p,"PatrolLog")).Take(100).ToArray(),RegistryValueKind.MultiString);
                    }
                    p.SetValue("PatrolBaseline",now.Select(x=>x.Value+x.Key).ToArray(),RegistryValueKind.MultiString);
                    p.SetValue("PatrolLast",stamp);p.DeleteValue("PatrolError",false);
                    return delta.ToArray();
                }
            }finally{gate.ReleaseMutex();}
        }
    }
    static string[] CheckOnce(){
        using(var src=new PatrolSources()){src.Open(false);return Scan(src);}
    }
    static void WaitForPatrolChange(AutoResetEvent startup,WaitHandle stop,Action<string> alert){
        // Watch the parent as Explorer can replace the entire ShellNew key.
#if TEST
        string path=Shell;
#else
        string path=Shell.Substring(0,Shell.LastIndexOf('\\'));
#endif
        while(true){
            using(var changed=new AutoResetEvent(false))
            using(var key=Registry.CurrentUser.OpenSubKey(path)){
                if(key==null){WaitHandle.WaitAny(new WaitHandle[]{startup,stop});return;}
                int rc=RegNotifyChangeKeyValue(key.Handle,true,5,changed.SafeWaitHandle,true);
                if(rc!=0){PatrolError(new System.ComponentModel.Win32Exception(rc));WaitHandle.WaitAny(new WaitHandle[]{startup,stop});return;}
                // Arm first so a second rebuild during the repair cannot be missed.
                try{ReapplySavedNewMenu(true,"Standing guard",alert);}catch(Exception ex){PatrolError(ex);}
                if(WaitHandle.WaitAny(new WaitHandle[]{startup,changed,stop})!=1)return;
                if(stop.WaitOne(450))return;
            }
        }
    }
    static int RunPatrol(){
        int mode=PatrolMode();
        if(mode==2)return RunGuard();
        if(mode!=1)return 0;
        var changes=CheckOnce();
        using(var p=Registry.CurrentUser.OpenSubKey(State)){
            if(p==null||changes.Length==0||(int)p.GetValue("PatrolAlerts",0)!=1)return 0;
        }
        using(var pic=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
        using(var icon=new NotifyIcon{Icon=pic,Text="Poptart Patrol"})
        using(var timer=new System.Windows.Forms.Timer{Interval=5000}){
            icon.Visible=true;
            icon.ShowBalloonTip(5000,"Poptart Patrol",AlertMessage(changes),ToolTipIcon.Info);
            timer.Tick+=(s,e)=>Application.ExitThread();
            timer.Start();
            Application.Run();
        }
        return 0;
    }
    static void SetPatrol(int mode,bool alerts){
        int old=PatrolMode();
        using(var p=Registry.CurrentUser.CreateSubKey(State)){
            int prior=(int)p.GetValue("PatrolAlerts",0);
            CheckOnce();
            try{
                Schedule(mode==0?0:10,mode);
                p.SetValue("PatrolMode",mode);p.SetValue("PatrolAlerts",alerts?1:0);
                if(mode==2)FindTask(Root(),PatrolTask).Run(null);
                if(old!=mode)RecordActivity("Patrol","Mode set to "+new[]{"Sleeping","On patrol","Standing guard"}[mode]+".");
                if(prior!=(alerts?1:0))RecordActivity("Patrol",alerts?"Notifications enabled.":"Notifications disabled.");
            }catch{
                p.SetValue("PatrolMode",old);p.SetValue("PatrolAlerts",prior);
                Schedule(old<=0?0:10,Math.Max(0,old));
                if(old==2)FindTask(Root(),PatrolTask).Run(null);
                throw;
            }
        }
    }
    Button patrolButton;
    void OpenCheck(){
        try{if(PatrolMode()>=0 && CheckOnce().Length>0)patrolButton.Text="Poptart Patrol •";}
        catch(Exception e){PatrolError(e);patrolButton.Text="Poptart Patrol !";}
    }
    Form PatrolDialog(){
        var d=new Form{Text=Brand,Icon=Icon,ClientSize=new Size(542,594),FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,ForeColor=Ink,Font=new Font("Segoe UI",10),
            MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false};
        d.Controls.Add(new Label{Text="Poptart Patrol",Font=new Font("Segoe UI",16,FontStyle.Bold),Bounds=new Rectangle(20,13,335,36)});
        d.Controls.Add(new Label{Text="Watch startup entries. Standing guard also restores your New menu choices after a rebuild if sign-in cleanup is on.",ForeColor=Muted,Bounds=new Rectangle(23,52,500,49)});
        var choices=new[]{"Sleeping","On patrol","Standing guard"};
        var hints=new[]{"Check only when you open Poptart.","Also check once at sign-in, then exit.","Stay active with a Poptart tray icon."};
        var modes=new RadioButton[3];
        int current=PatrolMode();
        for(int i=0;i<3;i++){
            modes[i]=new RadioButton{Text=choices[i],Font=new Font("Segoe UI",10,FontStyle.Bold),Bounds=new Rectangle(24,105+i*33,152,30),Checked=i==(current<0?1:current)};
            d.Controls.Add(modes[i]);
            d.Controls.Add(new Label{Text=hints[i],Bounds=new Rectangle(181,110+i*33,353,25),ForeColor=Muted});
        }
        var alerts=new CheckBox{Text="Notify me about startup changes and guard repairs",Bounds=new Rectangle(24,208,498,29),Enabled=current!=0};
        using(var p=Registry.CurrentUser.OpenSubKey(State))alerts.Checked=p!=null&&(int)p.GetValue("PatrolAlerts",0)==1;
        modes[0].CheckedChanged+=(s,e)=>alerts.Enabled=!modes[0].Checked;
        d.Controls.Add(alerts);
        var tabs=new TabControl{Bounds=new Rectangle(22,252,498,206)};
        var history=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false,BorderStyle=BorderStyle.None};
        var entries=new ListBox{Dock=DockStyle.Fill,HorizontalScrollbar=true,IntegralHeight=false,BorderStyle=BorderStyle.None};
        tabs.TabPages.Add("Recent changes");tabs.TabPages.Add("Startup entries");
        tabs.TabPages[0].Controls.Add(history);tabs.TabPages[1].Controls.Add(entries);d.Controls.Add(tabs);
        var status=new Label{Bounds=new Rectangle(23,468,495,56),ForeColor=Muted};
        d.Controls.Add(status);
        string patrolStatus="";
        Action refresh=()=>{
            history.Items.Clear();entries.Items.Clear();
            using(var p=Registry.CurrentUser.OpenSubKey(State)){
                if(p!=null){
                    history.Items.AddRange(PatrolList(p,"PatrolLog"));
                }
                int mode=PatrolMode();
                patrolStatus=mode<0?"Choose Save mode to start tracking. No background check is enabled yet.":
                    (p.GetValue("PatrolError") as string??choices[mode]+"   •   Last checked "+p.GetValue("PatrolLast"));
                if(history.Items.Count==0)history.Items.Add("No changes recorded yet.");
            }
            var apps=new StartupInventory();apps.Read(false);
            entries.DisplayMember="Summary";
            entries.Items.AddRange(apps.Rows.OrderByDescending(x=>x.Editable).ThenBy(x=>x.Name).ToArray());
            status.Text=tabs.SelectedIndex==0?patrolStatus:"Double-click an app to manage it. Choose Manage startup to see hidden files and scheduled tasks.";
        };
        Func<string,int,int,Button> button=(text,x,width)=>{
            var b=new Button{Text=text,Bounds=new Rectangle(x,531,width,42),Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,BackColor=Color.White,ForeColor=Purple};
            d.Controls.Add(b);return b;
        };
        var manage=button("Manage startup…",22,198);
        var scan=button("Check now",231,126);
        var save=button("Save mode",368,152);save.BackColor=Purple;save.ForeColor=Color.White;
        var log=button("Activity log…",374,146);log.Top=12;log.Height=36;
        log.BringToFront();
        log.Click+=(s,e)=>{using(var activity=ActivityDialog())activity.ShowDialog(d);refresh();};
        tabs.SelectedIndexChanged+=(s,e)=>refresh();
        manage.Click+=(s,e)=>{
            var entry=entries.SelectedItem as StartupRow;
            try{using(var manager=StartupManager(tabs.SelectedIndex==1&&entry!=null?entry.Id:null))manager.ShowDialog(d);refresh();}
            catch(Exception ex){Error(ex);}
        };
        entries.DoubleClick+=(s,e)=>manage.PerformClick();
        scan.Click+=(s,e)=>{try{using(Registry.CurrentUser.CreateSubKey(State)){}CheckOnce();refresh();tabs.SelectedIndex=1;}catch(Exception ex){Error(ex);}};
        save.Click+=(s,e)=>{try{SetPatrol(Array.FindIndex(modes,m=>m.Checked),alerts.Checked);refresh();}catch(Exception ex){Error(ex);}};
        refresh();return d;
    }
#if TEST
    static void TestPatrol(RegistryKey fixture){
        Check(PatrolMode()==-1,"initial mode");
        SetPatrol(0,false);
        Check(FindTask(Root(),PatrolTask)==null,"sleeping");
        fixture.SetValue("Sample app","first");
        Check(CheckOnce().Single().Contains("Added"),"added");
        fixture.SetValue("Sample app","second");
        Check(CheckOnce().Single().Contains("Changed"),"changed");
        fixture.DeleteValue("Sample app");
        Check(CheckOnce().Single().Contains("Removed"),"removed");
        SetPatrol(1,false);
        dynamic task=FindTask(Root(),PatrolTask);
        Check(task.Definition.Actions.Item(1).Arguments=="--patrol","scheduled action");
        var sw=Stopwatch.StartNew();
        task.Run(null);
        Thread.Sleep(250);
        while(task.GetInstances(0).Count>0 && sw.ElapsedMilliseconds<10000)Thread.Sleep(50);
        Check(task.GetInstances(0).Count==0 && task.LastTaskResult==0,"one shot");
        File.WriteAllText("patrol-test.txt","Task start through exit incl scheduler and sampling "+sw.ElapsedMilliseconds+" ms\n");
        SetPatrol(2,false);
        Thread.Sleep(1500);
        using(var meta=Registry.CurrentUser.OpenSubKey(State)){
            Check((string)meta.GetValue("TestTray")==Brand+" - Standing guard","tray registered with alerts off");
        }
        File.Copy(Path.Combine(Dir,"tray-preview.png"),"tray-preview.png",true);
        using(var proc=Process.GetProcessesByName(Product).Single()){
            var cpu=proc.TotalProcessorTime;
            Thread.Sleep(5000);
            proc.Refresh();
            File.AppendAllText("patrol-test.txt","Private bytes "+proc.PrivateMemorySize64+" working set "+proc.WorkingSet64+" CPU ms over 5 seconds "+(proc.TotalProcessorTime-cpu).TotalMilliseconds+"\n");
            fixture.SetValue("Sample editor","test");
            WaitChange("Sample editor");
            string path=Path.Combine(Dir,"Example player.lnk");
            File.WriteAllText(path,"test");
            WaitChange("Example player");
            using(var ui=new Pop(true))using(var d=ui.PatrolDialog()){
                d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-4000,-4000);d.Show();d.Refresh();
                using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("patrol-preview.png");}
                d.Close();
            }
            SetPatrol(0,false);
            Check(proc.WaitForExit(4000),"guard exit");
            using(var meta=Registry.CurrentUser.OpenSubKey(State))Check(meta.GetValue("TestTray")==null,"tray removed after guard exit");
            File.Delete(path);fixture.DeleteValue("Sample editor");
        }
        Check(FindTask(Root(),PatrolTask)==null,"task removed");
        using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
            p.SetValue("TestReadLive",1);
            p.DeleteValue("PatrolBaseline");
            p.DeleteValue("PatrolLast");
            SetPatrol(1,false);
            p.DeleteValue("PatrolLast");
            dynamic live=FindTask(Root(),PatrolTask);
            sw.Restart();live.Run(null);
            while((p.GetValue("PatrolLast")==null||live.GetInstances(0).Count>0)&&sw.ElapsedMilliseconds<10000)Thread.Sleep(20);
            Check(p.GetValue("PatrolLast")!=null&&live.LastTaskResult==0,"read-only one shot");
            File.AppendAllText("patrol-test.txt","Live sources "+PatrolList(p,"PatrolBaseline").Length+" entries. Scheduler to exit "+sw.ElapsedMilliseconds+" ms\n");
            SetPatrol(2,false);
            Thread.Sleep(1600);
            using(var proc=Process.GetProcessesByName(Product).Single()){
                var cpu=proc.TotalProcessorTime;
                Thread.Sleep(10000);
                proc.Refresh();
                File.AppendAllText("patrol-test.txt","Live private bytes "+proc.PrivateMemorySize64+" working set "+proc.WorkingSet64+" CPU ms over 10 seconds "+(proc.TotalProcessorTime-cpu).TotalMilliseconds+"\n");
            }
            SetPatrol(0,false);
            File.Delete(Path.Combine(Dir,"tray-preview.png"));
            p.DeleteValue("TestReadLive");p.DeleteValue("PatrolBaseline");
        }
    }
    static void WaitChange(string name){
        using(var p=Registry.CurrentUser.OpenSubKey(State)){
            for(int i=0;i<50;i++){
                if(PatrolList(p,"PatrolLog").Any(x=>x.Contains(name)))return;
                Thread.Sleep(100);
            }
            throw new Exception("No notification for "+name+" "+p.GetValue("PatrolError"));
        }
    }
#endif
}
