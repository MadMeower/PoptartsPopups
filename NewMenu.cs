using System;
using System.Linq;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows.Forms;
using System.Xml;

partial class Pop
{
    static readonly StringComparer CI = StringComparer.OrdinalIgnoreCase;
    static bool Editable(string id) { return id.Length>1 && id[0]=='.' && id.IndexOfAny(new[]{'\\','/'})<0; }
    static string[] Legacy(int mask) { return ids.Where((s,i)=>(mask & (1<<i))!=0).ToArray(); }
    static string[] Saved(RegistryKey p,string key)
    {
        if (p==null) return new string[0];
        return p.GetValue(key+"Classes") as string[] ?? Legacy((int)p.GetValue(key,0));
    }
    static void Persist(RegistryKey p,string key,IEnumerable<string> values)
    {
        var a=values.Distinct(CI).ToArray();
        p.SetValue(key+"Classes",a,RegistryValueKind.MultiString);
        p.SetValue(key,a.Aggregate(0,(m,s)=>m|Bit(s)));
    }
    static string[] Filter(string[] now,string[] hide,string[] original,string[] removed)
    {
        var skip=new HashSet<string>(hide.Where(Editable),CI);
        var restore=new HashSet<string>(removed.Where(Editable),CI);
        var list=now.Where(s=>!skip.Contains(s)).ToList();
        for(int i=original.Length-1;i>=0;i--){
            string s=original[i];
            if(!restore.Contains(s)||skip.Contains(s)||list.Contains(s,CI))continue;
            int at=-1;
            foreach(string next in original.Skip(i+1)){
                at=list.FindIndex(v=>CI.Equals(v,next));
                if(at>=0)break;
            }
            list.Insert(at<0?list.Count:at,s);
        }
        return list.ToArray();
    }
    // Apply and the background task must not race while changing the hide list.
    static T WithMenuLock<T>(Func<T> work)
    {
        using(var gate=new System.Threading.Mutex(false,@"Local\"+Product+"NewMenu"+Sid)){
            try{if(!gate.WaitOne(5000))throw new Exception("New menu cleanup is busy. Try again.");}
            catch(System.Threading.AbandonedMutexException){}
            try{return work();}finally{gate.ReleaseMutex();}
        }
    }
    static bool ReapplySavedNewMenu(bool automaticOnly=false,string source="Explorer restart",Action<string> notify=null)
    {
        return WithMenuLock(delegate{
        using(var prefs=Registry.CurrentUser.OpenSubKey(State,true)){
            if(automaticOnly&&(prefs==null||(int)prefs.GetValue("Delay",0)<=0))return false;
            var hide=Saved(prefs,"Hide");
            if(hide.Length==0)return false;
            try{Clean(prefs,hide,true,source,notify);}
            catch(Exception ex){
                RecordActivity("Errors","New menu repair failed during "+source+" ("+ex.GetType().Name+").");
                throw;
            }
            return true;
        }
        });
    }
    static string MenuNames(IEnumerable<string> extensions){
        return String.Join(", ",extensions.Select(id=>ids.Contains(id,CI)||CI.Equals(id,".zip")?NameFor(id):id));
    }
    static void Clean(RegistryKey prefs,string[] hide,bool login,string source="Apply",Action<string> notify=null)
    {
        using(var k=Registry.CurrentUser.OpenSubKey(Shell,true)){
            var now=Read(k);
            var owned=Saved(prefs,"Removed");
            var original=owned.Length==0?now:(prefs.GetValue("Original") as string[] ?? now);
            var added=now.Where(Editable).Intersect(hide,CI).ToArray();
            if(login && added.Length==0)return;
            var returned=added.Intersect(owned,CI).ToArray();
            if(returned.Length>0)RecordActivity("New menu","Reappeared — "+MenuNames(returned));
            var backup=Filter(original,new string[0],now,added.Except(original,CI).ToArray());
            var after=Filter(now,hide,backup,login?new string[0]:owned);
            if(after.Length==0 && now.Length>0)throw new Exception("Keep at least one New menu entry.");
            if(!Read(k).SequenceEqual(now))throw new Exception("Explorer changed the list. Refresh and try again.");
            prefs.SetValue("Original",backup,RegistryValueKind.MultiString);
            var pending=owned.Union(added,CI).ToArray();
            Persist(prefs,"Removed",pending);
            if(!now.SequenceEqual(after)){
                k.SetValue("Classes",after,RegistryValueKind.MultiString);
                if(!Read(k).SequenceEqual(after))throw new Exception("Could not verify Explorer's list.");
                if(added.Length>0){
                    string msg=(login?"Automatically hid ":"Hid ")+MenuNames(added)+" ("+source+").";
                    RecordActivity("New menu",msg);
                    if(notify!=null&&(int)prefs.GetValue("PatrolAlerts",0)==1)notify(msg);
                }
                var restored=after.Except(now,CI).ToArray();
                if(restored.Length>0)RecordActivity("New menu","Restored "+MenuNames(restored)+".");
            }
            if(!login)Persist(prefs,"Removed",pending.Intersect(hide,CI));
        }
    }
    static string NameFor(string id)
    {
        int i=Array.FindIndex(ids,v=>CI.Equals(v,id));
        if(i>=0)return labels[i];
        switch(id.ToLowerInvariant()){
            case ".zip":return "Compressed (zipped) Folder";
            case ".txt":return "Text Document";
            case ".bmp":return "Bitmap image";
            case ".lnk":return "Shortcut";
        }
        if(Editable(id))try{
            using(var k=Registry.ClassesRoot.OpenSubKey(id)){
                var prog=k==null?null:k.GetValue("") as string;
                if(!String.IsNullOrEmpty(prog))using(var t=Registry.ClassesRoot.OpenSubKey(prog)){
                    var name=t==null?null:t.GetValue("") as string;
                    if(!String.IsNullOrWhiteSpace(name)&&!name.StartsWith("@"))return name;
                }
            }
        }catch(Exception){}
        return id;
    }
    static HashSet<string> PackageItems()
    {
        var result=new HashSet<string>(CI);
        using(var pkgs=Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")){
            if(pkgs==null)return result;
            foreach(string name in pkgs.GetSubKeyNames())try{
                using(var pkg=pkgs.OpenSubKey(name)){
                    string path=pkg==null?null:pkg.GetValue("PackageRootFolder") as string;
                    if(String.IsNullOrEmpty(path)||path.StartsWith(@"\\"))continue;
                    using(var xml=XmlReader.Create(Path.Combine(path,"AppxManifest.xml"),new XmlReaderSettings{XmlResolver=null,DtdProcessing=DtdProcessing.Prohibit})){
                        while(xml.Read()){
                            if(xml.NodeType!=XmlNodeType.Element||xml.LocalName!="FileType"||!xml.HasAttributes)continue;
                            bool found=false;
                            while(xml.MoveToNextAttribute())if(xml.LocalName=="ShellNewFileName")found=true;
                            xml.MoveToElement();
                            if(found){string ext=xml.ReadString().Trim();if(Editable(ext))result.Add(ext);}
                        }
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}catch(XmlException){}
        }
        return result;
    }
    Panel newList;
    Dictionary<string,CheckBox> rows=new Dictionary<string,CheckBox>(CI);
    Button applyNew,restoreNew;
    bool conflict;
    void Populate(string[] live,string[] selected,string[] owned,HashSet<string> apps)
    {
        newList.SuspendLayout();
        try{
            while(newList.Controls.Count>0)newList.Controls[0].Dispose();
            rows.Clear();
            var registeredGoogle=ids.Where(id=>{using(var k=Registry.ClassesRoot.OpenSubKey(id+@"\ShellNew"))return k!=null;});
            var items=live.Union(apps,CI).Union(registeredGoogle,CI).Union(selected,CI).Union(owned,CI).OrderBy(s=>CI.Equals(s,"Folder")?0:live.Contains(s,CI)?1:apps.Contains(s)?2:3);
            int w=newList.Width, h=Math.Max(32,newList.Font.Height*2);
            foreach(string id in items){
                bool managed=apps.Contains(id), enabled=Editable(id)&&!managed;
                bool present=live.Contains(id,CI);
                string info=managed?"App-managed":!enabled?"Protected":present?id:owned.Contains(id,CI)?"Hidden":"Off menu";
                int y=rows.Count*h;
                var row=new CheckBox{Text="  "+NameFor(id),UseMnemonic=false,Checked=selected.Contains(id,CI),Enabled=enabled,
                    Font=newList.Font,AutoEllipsis=true,Bounds=new Rectangle(3,y,w*65/100,h)};
                var tag=new Label{Text=info,UseMnemonic=false,TextAlign=ContentAlignment.MiddleRight,AutoEllipsis=true,
                    ForeColor=enabled?Purple:Muted,Font=newList.Font,Bounds=new Rectangle(w*66/100,y,w*34/100-23,h)};
                row.CheckedChanged+=Edited;rows.Add(id,row);newList.Controls.Add(row);newList.Controls.Add(tag);
            }
        }finally{newList.ResumeLayout();}
    }
    void RefreshNew(bool saved)
    {
        applyNew.Enabled=restoreNew.Enabled=false;
        try{
            using(var k=Registry.CurrentUser.OpenSubKey(Shell))
            using(var p=Registry.CurrentUser.OpenSubKey(State)){
                var selected=Saved(p,"Hide");var owned=Saved(p,"Removed");
                Populate(Read(k),selected,owned,PackageItems());
                int seconds=p==null?60:(int)p.GetValue("Delay",60);
                automatic.Checked=seconds>0;delay.Value=seconds>0?seconds:60;delay.Enabled=automatic.Checked;
                applyNew.Enabled=true;restoreNew.Enabled=selected.Length+owned.Length>0;
                status.ForeColor=conflict?Color.SaddleBrown:Muted;
                status.Text=conflict?"Another task hides Google entries at sign-in.":saved?"Saved. Reopen the New menu to check your changes.":"App-managed items are read-only. Folder stays available.";
            }
        }catch(Exception ex){status.Text=ex.Message;}finally{RememberNew();}
    }
    void SaveNew(bool restore)
    {
        try{
            var selected=rows.Where(pair=>!restore&&pair.Value.Checked&&Editable(pair.Key)).Select(pair=>pair.Key).ToArray();
            Save(selected,selected.Length!=0&&automatic.Checked?(int)delay.Value:0);
            RefreshNew(true);
        }catch(Exception ex){if(batchSaving)throw;Error(ex);}
    }
    void BuildNew(bool preview)
    {
        Caption("Hide from the New menu",27,108,328,35,14,Ink,true);
        var refresh=Put(new Button{FlatStyle=FlatStyle.Flat},358,111,96,30,"Refresh",9,true);
        refresh.ForeColor=Purple;refresh.FlatAppearance.BorderSize=0;
        Caption("Check to hide. Uncheck to restore hidden entries.",28,144,430,27,10,Muted);
        newList=Put(new Panel{AutoScroll=true},28,176,426,204,"",10);
        Put(new Panel{BackColor=Color.Lavender},28,385,426,1,"",9);
        automatic=Put(new CheckBox(),31,391,238,36,"  Run once after sign-in",10,true);
        delay=Put(new NumericUpDown{Minimum=1,Maximum=3600},291,396,85,30,"",10);
        Caption("seconds",383,391,80,36,9,Muted);
        var timing=Caption("",28,426,426,22,9,Muted);
        EventHandler updateTiming=(o,e)=>{
            delay.Enabled=automatic.Checked;
            timing.Text=automatic.Checked
                ? "Apply works immediately. Sign-in cleanup waits "+delay.Value+(delay.Value==1?" second.":" seconds.")
                : "Apply works immediately. Sign-in cleanup is off.";
        };
        automatic.CheckedChanged+=updateTiming;
        delay.ValueChanged+=updateTiming;
        updateTiming(null,EventArgs.Empty);
        status=Caption("",28,448,426,31,9,Muted);
        restoreNew=ActionButton("Restore entries",28,179,false);
        applyNew=ActionButton("Apply changes",259,195,true);
        applyNew.Click+=(o,e)=>SaveNew(false);restoreNew.Click+=(o,e)=>RestoreSection(0,()=>SaveNew(true));
        refresh.Click+=(o,e)=>{if(CanReset(0))ReloadPage(0);};
        if(!preview){
            try{dynamic donut=FindTask(Root(),"Donut Menu Cleanup");conflict=donut!=null&&donut.Enabled;}catch{}
            try{ReapplySavedNewMenu(true,"app launch");}
            catch(Exception ex){RefreshNew(false);status.ForeColor=Color.SaddleBrown;status.Text="Could not reapply. "+ex.Message;return;}
            RefreshNew(false);
        }
    }
}

