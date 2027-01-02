using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pop {
    const string StartupCV=CU+@"Software\Microsoft\Windows\CurrentVersion\";
    const string ApprovalRoot=StartupCV+@"Explorer\StartupApproved\";
    class StartupRow {
        public string Name,Source,Location,Target="",Approval,EntryKey,Identity,StateText="Registered",Note="",Snapshot;
        public bool Hidden,Task,Enabled,Editable,Pending,Personal,Extra,New;
        public byte[] Flag;
        public RegistryKey Root;
        public string Id{get{return Source+"\n"+Location+"\n"+Name;}}
        public string Summary{get{return StateText+"   •   "+Source+"   •   "+Caption;}}
        public string Caption{get{return (New?"New • ":"")+Name;}}
        public string Status{get{return Pending?(Enabled?"Will disable":"Will enable"):StateText;}}
        public bool Matches(int filter){
            switch(filter){
                case 1:return Editable;
                case 2:return Hidden;
                case 3:return Task;
                case 4:return Extra;
                case 5:return StateText=="Disabled";
                case 6:return Pending;
                default:return true;
            }
        }
        public void ReadFlag(){
            if(Approval==null)return;
            using(var k=Root.OpenSubKey(Approval)){
                if(k!=null&&k.GetValueNames().Contains(Name,CI)){
                    Flag=k.GetValue(Name) as byte[];
                    if(Flag==null||Flag.Length!=12||Flag[1]!=0||Flag[2]!=0||Flag[3]!=0||
                        (Flag[0]!=2&&Flag[0]!=3&&Flag[0]!=6&&Flag[0]!=7)){
                        StateText="Unknown";Note="Unrecognized Windows startup status.";return;
                    }
                    Enabled=Flag[0]==2||Flag[0]==6;
                }else Enabled=true;
            }
            StateText=Enabled?(Flag==null?"Default on":"Enabled"):"Disabled";
            Editable=Personal&&Name.Length>0&&(Flag==null||Flag[0]==2||Flag[0]==3);
            if(!Editable)Note="Shared or special Windows entry. Review in Windows Startup Apps.";
        }
        public string Fingerprint(){
            if(EntryKey!=null){
                using(var k=Root.OpenSubKey(EntryKey)){
                    var v=k==null?null:k.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    return v==null?null:Digest(v);
                }
            }
            var fi=new FileInfo(Location);
            return fi.Exists?Digest(fi.Length+" "+fi.LastWriteTimeUtc.Ticks):null;
        }
        static bool EqualBytes(byte[] left,byte[] right){
            return left==null?right==null:right!=null&&left.SequenceEqual(right);
        }
        void SetFlag(byte[] expected,byte[] next){
            if(!Editable||Root!=Registry.CurrentUser||!Personal||
              !(Approval==ApprovalRoot+"Run"&&EntryKey==StartupCV+"Run"||Approval==ApprovalRoot+"StartupFolder"&&EntryKey==null))
                throw new InvalidOperationException("This entry is read-only.");
            if(Identity==null||Fingerprint()!=Identity)throw new Exception(Name+" changed. Refresh before saving.");
            using(var k=Registry.CurrentUser.CreateSubKey(Approval)){
                var current=k.GetValue(Name);
                if(current!=null&&!(current is byte[])||!EqualBytes(current as byte[],expected))
                    throw new Exception(Name+" was changed in Windows. Refresh before saving.");
                if(next==null)k.DeleteValue(Name,false);else k.SetValue(Name,next,RegistryValueKind.Binary);
                if(!EqualBytes(k.GetValue(Name) as byte[],next))throw new Exception("Could not verify "+Name);
            }
        }
        public Action Change(){
            var before=Flag;
            var next=new byte[12];next[0]=(byte)(Enabled?3:2);
            if(Enabled)Array.Copy(BitConverter.GetBytes(DateTime.UtcNow.ToFileTimeUtc()),0,next,4,8);
            SetFlag(before,next);
            return ()=>SetFlag(next,before);
        }
    }
    static void SaveStartup(IEnumerable<StartupRow> rows){
        var undo=new Stack<Action>();
        var changes=rows.Where(r=>r.Pending).ToArray();
        try{foreach(var row in changes)undo.Push(row.Change());}
        catch(Exception ex){
            var failed=new List<string>();
            while(undo.Count>0)try{undo.Pop()();}catch(Exception e){failed.Add(e.Message);}
            RecordActivity("Errors",failed.Count==0?"Startup changes did not complete. Changes rolled back.":"Startup changes failed. Check entries for incomplete rollback.");
            throw new Exception(ex.Message+(failed.Count==0?"":" Check rollback. "+String.Join(" ",failed)));
        }
        RecordActivity("Startup",changes.Select(r=>(r.Enabled?"Disabled":"Enabled")+" in Poptart — "+r.Name).ToArray());
    }
    static string LocalStartupFile(string text){
        if(String.IsNullOrWhiteSpace(text))return "";
        string path=Environment.ExpandEnvironmentVariables(text.Trim());
        if(path.StartsWith("\"")){
            int end=path.IndexOf('"',1);
            if(end<0)return "";
            path=path.Substring(1,end-1);
        }else{
            int end=path.IndexOf(".exe ",StringComparison.OrdinalIgnoreCase);
            if(end>0)path=path.Substring(0,end+4);
        }
        if(path.Length<4||!Char.IsLetter(path[0])||path[1]!=':'||path[2]!='\\'||path.IndexOf('"')>=0)return "";
        try{
            if(new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return "";
            return Path.GetFullPath(path);
        }catch{return "";}
    }
    class StartupInventory {
        public List<StartupRow> Rows=new List<StartupRow>();
        public int Missed;
        void Add(StartupRow r){
            try{r.ReadFlag();}catch{r.StateText="Unknown";r.Note="Windows did not provide the startup status.";Missed++;}
            Rows.Add(r);
        }
        void ReadKey(RegistryKey root,string key,string label,string approval,string snapshot){
            try{
                using(var k=root.OpenSubKey(key)){
                    if(k==null)return;
                    foreach(string name in k.GetValueNames()){
                        string command=k.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                        if(String.IsNullOrWhiteSpace(command))continue;
                        var r=new StartupRow{Name=name,Source=label,Location=k.Name,EntryKey=key,Root=root,Personal=root==Registry.CurrentUser,
                            Approval=approval==null?null:ApprovalRoot+approval,Identity=Digest(command),Target=LocalStartupFile(command),
                            Extra=approval==null,Snapshot=snapshot==null?null:snapshot+" / "+name};
                        if(r.Extra)r.Note="Read-only. Windows or an installer controls this registration.";
                        Add(r);
                    }
                }
            }catch{Missed++;}
        }
        void ReadFolder(string path,bool personal){
            try{
                if(String.IsNullOrEmpty(path)){Missed++;return;}
                foreach(var fi in new DirectoryInfo(path).EnumerateFiles()){
                    if(CI.Equals(fi.Name,"desktop.ini"))continue;
                    var r=new StartupRow{Name=fi.Name,Source=personal?"My folder":"Shared folder",Location=fi.FullName,
                        Target=LocalStartupFile(fi.FullName),Root=personal?Registry.CurrentUser:Registry.LocalMachine,Personal=personal,
                        Approval=ApprovalRoot+"StartupFolder",Hidden=(fi.Attributes&FileAttributes.Hidden)!=0,
                        Snapshot=(personal?"Startup":"Shared")+" / "+fi.Name};
                    r.Identity=r.Fingerprint();Add(r);
                }
            }catch{Missed++;}
        }
        public void ReadTasks(dynamic folder){
            try{
                foreach(dynamic task in folder.GetTasks(1)){
                    try{
                        dynamic def=task.Definition;
                        bool boot=false,logon=false,active=false;
                        foreach(dynamic trigger in def.Triggers){
                            int type=trigger.Type;
                            if(type!=8&&type!=9)continue;
                            boot|=type==8;logon|=type==9;active|=(bool)trigger.Enabled;
                        }
                        if(!boot&&!logon)continue;
                        string path=task.Path;
                        var r=new StartupRow{Name=task.Name,Location=path,Task=true,Hidden=def.Settings.Hidden,
                            Source=boot&&logon?"Boot + sign-in":boot?"Boot task":"Sign-in task",
                            Enabled=(bool)task.Enabled&&active,Note="Read-only. Task conditions and user restrictions can prevent a run."};
                        r.StateText=r.Enabled?"Enabled":"Disabled";
                        if(def.Actions.Count==1&&(int)def.Actions.Item(1).Type==0)r.Target=LocalStartupFile((string)def.Actions.Item(1).Path);
                        Rows.Add(r);
                    }catch{Missed++;}
                }
            }catch{Missed++;}
            try{foreach(dynamic sub in folder.GetFolders(0))ReadTasks(sub);}catch{Missed++;}
        }
        public void Read(bool tasks){
            ReadKey(Registry.CurrentUser,StartupCV+"Run","My Run","Run","Personal");
            ReadKey(Registry.CurrentUser,StartupCV+"RunOnce","My RunOnce",null,null);
            ReadKey(Registry.CurrentUser,StartupCV+@"Policies\Explorer\Run","User policy",null,null);
#if TEST
            ReadFolder(Path.Combine(Dir,"SampleStartup"),true);
            Rows.Add(new StartupRow{Name="Sample backup",Source="Sign-in task",Task=true,Hidden=true,Enabled=true,Location=@"\Example\Sample backup",StateText="Enabled"});
#else
            ReadKey(Registry.LocalMachine,StartupCV+"Run","All users","Run","All users");
            ReadKey(Registry.LocalMachine,StartupCV+"RunOnce","RunOnce",null,null);
            ReadKey(Registry.LocalMachine,StartupCV+@"Policies\Explorer\Run","PC policy",null,null);
            if(Environment.Is64BitOperatingSystem){
                const string wow=@"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\";
                ReadKey(Registry.LocalMachine,wow+"Run","32-bit","Run32","32-bit");
                ReadKey(Registry.LocalMachine,wow+"RunOnce","32-bit once",null,null);
            }
            ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup),true);
            ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup),false);
            if(tasks)try{ReadTasks(Root());}catch{Missed++;}
#endif
            using(var p=Registry.CurrentUser.OpenSubKey(State)){
                if(p!=null){
                    var prior=PatrolList(p,"PatrolBaseline");
                    var log=PatrolList(p,"PatrolLog");
                    foreach(var r in Rows.Where(x=>x.Snapshot!=null)){
                        string recent=log.FirstOrDefault(l=>l.EndsWith("   "+r.Snapshot,StringComparison.OrdinalIgnoreCase));
                        r.New=p.GetValue("PatrolBaseline")!=null&&(!prior.Any(x=>x.Length>=44&&CI.Equals(x.Substring(44),r.Snapshot))||
                            recent!=null&&recent.Contains("   Added   ")&&recent.StartsWith(DateTime.Now.ToString("MMM d,")));
                    }
                }
            }
        }
    }
    Form StartupManager(string select=null){
        var d=new Form{Text=Brand+"  •  Startup",Icon=Icon,ClientSize=new Size(812,604),MinimumSize=new Size(730,530),
            BackColor=Color.White,ForeColor=Ink,Font=new Font("Segoe UI",10),StartPosition=FormStartPosition.CenterParent,ShowInTaskbar=false};
        var bottom=AnchorStyles.Bottom|AnchorStyles.Left;
        var wide=AnchorStyles.Left|AnchorStyles.Right;
        var title=new Label{Text="Startup manager",Bounds=new Rectangle(18,14,406,34),Font=new Font("Segoe UI",17,FontStyle.Bold)};
        var description=new Label{Text="Check to enable or uncheck to disable at the next sign-in. Only personal apps marked Edit can change.",Bounds=new Rectangle(21,55,778,44),ForeColor=Muted,Anchor=wide|AnchorStyles.Top};
        var group=new ComboBox{Bounds=new Rectangle(21,99,220,34),DropDownStyle=ComboBoxStyle.DropDownList};
        group.Items.AddRange(new[]{"All entries","Editable apps","Marked hidden","Scheduled tasks","RunOnce and policies","Disabled","Pending changes"});
        var search=new TextBox{Bounds=new Rectangle(326,99,316,30),Anchor=wide|AnchorStyles.Top};
        var caption=new Label{Text="Find",Bounds=new Rectangle(276,103,48,26)};
        var list=new ListView{Bounds=new Rectangle(21,139,770,264),View=View.Details,FullRowSelect=true,MultiSelect=false,CheckBoxes=true,
            HideSelection=false,HeaderStyle=ColumnHeaderStyle.Nonclickable,Anchor=wide|AnchorStyles.Top|AnchorStyles.Bottom};
        list.Columns.Add("Name",291);list.Columns.Add("Source",139);list.Columns.Add("Status",117);list.Columns.Add("Access",92);list.Columns.Add("Hidden",82);
        var spacing=new ImageList{ImageSize=new Size(1,25)};list.SmallImageList=spacing;
        var count=new Label{Bounds=new Rectangle(21,410,772,27),Anchor=bottom|AnchorStyles.Right,ForeColor=Purple};
        var picture=new PictureBox{Bounds=new Rectangle(22,446,32,32),SizeMode=PictureBoxSizeMode.Zoom,Anchor=bottom};
        var details=new TextBox{Bounds=new Rectangle(65,442,724,87),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,
            BackColor=Color.White,ForeColor=Muted,Anchor=bottom|AnchorStyles.Right};
        d.Controls.AddRange(new Control[]{title,description,group,search,caption,list,count,picture,details});
        Func<string,int,int,Button> button=(text,x,width)=>{
            var b=new Button{Text=text,Bounds=new Rectangle(x,542,width,42),FlatStyle=FlatStyle.Flat,ForeColor=Purple,BackColor=Color.White,
                Anchor=bottom,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderColor=Color.Lavender;d.Controls.Add(b);return b;
        };
        var refresh=button("Refresh",667,124);refresh.Top=95;refresh.Height=34;refresh.Anchor=AnchorStyles.Right|AnchorStyles.Top;
        var location=button("Open file location",21,164);
        var settings=button("Windows Startup Apps",196,199);
        var discard=button("Discard",510,107);discard.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        var apply=button("Apply changes",626,165);apply.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        apply.BackColor=Purple;apply.ForeColor=Color.White;
        var menu=new ContextMenuStrip();list.ContextMenuStrip=menu;
        var open=menu.Items.Add("Open file location");
        var inv=new StartupInventory();bool busy=false;
        Action update=()=>{
            int pending=inv.Rows.Count(r=>r.Pending);
            count.Text=list.Items.Count+" shown   •   "+inv.Rows.Count(r=>r.Hidden)+" marked hidden   •   "+pending+" pending"+
                (inv.Missed>0?"   •   "+inv.Missed+" sources or items unreadable":"");
            discard.Enabled=apply.Enabled=pending>0;refresh.Enabled=pending==0;
        };
        Func<StartupRow> selected=()=>list.SelectedItems.Count==1?(StartupRow)list.SelectedItems[0].Tag:null;
        Action describe=()=>{
            var r=selected();
            if(picture.Image!=null){picture.Image.Dispose();picture.Image=null;}
            location.Enabled=open.Enabled=r!=null&&r.Target!=""&&File.Exists(r.Target);
            if(r==null){
                details.Text="Select an entry to see its source. Hidden means Windows marked a task or file hidden. Other entries can also be absent from Windows Startup Apps. A check mark shows startup status, not whether an app is running.";
                return;
            }
            string company="";
            if(location.Enabled&&CI.Equals(Path.GetExtension(r.Target),".exe")){
                try{
                    company=FileVersionInfo.GetVersionInfo(r.Target).CompanyName;
                    using(var icon=Icon.ExtractAssociatedIcon(r.Target))if(icon!=null)picture.Image=icon.ToBitmap();
                }catch{}
            }
            details.Text=r.Name+(String.IsNullOrWhiteSpace(company)?"":"   •   "+company)+"\r\n"+r.Location+
                (r.Target!=""&&r.Target!=r.Location?"\r\n"+r.Target:"")+"\r\n"+
                (r.Editable?"Affects future sign-ins. The app stays installed.":r.Note);
        };
        Action render=()=>{
            busy=true;list.BeginUpdate();list.Items.Clear();
            ListViewItem focus=null;
            foreach(var r in inv.Rows.Where(x=>x.Matches(group.SelectedIndex)).OrderByDescending(x=>x.New).ThenByDescending(x=>x.Editable).ThenBy(x=>x.Name)){
                if((r.Name+" "+r.Source+" "+r.Location+" "+r.Target).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                var item=new ListViewItem(r.Caption){Tag=r,Checked=r.Pending?!r.Enabled:r.Enabled,ForeColor=r.Editable?Ink:Muted};
                item.SubItems.Add(r.Source);item.SubItems.Add(r.Status);item.SubItems.Add(r.Editable?"Edit":"View only");item.SubItems.Add(r.Hidden?"Yes":"");
                list.Items.Add(item);
                if(select!=null&&select==r.Id)focus=item;
            }
            list.EndUpdate();busy=false;
            if(focus!=null){focus.Selected=true;focus.Focused=true;focus.EnsureVisible();select=null;}
            describe();update();
        };
        Action read=()=>{
            try{
                d.UseWaitCursor=true;
                var next=new StartupInventory();next.Read(true);inv=next;
                if(group.SelectedIndex==6)group.SelectedIndex=0;else render();
            }catch(Exception ex){Error(ex);}finally{d.UseWaitCursor=false;}
        };
        list.ItemCheck+=(s,e)=>{
            if(busy)return;
            var item=list.Items[e.Index];var r=(StartupRow)item.Tag;
            if(!r.Editable){e.NewValue=e.CurrentValue;return;}
            r.Pending=(e.NewValue==CheckState.Checked)!=r.Enabled;
            item.SubItems[2].Text=r.Status;update();
        };
        list.SelectedIndexChanged+=(s,e)=>{if(!busy)describe();};
        list.MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Right){var item=list.GetItemAt(e.X,e.Y);if(item!=null)item.Selected=true;}};
        group.SelectedIndex=0;group.SelectedIndexChanged+=(s,e)=>render();search.TextChanged+=(s,e)=>render();
        refresh.Click+=(s,e)=>read();
        discard.Click+=(s,e)=>{foreach(var r in inv.Rows)r.Pending=false;if(group.SelectedIndex==6)group.SelectedIndex=0;else render();};
        apply.Click+=(s,e)=>{
            try{SaveStartup(inv.Rows);read();count.Text="Saved. Changes take effect at the next sign-in. Running programs stay open.";}
            catch(Exception ex){Error(ex);read();}
        };
        location.Click+=(s,e)=>{
            var r=selected();if(r==null||r.Target==""||!File.Exists(r.Target))return;
            try{Process.Start(new ProcessStartInfo(ExplorerPath,"/select,\""+r.Target+"\""){UseShellExecute=false});}catch(Exception ex){Error(ex);}
        };
        open.Click+=(s,e)=>location.PerformClick();
        settings.Click+=(s,e)=>{try{Process.Start(new ProcessStartInfo("ms-settings:startupapps"){UseShellExecute=true});}catch(Exception ex){Error(ex);}};
        d.FormClosing+=(s,e)=>{
            if(e.CloseReason==CloseReason.UserClosing&&inv.Rows.Any(r=>r.Pending))
                e.Cancel=MessageBox.Show(d,"Discard pending startup changes?",Brand,MessageBoxButtons.YesNo)==DialogResult.No;
        };
        d.Disposed+=(s,e)=>{spacing.Dispose();menu.Dispose();if(picture.Image!=null)picture.Image.Dispose();};
        d.Shown+=(s,e)=>read();
        return d;
    }
#if TEST
    static void TestStartup(){
        string folder=Path.Combine(Dir,"SampleStartup");
        Directory.CreateDirectory(folder);
        var file=Path.Combine(folder,"Photo helper.lnk");
        if(!File.Exists(file))File.WriteAllText(file,"sample");
        else Check(File.ReadAllText(file)=="sample","unexpected test file");
        File.SetAttributes(file,FileAttributes.Hidden);
        using(var run=Registry.CurrentUser.CreateSubKey(StartupCV+"Run"))
        using(var once=Registry.CurrentUser.CreateSubKey(StartupCV+"RunOnce"))
        using(var flags=Registry.CurrentUser.CreateSubKey(ApprovalRoot+"Run")){
            run.SetValue("Music player","demo");
            run.SetValue("Notes","demo2");
            run.SetValue("Custom status","example");
            once.SetValue("Finish setup","once");
            var off=new byte[12];off[0]=3;off[5]=19;flags.SetValue("Notes",off);
            flags.SetValue("Custom status",new byte[]{4,1});
            var inv=new StartupInventory();inv.Read(true);
            Check(inv.Rows.Count==6&&inv.Rows.Count(r=>r.Hidden)==2&&inv.Rows.Count(r=>r.Editable)==3,"startup scopes");
            var music=inv.Rows.Single(r=>r.Name=="Music player");
            var notes=inv.Rows.Single(r=>r.Name=="Notes");
            var shortcut=inv.Rows.Single(r=>r.Source=="My folder");
            Check(!notes.Enabled&&music.Enabled&&shortcut.Enabled,"Windows state");
            music.Pending=notes.Pending=true;
            run.SetValue("Notes","changed");
            bool failed=false;try{SaveStartup(new[]{music,notes});}catch{failed=true;}
            Check(failed&&flags.GetValue("Music player")==null&&off.SequenceEqual((byte[])flags.GetValue("Notes")),"startup rollback");
            run.SetValue("Notes","demo2");
            using(var main=new Pop(true))using(var d=main.StartupManager()){
                d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-4000,-4000);d.Show();Application.DoEvents();d.Refresh();
                var list=d.Controls.OfType<ListView>().Single();
                var filter=d.Controls.OfType<ComboBox>().Single();
                filter.SelectedIndex=2;
                Check(list.Items.Count==2,"hidden task and file");
                filter.SelectedIndex=0;
                foreach(ListViewItem row in list.Items){
                    var r=(StartupRow)row.Tag;
                    row.Checked=!row.Checked;
                    Check(r.Pending==r.Editable,"only editable entries selectable");
                }
                d.Controls.OfType<Button>().Single(x=>x.Text=="Discard").PerformClick();
                Check(!list.Items.Cast<ListViewItem>().Any(i=>((StartupRow)i.Tag).Pending),"discard");
                d.Refresh();
                using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("startup-preview.png");}
                filter.SelectedIndex=1;
                foreach(ListViewItem row in list.Items)row.Checked=!row.Checked;
                filter.SelectedIndex=6;Check(list.Items.Count==3,"pending changes");
                d.Controls.OfType<Button>().Single(x=>x.Text=="Apply changes").PerformClick();
                d.Close();
            }
            var after=new StartupInventory();after.Read(true);
            Check(after.Rows.Single(r=>r.Name=="Notes").Enabled&&!after.Rows.Single(r=>r.Name=="Music player").Enabled&&
                !after.Rows.Single(r=>r.Hidden&&!r.Task).Enabled,"startup toggles");
            Check(File.ReadAllText(file)=="sample"&&(string)run.GetValue("Music player")=="demo"&&(string)once.GetValue("Finish setup")=="once","startup originals");
            failed=false;try{notes.Change();}catch{failed=true;}
            Check(failed,"reject external flag changes");
        }
        File.Delete(file);Directory.Delete(folder);
        File.WriteAllText("startup-test.txt","Startup status, hidden filter, unsupported values, read-only protection, discard, enable, disable, conflict rollback and unchanged registrations passed.");
    }
#endif
}
