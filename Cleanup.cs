using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using Microsoft.Win32;

partial class Pop {
#if TEST
    const string CU=Shell+@"\Cleanup\";
#else
    const string CU="";
#endif
    const string CV=CU+@"Software\Microsoft\Windows\CurrentVersion\";
    const string Adv=CV+@"Explorer\Advanced", ContentKey=CV+"ContentDeliveryManager";
    const string ShellConfirm="RecycleConfirmation";
    [DllImport("shell32.dll",EntryPoint="SHGetSetSettings")]
    static extern void ShellSetting(IntPtr buffer,uint mask,[MarshalAs(UnmanagedType.Bool)]bool write);
    static int ConfirmSetting(int? update){
#if TEST
        using(var k=Registry.CurrentUser.CreateSubKey(CU+"Recycle")){
            if(update.HasValue)k.SetValue("Confirm",update.Value);
            return (int)k.GetValue("Confirm",0);
        }
#else
        var buf=Marshal.AllocHGlobal(128);
        try{
            for(int i=0;i<128;i+=4)Marshal.WriteInt32(buf,i,0);
            if(update.HasValue){
                Marshal.WriteInt32(buf,update.Value==0?4:0);
                ShellSetting(buf,4,true);
            }
            ShellSetting(buf,4,false);
            return (Marshal.ReadInt32(buf)&4)==0?1:0;
        }finally{Marshal.FreeHGlobal(buf);}
#endif
    }
    // Type prefix preserves missing values, numeric strings and DWORDs separately.
    class Adjustment{
        public string Path,Name,Desired,Id,Seen;
        public bool MissingKey;
        public Adjustment(string path,string name,object value){
            Path=path;Name=name;Desired=Encode(value);
            Id="Cleanup."+path.Substring(CU.Length).Replace('\\','.')+"."+name;
        }
        static string Encode(object v){
            if(v==null)return "-";
            if(v is int)return "i"+v;
            if(v is string)return "s"+v;
            throw new Exception("Unsupported value type.");
        }
        public string Read(){
            if(Name==ShellConfirm)return Encode(ConfirmSetting(null));
            using(var key=Registry.CurrentUser.OpenSubKey(Path)){
                MissingKey=key==null;
                if(key==null||!key.GetValueNames().Contains(Name,CI))return "-";
                var kind=key.GetValueKind(Name);
                if(kind!=RegistryValueKind.DWord&&kind!=RegistryValueKind.String)
                    throw new InvalidOperationException("Unexpected type for "+Name);
                return Encode(key.GetValue(Name));
            }
        }
        public string Target(string old){
            if(Desired!="s@sticky"&&Desired!="s@num"){
                if(old!="-"&&old[0]!=Desired[0])throw new Exception("Unexpected type for "+Name);
                return Desired;
            }
            uint flags;
            if(!old.StartsWith("s")||!uint.TryParse(old.Substring(1),out flags))
                throw new Exception("Windows has no readable "+Name+" preference.");
            return "s"+(Desired=="s@sticky"?flags&~4u:flags|2u);
        }
        public void Write(string value,bool removeEmpty){
            if(Name==ShellConfirm)ConfirmSetting(int.Parse(value.Substring(1)));
            else if(value=="-"){
                bool empty=false;
                using(var k=Registry.CurrentUser.OpenSubKey(Path,true)){
                    if(k!=null){k.DeleteValue(Name,false);empty=k.ValueCount==0&&k.SubKeyCount==0;}
                }
                if(removeEmpty&&empty)Registry.CurrentUser.DeleteSubKey(Path,false);
            }else using(var k=Registry.CurrentUser.CreateSubKey(Path)){
                if(value[0]=='s')k.SetValue(Name,value.Substring(1),RegistryValueKind.String);
                else k.SetValue(Name,int.Parse(value.Substring(1)),RegistryValueKind.DWord);
            }
            if(Read()!=value)throw new Exception("Windows did not keep the change to "+Name);
        }
        public string[] Backup(RegistryKey p){
            var saved=p==null?null:p.GetValue(Id) as string[];
            if(saved!=null&&(saved.Length!=3||saved[0].Length==0||saved[1].Length==0))throw new Exception("Invalid backup for "+Name);
            return saved;
        }
        public void Apply(RegistryKey p,bool enable,Stack<Action> undo){
            var old=Read();bool missing=MissingKey;
            if(old!=Seen)throw new Exception("A setting changed outside Poptart. Reopen Cleanup before applying.");
            var backup=Backup(p);
            bool owned=backup!=null&&old==backup[1];
            if(!enable&&!owned)return;
            string next=enable?Target(old):backup[0];
            if(next==old)return;
            undo.Push(delegate{
                if(Read()==next)Write(old,missing);
                if(backup==null)p.DeleteValue(Id,false);else p.SetValue(Id,backup);
            });
            if(enable)p.SetValue(Id,new[]{old,next,missing?"1":"0"});
            Write(next,!enable&&backup[2]=="1");
            if(!enable)p.DeleteValue(Id,false);
        }
    }
    class Tweak{
        public string Section,Label,Help,Reason;
        public bool Recommended,Managed,Already,Selected;
        public Adjustment[] Parts;
        public Tweak(string group,string label,string help,bool suggest,int min,params Adjustment[] parts){
            Section=group;Label=label;Help=help;Recommended=suggest;Parts=parts;
#if !TEST
            if(min>buildNumber())Reason="Requires a newer Windows build.";
#endif
        }
        public void Inspect(RegistryKey p){
            Managed=false;Already=true;
            try{
                foreach(var part in Parts){
                    var old=part.Seen=part.Read();
                    var saved=part.Backup(p);
                    Managed|=saved!=null&&saved[1]==old;
                    Already&=part.Target(old)==old;
                }
            }catch(Exception ex){Reason=ex.Message;Already=false;}
            Selected=Managed;
        }
    }
    static Tweak[] CleanupOptions(){
        var rows=new List<Tweak>();
        string category="Taskbar";
        Func<string,string,object,Adjustment> reg=(path,name,value)=>new Adjustment(path,name,value);
        Action<string,string,bool,int,Adjustment[]> add=(text,note,pick,min,values)=>rows.Add(new Tweak(category,text,note,pick,min,values));
        Action<string,string,int,bool,int,string> advanced=(label,name,val,pick,min,help)=>add(label,help,pick,min,new[]{reg(Adv,name,val)});
        advanced("Move Start and taskbar icons to the left","TaskbarAl",0,false,22000,"Align the main taskbar to the left.");
        advanced("Hide Widgets and weather","TaskbarDa",0,true,22000,"Remove the Widgets button. Win+W still opens Widgets.");
        advanced("Hide Task View","ShowTaskViewButton",0,false,10240,"Keep Win+Tab available without the taskbar button.");
        add("Hide or shrink taskbar search","Choose Hide or Icon only when you check this row. Win+S still opens Search.",false,10240,new[]{reg(CV+"Search","SearchboxTaskbarMode",0)});
        advanced("Never combine taskbar buttons","TaskbarGlomLevel",2,false,22631,"Give each window a labeled button on the main taskbar.");
        advanced("Show seconds on the clock","ShowSecondsInSystemClock",1,false,22631,"The clock updates every second, which can use more battery.");
        advanced("Stop taskbar buttons flashing","TaskbarFlashing",0,false,22000,"Apps can still send notifications.");
        advanced("Hide taskbar notification badges","TaskbarBadges",0,false,14393,"Hide counts on app icons. This does not silence notifications.");
        add("Add End task to the taskbar menu","Adds a force-quit command. Using it can lose unsaved work.",false,22631,new[]{reg(Adv+@"\TaskbarDeveloperSettings","TaskbarEndTask",1)});
        category="Explorer";
        foreach(var entry in new[]{
            new[]{"Gallery","{e88865ea-0e1c-4e20-9aa6-edcd0212c87c}"},
            new[]{"Home","{f874310e-b6b7-47dc-bc84-b9e6b38f5903}"},
            new[]{"OneDrive","{018D5C66-4533-4307-9B53-224DE2ED1FE6}"}}){
            string cls=@"CLSID\"+entry[1];
            add("Hide "+entry[0]+" in Explorer’s sidebar","Experimental. Changes the sidebar pin only. Files and syncing stay in place.",false,10240,new[]{reg(CU+@"Software\Classes\"+cls,"System.IsPinnedToNameSpaceTree",0)});
#if !TEST
            using(var key=Registry.ClassesRoot.OpenSubKey(cls))if(key==null||!(key.GetValue("System.IsPinnedToNameSpaceTree") is int))rows.Last().Reason="No compatible sidebar pin was found.";
#endif
        }
        add("Show drive letters before drive names","For example, (D:) Photos. Some Explorer views ignore this.",false,10240,new[]{reg(CV+"Explorer","ShowDriveLettersFirst",4)});
        add("Confirm before moving files to the Recycle Bin","Ask for confirmation before recycling files.",false,10240,new[]{reg(CU+"Shell",ShellConfirm,1)});
        foreach(string verb in new[]{"Copy","Move"}){
            string id="{C2FBB63"+(verb=="Copy"?"0":"1")+"-2971-11D1-A18C-00C04FD75D13}";
            string path=@"AllFilesystemObjects\shellex\ContextMenuHandlers\Poptart"+verb+"To";
            add("Add "+verb+" to folder…","Adds a folder picker to the classic right-click menu under Show more options.",false,10240,new[]{reg(CU+@"Software\Classes\"+path,"",id)});
#if !TEST
            using(var cls=Registry.ClassesRoot.OpenSubKey(@"CLSID\"+id))if(cls==null)rows.Last().Reason="The Windows handler is missing.";
            using(var existing=Registry.ClassesRoot.OpenSubKey(path))if(existing!=null&&!object.Equals(existing.GetValue(""),id))rows.Last().Reason="Another menu handler already uses this name.";
#endif
        }
        category="Prompts";
        add("Skip “Finish setting up your device”","Reduce setup reminders after sign-in.",true,19041,new[]{reg(CV+"UserProfileEngagement","ScoobeSystemSettingEnabled",0)});
        add("Skip the welcome screen after updates","Skip the Windows welcome experience after updates.",true,10240,new[]{reg(ContentKey,"SubscribedContent-310093Enabled",0)});
        add("Turn off Windows tips and suggestions","Leave ordinary app notifications alone.",true,10240,new[]{reg(ContentKey,"SubscribedContent-338389Enabled",0),reg(ContentKey,"SoftLandingEnabled",0)});
        add("Reduce Start menu app promotions","Turn off suggested apps and promotional recommendations. Recent files have separate settings.",true,22631,new[]{reg(Adv,"Start_IrisRecommendations",0),reg(ContentKey,"SystemPaneSuggestionsEnabled",0)});
        add("Hide lock screen tips and trivia","For the picture or slideshow lock screen. Spotlight can still show content.",true,10240,new[]{reg(ContentKey,"RotatingLockScreenOverlayEnabled",0)});

        category="Input and windows";
        add("Disable the five-Shift Sticky Keys shortcut","Keeps your existing Sticky Keys accessibility settings. Only the shortcut changes.",false,10240,new[]{reg(CU+@"Control Panel\Accessibility\StickyKeys","Flags","@sticky")});
        string mouse=CU+@"Control Panel\Mouse";
        add("Disable mouse acceleration","Turn off Enhance pointer precision. Sign out and back in to refresh pointer settings.",false,10240,new[]{reg(mouse,"MouseSpeed","0"),reg(mouse,"MouseThreshold1","0"),reg(mouse,"MouseThreshold2","0")});
        advanced("Disable shaking to minimize other windows","DisallowShaking",1,false,22000,"Keep other windows open when you shake a title bar.");
        advanced("Hide Snap layouts over the maximize button","EnableSnapAssistFlyout",0,false,22000,"Hovering over Maximize will no longer suggest layouts. Win+Z stays available.");
        advanced("Hide the Snap bar at the top of the screen","EnableSnapBar",0,false,22621,"Hide the layout bar when dragging a window to the top edge.");
        category="Everyday";
        add("Enable clipboard history","Windows keeps copied items, potentially including sensitive text. Use Win+V. No cloud sync is enabled.",false,17763,new[]{reg(CU+@"Software\Microsoft\Clipboard","EnableClipboardHistory",1)});
        add("Start with Num Lock on","Ask Windows to enable Num Lock for your account at sign-in. Hardware and Fast Startup may override it.",false,10240,new[]{reg(CU+@"Control Panel\Keyboard","InitialKeyboardIndicators","@num")});
        add("Stop reopening apps after sign-in","Affects restartable apps. Apps registered for startup still launch.",false,19041,new[]{reg(CU+@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon","RestartApps",0)});
        add("Use the classic Alt+Tab switcher","Experimental. Restore the older window switcher on supported versions.",false,10240,new[]{reg(CV+"Explorer","AltTabSettings",1)});
#if !TEST
        if(buildNumber()>=26100)rows.Last().Reason="Classic Alt+Tab is unavailable on this Windows build.";
#endif
        return rows.ToArray();
    }
    static void ApplyCleanup(IEnumerable<Tweak> items,bool restore){
        using(var p=Registry.CurrentUser.CreateSubKey(State)){
            var undo=new Stack<Action>();
            var changes=new List<string>();
            try{
                foreach(var t in items){
                    if(!restore&&(t.Reason!=null||t.Selected==t.Managed))continue;
                    int before=undo.Count;
                    foreach(var part in t.Parts){
                        if(restore){
                            var backup=part.Backup(p);
                            if(backup==null)continue;
                            try{part.Seen=part.Read();}catch(InvalidOperationException){continue;}
                            if(part.Seen!=backup[1]){p.DeleteValue(part.Id,false);continue;}
                        }
                        part.Apply(p,!restore&&t.Selected,undo);
                    }
                    if(undo.Count>before)changes.Add((!restore&&t.Selected?"Applied — ":"Restored previous setting — ")+t.Label);
                }
                RecordActivity("Settings",changes.ToArray());
            }catch(Exception error){
                string failed="";
                while(undo.Count>0)try{undo.Pop()();}catch(Exception ex){failed=" Rollback error: "+ex.Message;}
                RecordActivity("Errors",failed==""?"Cleanup did not complete. Changes rolled back.":"Cleanup failed. Check settings for incomplete rollback.");
                throw new Exception(error.Message+failed);
            }
        }
    }
    static void RestoreCleanup(){
        using(var p=Registry.CurrentUser.OpenSubKey(State))if(p==null||!p.GetValueNames().Any(x=>x.StartsWith("Cleanup.")))return;
        ApplyCleanup(CleanupOptions(),true);
    }
    static void ChooseSearchMode(Tweak t,int mode){
        t.Parts[0].Desired=mode==0?"i0":"i1";
        t.Label=mode==0?"Hide taskbar search":"Show only the Search icon";
    }
    static int AskSearchMode(Form owner){
        using(var prompt=new Form{Text="Taskbar search",ClientSize=new Size(396,116),FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,Font=owner.Font,MinimizeBox=false,MaximizeBox=false,ShowInTaskbar=false}){
            prompt.Controls.Add(new Label{Text="How should Search appear on the taskbar?",Bounds=new Rectangle(15,16,370,33)});
            var hide=new Button{Text="Hide",Bounds=new Rectangle(15,58,112,38),DialogResult=DialogResult.Yes};
            var icon=new Button{Text="Icon only",Bounds=new Rectangle(140,58,112,38),DialogResult=DialogResult.No};
            var cancel=new Button{Text="Cancel",Bounds=new Rectangle(265,58,112,38),DialogResult=DialogResult.Cancel};
            prompt.Controls.AddRange(new Control[]{hide,icon,cancel});prompt.CancelButton=cancel;
            var answer=prompt.ShowDialog(owner);
            return answer==DialogResult.Yes?0:answer==DialogResult.No?1:-1;
        }
    }
    Form CleanupDialog(){
        var d=new Form{Text=Brand,Icon=Icon,ClientSize=new Size(635,647),MaximizeBox=false,MinimizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,
            StartPosition=FormStartPosition.CenterParent,BackColor=Color.White,ForeColor=Ink,Font=new Font("Segoe UI",10),ShowInTaskbar=false};
        Func<string,int,int,int,int,Label> label=(text,x,y,width,height)=>{
            var c=new Label{Text=text,ForeColor=Muted,Bounds=new Rectangle(x,y,width,height)};d.Controls.Add(c);return c;
        };
        var title=label("Poptart’s Recommended Cleanup",21,15,600,38);title.Font=new Font("Segoe UI",17,FontStyle.Bold);title.ForeColor=Ink;
        label("Check a change to apply it. Uncheck a managed change to restore it.",24,56,600,26);
        var category=new ComboBox{Bounds=new Rectangle(24,92,195,31),DropDownStyle=ComboBoxStyle.DropDownList};
        d.Controls.Add(category);
        Func<string,int,int,int,bool,Button> button=(text,x,y,width,primary)=>{
            var b=new Button{Text=text,Bounds=new Rectangle(x,y,width,y<120?34:43),FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
                BackColor=primary?Purple:Color.White,ForeColor=primary?Color.White:Purple,Font=new Font("Segoe UI",9.5f,FontStyle.Bold)};
            b.FlatAppearance.BorderColor=Color.Lavender;d.Controls.Add(b);return b;
        };
        var recommend=button("Select recommended",230,88,200,false);
        var reset=button("Discard selections",440,88,171,false);
        var list=new ListView{View=View.Details,CheckBoxes=true,FullRowSelect=true,HideSelection=false,MultiSelect=false,
            Bounds=new Rectangle(24,135,587,319),HeaderStyle=ColumnHeaderStyle.Nonclickable,BorderStyle=BorderStyle.FixedSingle};
        list.Columns.Add("Windows preference",414);list.Columns.Add("Status",143);
        var spacing=new ImageList{ImageSize=new Size(1,28)};list.SmallImageList=spacing;d.Disposed+=(o,e)=>spacing.Dispose();
        d.Controls.Add(list);
        var info=label("",25,466,585,58);
        var status=label("",25,522,590,57);status.ForeColor=Ink;
        var restore=button("Restore my previous settings",24,584,277,false);
        var apply=button("Apply changes",422,584,189,true);
        Tweak[] options=null;bool busy=false;
        category.Items.Add("All settings");category.Items.Add("Pending changes");
        category.Items.AddRange(CleanupOptions().Select(t=>t.Section).Distinct().ToArray());
        Func<Tweak,string> state=t=>t.Reason!=null?"Unavailable":t.Selected!=t.Managed?(t.Selected?"Will apply":"Will restore"):t.Managed?"Managed":t.Already?"Already set":"Unchanged";
        Action count=()=>{
            int changes=options.Count(t=>t.Selected!=t.Managed);
            apply.Enabled=changes>0;reset.Enabled=changes>0;
            restore.Enabled=options.Any(t=>t.Managed);
            status.Text=changes==0?"Nothing pending. Select a row for details. Gray rows are already set or unavailable.":changes+" pending across all categories. Review Pending changes before applying.";
        };
        Action show=()=>{
            busy=true;list.BeginUpdate();list.Items.Clear();
            foreach(var t in options){
                if(category.SelectedIndex==1?t.Selected==t.Managed:category.SelectedIndex>1&&t.Section!=category.Text)continue;
                var row=new ListViewItem(t.Label){Tag=t,Checked=t.Selected||t.Already&&t.Reason==null,ForeColor=t.Reason!=null||t.Already&&!t.Managed?SystemColors.GrayText:Ink};
                row.SubItems.Add(state(t));list.Items.Add(row);
            }
            list.EndUpdate();busy=false;
            info.Text=category.SelectedIndex==1?"Uncheck anything you want to leave alone, then click Apply changes.":"Select recommended previews changes to Widgets and Windows prompts. Nothing changes until you click Apply changes.";
            count();
        };
        Action load=()=>{
            options=CleanupOptions();
            using(var p=Registry.CurrentUser.OpenSubKey(State))foreach(var t in options){
                t.Inspect(p);
                var a=t.Parts[0];
                if(a.Name=="SearchboxTaskbarMode"){
                    if(t.Managed)ChooseSearchMode(t,a.Seen=="i1"?1:0);
                    else t.Already=false;
                }
            }
            if(category.SelectedIndex<0||category.SelectedIndex==1)category.SelectedIndex=0;else show();
        };
        category.SelectedIndexChanged+=(o,e)=>show();
        list.SelectedIndexChanged+=(o,e)=>{if(list.SelectedItems.Count>0){
            var t=(Tweak)list.SelectedItems[0].Tag;info.Text=t.Reason??t.Help;
        }};
        list.ItemCheck+=(o,e)=>{
            if(busy)return;
            var row=list.Items[e.Index];var t=(Tweak)row.Tag;
            info.Text=t.Reason??t.Help;
            if(t.Reason!=null||t.Already&&!t.Managed){e.NewValue=e.CurrentValue;return;}
            if(t.Parts[0].Name=="SearchboxTaskbarMode"&&!t.Managed&&e.NewValue==CheckState.Checked){
                int mode=AskSearchMode(d);
                if(mode<0||t.Parts[0].Seen=="i"+mode){
                    e.NewValue=e.CurrentValue;
                    if(mode>=0)info.Text="That search style is already in use.";
                    return;
                }
                ChooseSearchMode(t,mode);row.Text=t.Label;
            }
            t.Selected=e.NewValue==CheckState.Checked;row.SubItems[1].Text=state(t);count();
        };
        recommend.Click+=(o,e)=>{
            foreach(var t in options)if(t.Recommended&&t.Reason==null&&!t.Already)t.Selected=true;
            if(options.Any(t=>t.Selected!=t.Managed))category.SelectedIndex=1;
            show();
        };
        reset.Click+=(o,e)=>{foreach(var t in options)t.Selected=t.Managed;category.SelectedIndex=0;show();};
        Action<bool> save=all=>{
            try{
                ApplyCleanup(options,all);load();
                status.Text="Saved. Restart Explorer from the main window. Some settings take effect after signing out and back in.";
            }catch(Exception ex){load();Error(ex);}
        };
        apply.Click+=(o,e)=>save(false);
        restore.Click+=(o,e)=>{if(MessageBox.Show(d,"Restore all Cleanup changes across categories? Changes made elsewhere will be kept.",Brand,MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)save(true);};
        load();return d;
    }
#if TEST
    static void SeedCleanup(){
        using(var k=Registry.CurrentUser.CreateSubKey(CU+@"Control Panel\Accessibility\StickyKeys"))k.SetValue("Flags","510");
        using(var k=Registry.CurrentUser.CreateSubKey(CU+@"Control Panel\Keyboard"))k.SetValue("InitialKeyboardIndicators","2147483648");
        using(var k=Registry.CurrentUser.CreateSubKey(Adv))k.SetValue("TaskbarAl",1);
    }
    static void InspectAll(Tweak[] rows){
        using(var p=Registry.CurrentUser.OpenSubKey(State))foreach(var t in rows)t.Inspect(p);
    }
    static void TestCleanup(){
        SeedCleanup();var rows=CleanupOptions();InspectAll(rows);
        var parts=rows.SelectMany(t=>t.Parts).ToArray();
        Check(parts.Select(a=>a.Id).Distinct().Count()==parts.Length,"distinct backups");
        Check(parts.All(a=>a.Path.StartsWith(CU)),"fixture only");
        var before=parts.Select(a=>a.Seen).ToArray();
        var search=rows.Single(t=>t.Parts[0].Name=="SearchboxTaskbarMode");
        ChooseSearchMode(search,1);search.Selected=true;ApplyCleanup(rows,false);
        Check(search.Parts[0].Read()=="i1","search icon");RestoreCleanup();
        ChooseSearchMode(search,0);InspectAll(rows);
        using(var main=new Pop(true))using(var d=main.CleanupDialog()){
            d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-4000,-4000);d.Show();d.Refresh();
            d.Controls.OfType<Button>().Single(b=>b.Text=="Select recommended").PerformClick();
            var list=d.Controls.OfType<ListView>().Single();
            Check(list.Items.Count==6&&list.CheckedItems.Count==6,"suggestions");
            d.Refresh();
            using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("cleanup-preview.png");}
            list.Items[0].Checked=false;
            d.Controls.OfType<Button>().Single(b=>b.Text=="Apply changes").PerformClick();
            InspectAll(rows);Check(rows.Count(t=>t.Managed)==5,"exclude a suggestion");
            d.Close();
        }
        RestoreCleanup();InspectAll(rows);
        foreach(var row in rows){
            Check(row.Reason==null,row.Label+" "+row.Reason);
            row.Selected=true;ApplyCleanup(rows,false);
            Check(row.Parts.All(a=>a.Read()==a.Target(a.Seen)),row.Label);
            InspectAll(rows);row.Selected=false;ApplyCleanup(rows,false);InspectAll(rows);
            Check(before.SequenceEqual(parts.Select(a=>a.Read())),"undo "+row.Label);
        }
        foreach(var row in rows)row.Selected=true;
        using(var k=Registry.CurrentUser.CreateSubKey(Adv))k.SetValue("ShowTaskViewButton",1);
        bool conflict=false;try{ApplyCleanup(rows,false);}catch{conflict=true;}
        Check(conflict&&parts[0].Read()=="i1"&&parts[1].Read()=="-","rollback");
        using(var k=Registry.CurrentUser.CreateSubKey(Adv))k.DeleteValue("ShowTaskViewButton");
        ApplyCleanup(rows,false);
        Check(parts.Single(a=>a.Name=="Flags").Read()=="s506"&&parts.Single(a=>a.Name=="InitialKeyboardIndicators").Read()=="s2147483650","preserve flags");
        using(var k=Registry.CurrentUser.CreateSubKey(Adv))k.SetValue("TaskbarAl",3);
        RestoreCleanup();Check(parts[0].Read()=="i3","respect external change");
        SeedCleanup();Check(before.SequenceEqual(parts.Select(a=>a.Read())),"full restore");
        System.IO.File.WriteAllText("cleanup-test.txt",rows.Length+" tweaks, "+parts.Length+" settings, UI recommendations, manual exclusions, conflict rollback, flag masks, external edits and restore passed.");
    }
    static void ArmCleanupUninstall(){
        var rows=CleanupOptions();InspectAll(rows);foreach(var t in rows)t.Selected=true;ApplyCleanup(rows,false);
    }
    static bool CleanupRestored(){
        var rows=CleanupOptions();
        return rows.SelectMany(t=>t.Parts).All(a=>a.Read()==(a.Name=="Flags"?"s510":a.Name=="InitialKeyboardIndicators"?"s2147483648":a.Name=="TaskbarAl"?"i1":a.Name==ShellConfirm?"i0":"-"));
    }
#endif
}
