using System;
using System.Diagnostics;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Security.Principal;
using System.Runtime.InteropServices;
[assembly: System.Reflection.AssemblyTitle("Poptart's Popups")]
[assembly: System.Reflection.AssemblyProduct("Poptart's Popups")]
[assembly: System.Reflection.AssemblyVersion("0.16.0.0")]
partial class Pop : Form
{
#if TEST
 const string Product="PopTart-LocalTest-731";
 const string Shell=@"Software\PopTart-LocalTest-731-Fixture";
#else
    const string Product = "PopTart";
    const string Shell = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Discardable\PostSetup\ShellNew";
#endif
    const string State = @"Software\" + Product;
    const string Uninst = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Product;
    static string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Product);
    static string Exe = Path.Combine(Dir, Product + ".exe");
    static string LegacyLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Product + ".lnk");
    static string Link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Display + ".lnk");
    static string Sid = WindowsIdentity.GetCurrent().User.Value;
    static string TaskName = Product + " New Menu " + Sid;
    static string[] ids = { ".gdoc", ".gsheet", ".gslides" };
    static string[] labels = { "Google Docs", "Google Sheets", "Google Slides" };
    static int Bit(string s) { int i = Array.FindIndex(ids, x => String.Equals(x, s, StringComparison.OrdinalIgnoreCase)); return i < 0 ? 0 : 1 << i; }
    static string[] Read(RegistryKey k)
    {
        var a = k == null ? null : k.GetValue("Classes") as string[];
        if (a == null || k.GetValueKind("Classes") != RegistryValueKind.MultiString) throw new Exception("Explorer's Classes list is unavailable. Open the New menu and try again.");
        return a;
    }
    static dynamic Root()
    {
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
        service.Connect(); return service.GetFolder("\\");
    }
    static dynamic FindTask(dynamic root, string name)
    {
        try { return root.GetTask(name); } catch (FileNotFoundException) { return null; } catch (COMException e) { if (e.HResult != unchecked((int)0x80070002)) throw; return null; }
    }
    static void Schedule(int seconds, int patrol=-1)
    {
        string name=patrol<0?TaskName:PatrolTask;
        dynamic root = Root(), old = FindTask(root, name);
        if (old != null && !String.Equals((string)old.Definition.Actions.Item(1).Path, Exe, StringComparison.OrdinalIgnoreCase)) throw new Exception("Task name already in use.");
        if(patrol>=0 && old!=null){
            if(old.Definition.Actions.Count!=1 || (string)old.Definition.Actions.Item(1).Arguments!="--patrol")throw new Exception("Patrol task name already in use.");
            if(old.GetInstances(0).Count>0){
                if(!SignalGuardStop())old.Stop(0);
                for(int i=0;i<50 && old.GetInstances(0).Count>0;i++) System.Threading.Thread.Sleep(100);
                if(old.GetInstances(0).Count>0)throw new Exception("Patrol is still closing. Try again.");
            }
        }
        if(seconds==0){if(old!=null)root.DeleteTask(name,0);return;}
        dynamic svc = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service")); svc.Connect();
        dynamic t = svc.NewTask(0);
        t.RegistrationInfo.Description = patrol>=0?"Check startup entries for changes.":"Hide selected entries in Explorer's New menu once after sign-in.";
        t.Principal.UserId = Sid; t.Principal.LogonType = 3; t.Principal.RunLevel = 0;
        t.Settings.DisallowStartIfOnBatteries = false; t.Settings.StopIfGoingOnBatteries = false;
        t.Settings.StartWhenAvailable = true; t.Settings.ExecutionTimeLimit = patrol==2?"PT0S":"PT2M";
        dynamic tr = t.Triggers.Create(9); tr.UserId = Sid; tr.Delay = "PT" + seconds + "S";
        dynamic a = t.Actions.Create(0); a.Path = Exe; a.Arguments = patrol>=0?"--patrol":"--clean"; a.WorkingDirectory = Dir;
        root.RegisterTaskDefinition(name, t, 6, Sid, null, 3, null);
    }
    static void Save(string[] hide, int delay)
    {
        WithMenuLock(delegate{
        using (var p = Registry.CurrentUser.CreateSubKey(State))
        {
            int old = (int)p.GetValue("Delay", 0);
            Schedule(delay);
            try { Clean(p, hide, false); Persist(p,"Hide",hide); p.SetValue("Delay", delay); }
            catch { Schedule(old); throw; }
        }
        return true;
        });
    }
    static void WriteApp(string path)
    {
        using (var source = typeof(Pop).Assembly.GetManifestResourceStream("PopTart.payload"))
        {
            if (source == null) { File.Copy(Application.ExecutablePath,path); return; }
            using (var output = new FileStream(path,FileMode.CreateNew,FileAccess.Write)) source.CopyTo(output);
        }
    }
    static void Install()
    {
        if (File.Exists(Exe) || File.Exists(Link) || File.Exists(LegacyLink) || Registry.CurrentUser.OpenSubKey(Uninst) != null) throw new Exception("Already installed or the name is in use. Check your Start menu.");
        Directory.CreateDirectory(Dir);
        WriteApp(Exe);
        try
        {
            dynamic w = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic shortcut = w.CreateShortcut(Link); shortcut.TargetPath = Exe; shortcut.WorkingDirectory = Dir; shortcut.Save();
            using (var p = Registry.CurrentUser.CreateSubKey(Uninst))
            {
                p.SetValue("DisplayName", Display); p.SetValue("DisplayVersion", "0.16.0"); p.SetValue("DisplayIcon", Exe);
                p.SetValue("UninstallString", "\"" + Exe + "\" --remove"); p.SetValue("NoModify", 1); p.SetValue("NoRepair", 1);
            }
        }
        catch { File.Delete(Link); File.Delete(Exe); Registry.CurrentUser.DeleteSubKey(Uninst, false); throw; }
    }
    static void Upgrade()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(Uninst,true))
        {
            if (key == null || ((string)key.GetValue("DisplayName") != Product && (string)key.GetValue("DisplayName") != Display))
                throw new Exception("Cannot verify the existing installation.");
            bool migrate = false;
            if(File.Exists(LegacyLink)){
                dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                migrate=CI.Equals((string)shell.CreateShortcut(LegacyLink).TargetPath,Exe);
                if(migrate && File.Exists(Link))throw new Exception("The new Start shortcut name is already in use.");
            }
            var temp = Path.Combine(Dir,Guid.NewGuid().ToString()+".tmp");
            WriteApp(temp);
            int patrol=PatrolMode();
            try { if(patrol==2)Schedule(10,2); File.Replace(temp,Exe,null); }
            finally { File.Delete(temp); if(patrol==2)FindTask(Root(),PatrolTask).Run(null); }
            if(migrate)File.Move(LegacyLink,Link);
            key.SetValue("DisplayName",Display);
            key.SetValue("DisplayVersion","0.16.0");
            key.SetValue("DisplayIcon",Exe);
        }
    }
    static void Remove()
    {
        RestoreCleanup(); Schedule(0,0); RestoreExplorer(); RestoreHistories(); RestoreWindows();
        SetStore(false);
        MoveItems(new string[0], Destinations(Stored).ToArray());
        using (var p = Registry.CurrentUser.OpenSubKey(State, true))
        {
            if (p != null && Saved(p,"Removed").Length != 0) Clean(p, new string[0], false);
        }
        Schedule(0); File.Delete(Link);
        Registry.CurrentUser.DeleteSubKey(State, false); Registry.CurrentUser.DeleteSubKey(Uninst, false);
        if (!String.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(Exe); if (!Directory.EnumerateFileSystemEntries(Dir).Any()) Directory.Delete(Dir); return;
        }
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /v:off /c timeout /t 2 /nobreak >nul & del /q \"%POPFILE%\" & rd \"%POPDIR%\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Environment.SystemDirectory
        };
        info.EnvironmentVariables["POPFILE"] = Exe; info.EnvironmentVariables["POPDIR"] = Dir; Process.Start(info);
    }
    static Color Ink = Color.FromArgb(28, 32, 56), Muted = Color.FromArgb(82, 90, 117), Purple = Color.FromArgb(91, 62, 210);
    CheckBox automatic; NumericUpDown delay;
    Label status;
    T Put<T>(T c, int x, int y, int w, int h, string text, float size, bool bold = false) where T : Control
    {
        c.Text = text; c.SetBounds(x, y, w, h); c.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
        c.ForeColor = Ink; Controls.Add(c); return c;
    }
    Label Caption(string s, int x, int y, int w, int h, float size, Color color, bool bold = false)
    {
        var l = Put(new Label { TextAlign = ContentAlignment.MiddleLeft }, x, y, w, h, s, size, bold); l.ForeColor = color; return l;
    }
    Button ActionButton(string text, int x, int w, bool primary)
    {
        var btn = Put(new Button { FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand }, x, 480, w, 43, text, 10, true);
        btn.FlatAppearance.BorderSize = primary ? 0 : 1; btn.FlatAppearance.BorderColor = Color.Lavender;
        btn.BackColor = primary ? Purple : Color.White; btn.ForeColor = primary ? Color.White : Purple; return btn;
    }
    public Pop(bool preview = false)
    {
        Text=Brand;
        StartPosition=FormStartPosition.CenterScreen;
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        SuspendLayout();
        BuildNew(preview);
        BuildTabs();
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        ResumeLayout(true);
    }
    static void Error(Exception e) { MessageBox.Show(e.Message, Brand, MessageBoxButtons.OK, MessageBoxIcon.Error); }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    const MessageBoxOptions PromptInFront=(MessageBoxOptions)0x10000; // MB_SETFOREGROUND
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();

    static Process StartInteractive(string path,string args="")
    {
        var child=Process.Start(new ProcessStartInfo(path,args){
            UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(path),
            WindowStyle=ProcessWindowStyle.Normal
        });
        // Pass any foreground permission to this specific app, never to scheduled cleanup.
        AllowSetForegroundWindow(child.Id);
        return child;
    }

    static void RunInteractive(Pop form)
    {
        using(form){
            form.Shown+=(sender,args)=>{
                if(form.WindowState==FormWindowState.Minimized)form.WindowState=FormWindowState.Normal;
                if(GetForegroundWindow()!=form.Handle && !SetForegroundWindow(form.Handle)){
                    // Raise once if Windows keeps keyboard focus elsewhere.
                    try{form.TopMost=true;}
                    finally{form.TopMost=false;}
                }
                form.Activate();
            };
            Application.Run(form);
        }
    }
#if TEST
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window,uint flag);
    static int FocusTest(string mode)
    {
        if(mode=="--test-focus"){
            using(var p=StartInteractive(Application.ExecutablePath,"--focus-child")){
                if(!p.WaitForExit(12000))return 3;
                return p.ExitCode;
            }
        }
        var form=new Pop(true);
        bool front=false,normal=false,visible=false;
        var timer=new System.Windows.Forms.Timer{Interval=450};
        timer.Tick+=(s,e)=>{
            timer.Stop();
            front=GetForegroundWindow()==form.Handle;
            normal=form.Visible && !form.TopMost && form.WindowState==FormWindowState.Normal;
            visible=new[]{new Point(32,50),new Point(240,320),new Point(450,600)}.All(point=>
                GetAncestor(WindowFromPoint(form.PointToScreen(point)),2)==form.Handle);
            form.Close();
        };
        form.Shown+=(s,e)=>timer.Start();
        if(mode=="--focus-baseline")Application.Run(form);else RunInteractive(form);
        timer.Dispose();
        return !normal?2:!visible?4:front?0:1;
    }
#endif
    [STAThread]
    static int Main(string[] args)
    {
        
        string mode = args.FirstOrDefault() ?? "";
        try
        {
            SetProcessDPIAware(); Application.EnableVisualStyles(); if(mode=="--patrol")return RunPatrol();
            if (mode == "--clean")
            {
                ReapplySavedNewMenu(true,"sign-in task");
                return 0;
            }
            if(mode=="--activity"&&CI.Equals(Application.ExecutablePath,Exe)){
                using(var activity=ActivityDialog())Application.Run(activity);
                return 0;
            }
#if TEST
 if(mode=="--test-focus"||mode=="--focus-child"||mode=="--focus-baseline")return FocusTest(mode);
 if(mode=="--test"){Test();return 0;}
 if(mode=="--test-remove"){Remove();return 0;}
#endif
            if (!String.Equals(Application.ExecutablePath, Exe, StringComparison.OrdinalIgnoreCase))
            {
                if (File.Exists(Exe))
                {
                    if (System.Reflection.AssemblyName.GetAssemblyName(Exe).Version < typeof(Pop).Assembly.GetName().Version)
                    {
                        if (MessageBox.Show("Update to "+Brand+" 0.16.0? Close the app first. Your menu choices will be kept.",Brand,MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1,PromptInFront)==DialogResult.Cancel) return 0;
                        Upgrade();
                    }
                    StartInteractive(Exe).Dispose(); return 0;
                }
                if (MessageBox.Show("Install "+Brand+" for the current user to help defeat those pesky right-click menus?", Brand, MessageBoxButtons.OKCancel, MessageBoxIcon.Information,MessageBoxDefaultButton.Button1,PromptInFront) == DialogResult.OK)
                {
                    Install(); StartInteractive(Exe).Dispose();
                }
            }
            else if (mode == "--remove")
            {
                if (MessageBox.Show("Restore hidden entries and remove "+Brand+" and its sign-in tasks?", Brand, MessageBoxButtons.YesNo) == DialogResult.Yes) Remove();
            }
            else {
                var form=new Pop();
                form.Shown+=(s,e)=>form.BeginInvoke((Action)delegate{
                    form.OpenCheck();form.UpdateOverview();
                    if(mode=="--patrol-settings")form.OpenTool(11);
                    if(mode=="--manage-startup"){
                        try{using(var manager=form.StartupManager())manager.ShowDialog(form);}catch(Exception ex){Error(ex);}
                    }
                });
                RunInteractive(form);
            }
            return 0;
        }
        catch (Exception e)
        {
            if (mode == "--test") File.WriteAllText("failure.txt", e.ToString());
            else if(mode=="--patrol")PatrolError(e); else if (mode != "--clean") Error(e);
            return 1;
        }
    }
#if TEST
 static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
 static void CheckStart(Pop ui){
    var sub=Directory.CreateDirectory(Path.Combine(Dir,"Folder with spaces")).FullName;
    try{
        using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
            Check(!GeneralExists()&&!ExistsKey(WinERoot)&&!File.Exists(FolderLink),"isolated start defaults");
            bool rejected=false;
            try{ChangeStart(p,Path.Combine(Dir,"missing"),false);}catch(IOException){rejected=true;}
            Check(rejected&&!File.Exists(FolderLink),"missing target rejected");
            ui.custom.Checked=true;ui.hotKey.Checked=true;ui.folderText.Text=sub;
            ui.general.Checked=true;
            ui.commit.PerformClick();
            Check(OwnLink(p)&&HotMatches(sub)&&GeneralActive(),"start+general via UI: "+ui.explorerNote.Text);
            Check(StoredPath(p,FolderOwner)==sub,"spaces in folder name");
            ui.folderText.Text=Dir;ui.commit.PerformClick();
            Check(OwnLink(p)&&HotMatches(Dir),"switch start folder");
            ui.hotKey.Checked=false;ui.commit.PerformClick();
            Check(OwnLink(p)&&!ExistsKey(WinERoot),"hotkey independent");
            ui.explorerRestore.PerformClick();
            Check(!File.Exists(FolderLink)&&!GeneralExists(),"restore custom shortcut and folder type");
            using(var k=Registry.CurrentUser.CreateSubKey(GeneralPath))k.SetValue("FolderType","Pictures");
            using(var k=Registry.CurrentUser.CreateSubKey(WinECommand))k.SetValue("","existing");
            File.WriteAllText(FolderLink,"unrelated");
            ui.LoadExplorer("");
            Check(!ui.custom.Enabled&&!ui.general.Enabled&&!ui.hotKey.Enabled,"external controls disabled");
            RestoreExplorer();
            Check(File.ReadAllText(FolderLink)=="unrelated"&&ExistsKey(WinERoot)&&GeneralExists(),"preserve foreign values");
            File.Delete(FolderLink);Registry.CurrentUser.DeleteSubKeyTree(WinERoot);
            using(var k=Registry.CurrentUser.OpenSubKey(GeneralPath,true))k.DeleteValue("FolderType");
            ui.LoadExplorer("");
            Check(ui.viewBoxes[6].Checked&&ui.viewBoxes[10].Checked&&ui.viewBoxes[11].Checked,"Windows defaults");
            for(int i=5;i<prefsList.Length;i++)ui.viewBoxes[i].Checked=!prefsList[i].DefaultOn;
            ui.commit.PerformClick();
            for(int i=5;i<prefsList.Length;i++)if(ui.viewBoxes[i].Enabled)Check(prefsList[i].Read()==(prefsList[i].DefaultOn?prefsList[i].Off:prefsList[i].On),"view "+i);
            ui.explorerRestore.PerformClick();
            Check(prefsList.Skip(5).All(x=>x.Read()==null),"restore absent values");
            ChangeStart(p,Dir,true);GeneralSet(p,true);
            using(var k=Registry.CurrentUser.OpenSubKey(GeneralPath,true))k.SetValue("FolderType","Music");
            using(var k=Registry.CurrentUser.OpenSubKey(WinECommand,true))k.SetValue("","external");
            File.WriteAllText(FolderLink,"new shortcut");
            RestoreExplorer();
            Check(File.ReadAllText(FolderLink)=="new shortcut"&&ExistsKey(WinERoot)&&GeneralExists(),"preserve newer edits");
            File.Delete(FolderLink);Registry.CurrentUser.DeleteSubKeyTree(WinERoot);
            using(var k=Registry.CurrentUser.OpenSubKey(GeneralPath,true))k.DeleteValue("FolderType");
            ui.LoadExplorer("Restore settings affects all three Explorer pages.");
            ui.custom.Checked=true;ui.folderText.Text=@"Z:\Z\Projects";ui.general.Checked=true;
            string[] previews={"explorer-preview.png","view-preview.png","navigation-preview.png"};
            for(int i=0;i<3;i++){
                ui.Navigate(6+i);Check(ui.heading.Text==ui.titles[6+i]&&ui.custom.Checked,"Explorer navigation preserves edits");ui.Refresh();
                using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save(previews[i]);}
            }
            ui.Navigate(6);
            ChangeStart(p,Dir,true);GeneralSet(p,true);
            ui.LoadExplorer("");
        }
    }finally{Directory.Delete(sub);}
 }
 static void CheckExtras(Pop ui){
 string link=AddDestination(Dir);
 Check(File.Exists(link),"add send destination");
 bool duplicate=false;
 try{AddDestination(Dir);}catch(IOException){duplicate=true;}
 Check(duplicate,"refuse duplicate shortcut");
 File.Delete(link);
 ui.explorerTab.PerformClick();
 Check(ui.explorerApply.Enabled && ui.viewBoxes.Take(5).All(c=>!c.Checked),"Explorer defaults");
 using(var key=Registry.CurrentUser.OpenSubKey(Shell,true)){
 key.SetValue("LaunchTo",3);
 ui.LoadExplorer("Apply saves checkboxes. Restore settings returns them to your previous choices.");
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("explorer-preview.png");}
 for(int m=0;m<32;m++){
 for(int i=0;i<5;i++)ui.viewBoxes[i].Checked=(m&(1<<i))!=0;
 ui.commit.PerformClick();
 for(int i=0;i<5;i++)Check(ui.viewBoxes[i].Checked==((m&(1<<i))!=0),"Explorer option "+i);
 }
 Check(prefsList.Take(5).All(v=>v.Read()==v.On),"Explorer saved all");
 key.SetValue("ShowFrequent",1);
 ui.explorerRestore.PerformClick();
 Check(prefsList[0].Read()==null && prefsList[1].Read()==null && prefsList[2].Read()==3 && prefsList[3].Read()==null && prefsList[4].Read()==1,"Explorer restore external change");
 using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
 SetClassic(p,true);Check(ClassicExact(),"classic override");
 SetClassic(p,false);Check(!ClassicPresent(),"classic restore");
 SetClassic(p,true);
 }
 CheckStart(ui);ui.viewBoxes[0].Checked=true;ui.commit.PerformClick();
 }
 var doc=new {Folder=new {Self=new {Path="test-downloads"}}};
 dynamic dummy=new System.Dynamic.ExpandoObject();dummy.Folder=doc.Folder;dummy.GroupBy="System.DateModified";
 string old=GroupDownloads(dummy,"test-downloads","System.Null");
 Check(old=="System.DateModified" && dummy.GroupBy=="System.Null","ungroup");
 GroupDownloads(dummy,"test-downloads",old);Check(dummy.GroupBy==old,"undo grouping");
 bool refused=false;try{GroupDownloads(dummy,"other","System.Null");}catch(Exception){refused=true;}
 Check(refused&&dummy.GroupBy==old,"reject wrong folder");
 using(var k=Registry.CurrentUser.CreateSubKey(HistoryPath(".sample"))){
 k.SetValue("MRUList","bac");k.SetValue("a","old.exe");k.SetValue("b","current.exe");k.SetValue("c","also.exe");
 using(var invalid=Registry.CurrentUser.CreateSubKey(ExtRoot+@"\NotAnExtension")){}
 ui.HistoryDialog();
 var snapshot=History(".sample");
 EditHistory(".sample",snapshot,"ac",false);
 Check(History(".sample").SequenceEqual(new[]{"b","current.exe"}),"history removal");
 k.SetValue("b","changed.exe");refused=false;
 try{EditHistory(".sample",null,null,true);}catch(Exception){refused=true;}
 Check(refused && (string)k.GetValue("b")=="changed.exe","external history");
 k.SetValue("b","current.exe");
 EditHistory(".sample",null,null,true);
 Check(History(".sample").SequenceEqual(snapshot),"history restore");
 EditHistory(".sample",snapshot,"bac",false);
 Check(History(".sample").Length==1,"remove all history");
 }
 ui.sendTab.PerformClick();
 }
 static void Test(){
 using(var f=new Pop(true)){
 f.ShowInTaskbar=false;f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-4000,-4000);f.Show(); f.Navigate(0); var apps=PackageItems();
 File.WriteAllLines("package-items.txt",apps);
 using(var cache=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Discardable\PostSetup\ShellNew"))
 using(var settings=Registry.CurrentUser.OpenSubKey(@"Software\PopTart")){
 f.Populate(Read(cache),Saved(settings,"Hide"),Saved(settings,"Removed"),apps);
 f.automatic.Checked=settings==null||(int)settings.GetValue("Delay",60)>0;f.delay.Value=60;
 f.RememberNew(); f.status.Text="App-managed items are read-only. Folder stays available.";
 }
 using(var b=new Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,new Rectangle(Point.Empty,b.Size));b.Save("preview.png");}
 using(var dialog=f.SupportDialog()){
 dialog.StartPosition=FormStartPosition.Manual;dialog.Location=new Point(-4000,-4000);dialog.Show();
 using(var bmp=new Bitmap(dialog.Width,dialog.Height)){dialog.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("donate-preview.png");}
 dialog.Close();}
 f.Close();}
 int desktop=DesktopPid();
 Check(desktop!=0&&DesktopReady(0),"detect Explorer");
 var all=new[]{".gdoc",".gsheet",".gslides",".zip","Folder"};
 for(int m=0;m<8;m++){
 var expected=all.Where(x=>(Bit(x)&m)==0).ToArray();
 Check(Filter(all,Legacy(m),all,new string[0]).SequenceEqual(expected),"mask "+m);
 Check(Filter(expected,new string[0],all,Legacy(m)).SequenceEqual(all),"restore "+m);
 }
 Check(Registry.CurrentUser.OpenSubKey(Shell)==null&&!File.Exists(Exe)&&Registry.CurrentUser.OpenSubKey(State)==null&&FindTask(Root(),TaskName)==null,"Test fixture already exists");
 Install();
 try{
 using(var k=Registry.CurrentUser.CreateSubKey(Shell)){
 TestCleanup(); TestStartup(); TestPatrol(k); TestActivity(k);
 k.SetValue("Classes",all,RegistryValueKind.MultiString);
 var many=Enumerable.Range(0,48).Select(i=>".sample"+i).Concat(new[]{".zip","Folder"}).ToArray();
 k.SetValue("Classes",many,RegistryValueKind.MultiString);
 using(var state=Registry.CurrentUser.CreateSubKey(State)){
 state.SetValue("Hide",7);state.SetValue("Removed",1);
 Check(Saved(state,"Hide").SequenceEqual(ids)&&Saved(state,"Removed").SequenceEqual(Legacy(1)),"legacy import");
 state.SetValue("Removed",0);state.SetValue("Hide",0);
 }
 using(var testUi=new Pop(true)){
 testUi.ShowInTaskbar=false;testUi.StartPosition=FormStartPosition.Manual;testUi.Location=new Point(-4000,-4000);testUi.Show();testUi.Navigate(0);
 Check(testUi.rows.Count>=50&&!testUi.rows["Folder"].Enabled && testUi.newList.VerticalScroll.Visible,"scroll list");
 testUi.rows[".sample41"].Checked=true;testUi.rows[".zip"].Checked=true;testUi.automatic.Checked=false;testUi.commit.PerformClick();
 Check(Read(k).Length==48&&!Read(k).Contains(".sample41")&&!Read(k).Contains(".zip"),"hide custom and zip");
 testUi.rows[".zip"].Checked=false;testUi.commit.PerformClick();
 Check(Read(k).SequenceEqual(many.Where(n=>n!=".sample41")),"selective restore");
 testUi.restoreNew.PerformClick();Check(Read(k).SequenceEqual(many),"restore all custom");
 testUi.Close();
 }
 k.SetValue("Classes",all,RegistryValueKind.MultiString);
 Save(Legacy(1),60);
 k.SetValue("Classes",all,RegistryValueKind.MultiString);
 using(var launched=new Pop()){Check(Read(k).SequenceEqual(all.Skip(1)),"repair on app open");}
 SetPatrol(2,false);
 try{
     System.Threading.Thread.Sleep(1100);
     for(int pass=0;pass<2;pass++){
         k.SetValue("Classes",all,RegistryValueKind.MultiString);
         for(int i=0;i<40&&Read(k).Contains(".gdoc");i++)System.Threading.Thread.Sleep(100);
         Check(Read(k).SequenceEqual(all.Skip(1)),"repair after later cache rebuild "+pass);
     }
     Save(Legacy(1),0);
     k.SetValue("Classes",all,RegistryValueKind.MultiString);
     System.Threading.Thread.Sleep(1200);
     using(var launched=new Pop()){Check(Read(k).SequenceEqual(all),"honor automatic cleanup off");}
 }finally{SetPatrol(0,false);}
 Save(Legacy(1),60);
 Check(File.Exists(Link),"new shortcut");
 File.Move(Link,LegacyLink);
 using(var oldApp=Registry.CurrentUser.OpenSubKey(Uninst,true))oldApp.SetValue("DisplayName",Product);
 SetPatrol(2,false);System.Threading.Thread.Sleep(800); Upgrade(); System.Threading.Thread.Sleep(800); Check(FindTask(Root(),PatrolTask).GetInstances(0).Count==1,"guard upgrade");SetPatrol(0,false);
 Check(File.Exists(Link)&&!File.Exists(LegacyLink)&&(string)Registry.GetValue(@"HKEY_CURRENT_USER\"+Uninst,"DisplayName","")==Display,"legacy branding upgrade");
 Check(File.ReadAllBytes(Exe).SequenceEqual(File.ReadAllBytes("Test-payload.exe")),"app payload");
 using(var icon=Icon.ExtractAssociatedIcon(Exe))icon.ToBitmap().Save("installed-test.png");
 Check((int)Registry.GetValue(@"HKEY_CURRENT_USER\"+State,"Hide",0)==1,"upgrade settings");Check(Read(k).SequenceEqual(all.Skip(1)),"Docs only");
 k.SetValue("Classes",all,RegistryValueKind.MultiString);
 dynamic task=FindTask(Root(),TaskName);task.Run(null);
 for(int i=0;i<50 && Read(k).Length==5;i++)System.Threading.Thread.Sleep(200);
 System.Threading.Thread.Sleep(600);
 Check(Read(k).SequenceEqual(all.Skip(1)) && task.LastTaskResult==0,"login action");
 Save(Legacy(6),60);Check(Read(k).SequenceEqual(new[]{".gdoc",".zip","Folder"}),"switch choices");
 k.SetValue("Classes",new[]{".gdoc",".txt","Folder"},RegistryValueKind.MultiString);
 Save(Legacy(0),0);Check(Read(k).SequenceEqual(new[]{".gdoc",".txt",".gsheet",".gslides","Folder"}),"unrelated changes");
 var rebuilt=new[]{".gdoc",".txt",".custom",".gsheet",".gslides","Folder"};
 k.SetValue("Classes",rebuilt,RegistryValueKind.MultiString);
 Save(ids.Concat(new[]{".custom"}).ToArray(),60);
 k.SetValue("Classes",rebuilt,RegistryValueKind.MultiString);
 dynamic retry=FindTask(Root(),TaskName);retry.Run(null);
 for(int i=0;i<50 && Read(k).Length==6;i++)System.Threading.Thread.Sleep(200);
 System.Threading.Thread.Sleep(600);
 Check(Read(k).SequenceEqual(new[]{".txt","Folder"})&&retry.LastTaskResult==0,"custom login");
 }
  Check(!Directory.Exists(SendFolder)&&!Directory.Exists(Stored),"Send To fixture exists");
 Directory.CreateDirectory(SendFolder);
 var samples=new[]{"Bluetooth File Transfer.LNK","Compressed (zipped) Folder.ZFSendToTarget","Desktop (create shortcut).DeskLink","Documents.mydocs","Fax Recipient.lnk","Mail Recipient.MAPIMail","desktop.ini","ignore.txt"};
 try{
 foreach(var name in samples)File.WriteAllText(Path.Combine(SendFolder,name),name);
 using(var ui=new Pop(true)){
 ui.ShowInTaskbar=false;ui.StartPosition=FormStartPosition.Manual;ui.Location=new Point(-4000,-4000);ui.Show();ui.sendTab.PerformClick();
 CheckExtras(ui);Check(ui.restartButton.Visible,"Send To restart button");
 ui.restartButton.PerformClick();Check(ui.simulatedRestarts==0,"cancel restart");
 using(var shellFixture=Registry.CurrentUser.OpenSubKey(Shell,true)){
 shellFixture.SetValue("Classes",new[]{".gdoc",".txt",".gsheet",".zip",".gslides","Folder"},RegistryValueKind.MultiString);
 ui.simulateYes=true;ui.restartButton.PerformClick();
 Check(Read(shellFixture).SequenceEqual(new[]{".txt",".zip","Folder"}),"restart reapplies saved New choices");
 }
 Check(ui.simulatedRestarts==1&&ui.Enabled&&!ui.restarting&&DesktopPid()==desktop,"simulate restart");
 Check(ui.boxes.Count==6,"destination discovery");
 ui.boxes[samples[4]].Checked=true;
 ui.Navigate(2);ui.storeBox.Checked=true;ui.Navigate(9);Check(ui.guardTitle.Text!="Status unavailable","dashboard status");
 Check(ui.Total()==2&&ui.commit.Enabled,"pending edits across pages");
 ui.query.Text="Defender";Check(ui.hits.Contains(4),"search Windows command");ui.query.Clear();
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("overview-preview.png");}
 ui.discard.PerformClick();Check(ui.Total()==0&&CurrentStore()==null&&ui.hidden.Count==0,"discard multiple pages");
 ui.Navigate(2);ui.storeBox.Checked=true;ui.Navigate(1);ui.boxes[samples[4]].Checked=true;
 ui.Navigate(9);ui.commit.PerformClick();
 Check(ui.Total()==0&&OwnsStore()&&ui.hidden.Count==1,"apply multiple pages");
 ui.Navigate(2);ui.storeRestore.PerformClick();ui.Navigate(1);ui.resetSend.PerformClick();
 ui.boxes[samples[4]].Checked=true;ui.boxes[samples[5]].Checked=true;
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("send-preview.png");}
 ui.commit.PerformClick();
 Check(!File.Exists(Path.Combine(SendFolder,samples[4]))&&ui.hidden.Count==2,"hide");
 ui.boxes[samples[5]].Checked=false;ui.commit.PerformClick();
 Check(ui.hidden.Count==1&&File.Exists(Path.Combine(SendFolder,samples[5])),"selective restore");
 ui.resetSend.PerformClick();
 Check(ui.hidden.Count==0,"restore all");
 foreach(var box in ui.boxes.Values)box.Checked=true;
 ui.commit.PerformClick();Check(ui.hidden.Count==6,"hide all");
 ui.storeTab.PerformClick();
 Check(ui.storeBox.Enabled&&!ui.storeBox.Checked,"store startup");
 ui.storeBox.Checked=true;
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("store-preview.png");}
 ui.commit.PerformClick();Check(object.Equals(CurrentStore(),1)&&OwnsStore(),"store hide");
 ui.storeRestore.PerformClick();Check(CurrentStore()==null&&!OwnsStore(),"store restore");
 managedTest=true;ui.LoadStore("");Check(!ui.storeBox.Enabled,"device policy");managedTest=false;
 using(var policy=Registry.CurrentUser.OpenSubKey(Policy,true)){
 foreach(int v in new[]{0,1}){
 policy.SetValue(StoreValue,v);ui.LoadStore("");Check(!ui.storeBox.Enabled&&!ui.storeRestore.Enabled,"existing policy");
 SetStore(false);Check(object.Equals(CurrentStore(),v),"preserve policy");
 }
 policy.DeleteValue(StoreValue);
 SetStore(true);policy.SetValue(StoreValue,0);SetStore(false);Check(object.Equals(CurrentStore(),0),"external change");
 policy.DeleteValue(StoreValue);
 }
 SetStore(true);
 ui.actionsTab.PerformClick();
 Check(ui.sheets[3].Controls.Cast<Control>().Any(c=>c.Visible&&c.Text=="Open Actions settings")&&!ui.storeBox.Visible&&!ui.list.Visible&&object.Equals(CurrentStore(),1),"actions tab");
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("actions-preview.png");}
 var flat=commands.Concat(appCommands).SelectMany(g=>g).ToArray();
 var share=flat[0];
 using(var key=Registry.CurrentUser.OpenSubKey(Shell,true))
 using(var prefs=Registry.CurrentUser.CreateSubKey(State)){
 string old="PopTart Share "+Guid.NewGuid().ToString("N");
 key.SetValue(share.Name,old);prefs.SetValue("ShareBlockToken",old);
 ui.windowsTab.PerformClick();
 Check(ui.options[0].Checked&&ui.options.Skip(1).All(c=>!c.Checked),"Share upgrade");
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("windows-preview.png");}
 ui.appsTab.PerformClick();
 Check(ui.appOptions.All(c=>c.Enabled&&!c.Checked),"apps initial");
 using(var bmp=new Bitmap(ui.Width,ui.Height)){ui.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("apps-preview.png");}
 for(int mask=0;mask<(1<<appCommands.Length);mask++){
 for(int i=0;i<appCommands.Length;i++)ui.appOptions[i].Checked=(mask&(1<<i))!=0;
 ui.commit.PerformClick();
 for(int i=0;i<appCommands.Length;i++)Check(appCommands[i][0].Mine==((mask&(1<<i))!=0),"App option "+mask);
 Check(share.Mine,"preserve Share");
 }
 ui.appsRestore.PerformClick();
 Check(appCommands.All(group=>!group[0].Mine)&&share.Mine,"restore only apps");
 ui.windowsTab.PerformClick();
 for(int mask=0;mask<(1<<commands.Length);mask++){
 for(int i=0;i<commands.Length;i++)ui.options[i].Checked=(mask&(1<<i))!=0;
 ui.commit.PerformClick();
 for(int i=0;i<commands.Length;i++)Check(commands[i].All(x=>x.Mine==((mask&(1<<i))!=0)),"Windows selection "+mask);
 }
 ui.windowsRestore.PerformClick();
 Check(flat.All(x=>x.ReadValue(Registry.CurrentUser)==null),"restore windows");
 mockMachine=true;ui.LoadWindows("");Check(ui.options.All(c=>!c.Enabled),"machine policy");mockMachine=false;
 foreach(var v in flat){
 key.SetValue(v.Name,"");ui.LoadWindows("");v.Set(false);
 Check(object.Equals(v.ReadValue(Registry.CurrentUser),""),"preexisting preservation");
 key.DeleteValue(v.Name);v.Set(true);key.SetValue(v.Name,"Other");v.Set(false);
 Check(object.Equals(v.ReadValue(Registry.CurrentUser),"Other"),"external change");key.DeleteValue(v.Name);
 v.Set(true);
 }
 }
 ui.Close();
 }
 var duplicate=Path.Combine(SendFolder,samples[4]);File.WriteAllText(duplicate,"replacement");
 bool refused=false;
 try{MoveItems(new string[0],Destinations(Stored).ToArray());}catch(IOException){refused=true;}
 Check(refused&&File.ReadAllText(duplicate)=="replacement"&&Destinations(Stored).Count()==6,"collision");
 File.Delete(duplicate);
 ArmCleanupUninstall(); SetPatrol(2,false);System.Threading.Thread.Sleep(800); using(var child=Process.Start(Exe,"--test-remove")){
 Check(child.WaitForExit(15000)&&child.ExitCode==0,"uninstall process");
 }
 System.Threading.Thread.Sleep(3500);
 using(var k=Registry.CurrentUser.OpenSubKey(Shell))Check(Read(k).SequenceEqual(new[]{".gdoc",".txt",".zip",".custom",".gsheet",".gslides","Folder"}),"restore on uninstall preserves newly added zip");
 Check(CleanupRestored(),"cleanup uninstall");Check(!File.Exists(FolderLink)&&!ExistsKey(WinERoot)&&!GeneralExists(),"uninstall start folder");Check(!ClassicPresent()&&prefsList[0].Read()==null&&History(".sample").Length==4,"new feature uninstall");Check(commands.Concat(appCommands).SelectMany(g=>g).All(v=>v.ReadValue(Registry.CurrentUser)==null),"Windows uninstall");Check(CurrentStore()==null,"Store uninstall");Check(!File.Exists(Exe),"self removal");
 foreach(var name in samples)Check(File.ReadAllText(Path.Combine(SendFolder,name))==name,"uninstall restore "+name);
 }finally{
 if(Directory.Exists(Stored))MoveItems(new string[0],Destinations(Stored).ToArray());
 foreach(var name in samples)File.Delete(Path.Combine(SendFolder,name));
 Directory.Delete(SendFolder);
 }
 }finally{if(File.Exists(Exe))Remove();Registry.CurrentUser.DeleteSubKeyTree(Shell,false);}
 Check(FindTask(Root(),PatrolTask)==null&&!File.Exists(Exe)&&!File.Exists(Link)&&FindTask(Root(),TaskName)==null&&Registry.CurrentUser.OpenSubKey(Uninst)==null,"uninstall");
 if(File.Exists("failure.txt"))File.Delete("failure.txt");File.WriteAllText("passed.txt","Start folder, simulated Win+E registration, general folder template, eight additional preferences, Explorer settings, Downloads simulation, classic menu, Open with history, folder shortcuts and rollback passed. Explorer detection and simulated cancel/confirm, 64 Apps combinations and separate restore, Share migration, 64 Windows combinations, restore, preexisting blocks, external edit and uninstall passed. Dynamic menu, legacy migration, 50 entries, hide and restore passed. All eight selections, restore, install, scheduled execution, change selection, unrelated edits and uninstall passed. Send To discovery, hide, selective restore, restore all, collision and uninstall passed. Store toggle, restore, existing policies, external change and uninstall passed.");
 }
#endif
}
