using System.Diagnostics;
using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.Win32;
using System.Runtime.InteropServices;

partial class Pop
{
#if TEST
    const string ExplorerPathKey=Shell;
    const string Advanced=Shell;
    const string ClassicKey=Shell+@"\Classic";
#else
    const string ExplorerPathKey=@"Software\Microsoft\Windows\CurrentVersion\Explorer";
    const string Advanced=ExplorerPathKey+@"\Advanced";
    const string ClassicKey=@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
#endif
    class Preference
    {
        public readonly string Path,Name,Label;
        public readonly int On,Off;
        public readonly bool DefaultOn;
        public Preference(string text,string name,int on,int off,bool advanced=true,bool defaultOn=false,string path=null){
            Label=text;Name=name;Path=path??(advanced?Advanced:ExplorerPathKey);On=on;Off=off;DefaultOn=defaultOn;
        }
        public int? Read(){
            using(var k=Registry.CurrentUser.OpenSubKey(Path)){
                if(k==null||!k.GetValueNames().Contains(Name,CI))return null;
                object raw=k.GetValue(Name);
                if(!(raw is int))throw new Exception("Unexpected Explorer value for "+Name);
                return (int)raw;
            }
        }
        string Backup {get{return "Before."+Name;}}
        public bool Owned(RegistryKey p){return p!=null && p.GetValue(Backup)!=null;}
        public void Set(RegistryKey p,int? expected,bool enabled){
            int value=enabled?On:Off;
            if(Read()!=expected)throw new Exception("Explorer settings changed. Reopen this tab.");
            if(!Owned(p)||!object.Equals(p.GetValue("Applied."+Name),expected))
                p.SetValue(Backup,expected.HasValue?expected.Value.ToString():"absent");
            p.SetValue("Applied."+Name,value);
            using(var k=Registry.CurrentUser.CreateSubKey(Path))k.SetValue(Name,value);
            if(Read()!=value)throw new Exception("Windows did not keep "+Name);
            if(expected!=value)RecordActivity("Settings",(enabled?"Enabled — ":"Turned off — ")+Label);
        }
        public void Restore(RegistryKey p){
            if(!Owned(p))return;
            var raw=Read();
            if(raw.HasValue&&object.Equals(p.GetValue("Applied."+Name),raw.Value)){
                string before=(string)p.GetValue(Backup);
                using(var k=Registry.CurrentUser.OpenSubKey(Path,true)){
                    if(before=="absent")k.DeleteValue(Name,false);
                    else k.SetValue(Name,int.Parse(before));
                }
                if(Read()!=(before=="absent"?(int?)null:int.Parse(before)))throw new Exception("Could not restore "+Name);
                RecordActivity("Settings","Restored previous setting — "+Label);
            }
            p.DeleteValue(Backup,false);p.DeleteValue("Applied."+Name,false);
        }
    }
    static readonly Preference[] prefsList={
        new Preference("Show file extensions","HideFileExt",0,1),
        new Preference("Show hidden files and folders","Hidden",1,2),
        new Preference("Open File Explorer to This PC","LaunchTo",1,2),
        new Preference("Hide recent files from Home","ShowRecent",0,1,false),
        new Preference("Hide frequent folders from Home","ShowFrequent",0,1,false),
        new Preference("Use compact spacing","UseCompactMode",1,0),
        new Preference("Hide item selection checkboxes","AutoCheckSelect",0,1,true,true),
        new Preference("Expand the sidebar to the current folder","NavPaneExpandToCurrentFolder",1,0),
        new Preference("Show full path in the title bar","FullPath",1,0,true,false,Cabinet),
        new Preference("Reopen folder windows at sign-in","PersistBrowsers",1,0),
        new Preference("Show thumbnails instead of icons","IconsOnly",0,1,true,true),
        new Preference("Hide empty drives","HideDrivesWithNoMedia",1,0,true,true),
        new Preference("Hide sync provider notifications","ShowSyncProviderNotifications",0,1)
    };
    const string classicOwner="CreatedClassic";
    static bool ClassicOwned(RegistryKey p){return p!=null&&object.Equals(p.GetValue(classicOwner),1);}
    static bool ClassicPresent(){
        using(var k=Registry.CurrentUser.OpenSubKey(ClassicKey))return k!=null;
    }
    static bool ClassicExact(){
        using(var k=Registry.CurrentUser.OpenSubKey(ClassicKey))
        using(var s=k==null?null:k.OpenSubKey("InprocServer32"))
            return s!=null&&k.ValueCount==0&&k.SubKeyCount==1&&s.ValueCount==1&&s.SubKeyCount==0&&
                object.Equals(s.GetValue(""),"")&&s.GetValueKind("")==RegistryValueKind.String;
    }
    static void SetClassic(RegistryKey p,bool on){
        if(on){
            if(ClassicPresent())throw new Exception("A classic menu override already exists.");
            using(var k=Registry.CurrentUser.CreateSubKey(ClassicKey)){
                if(k.SubKeyCount!=0||k.ValueCount!=0)throw new Exception("The override changed.");
                using(var s=k.CreateSubKey("InprocServer32"))s.SetValue("","");
            }
            p.SetValue(classicOwner,1);
            if(!ClassicExact())throw new Exception("Could not verify the classic menu setting.");
        }else if(ClassicOwned(p)){
            if(ClassicExact()){
                using(var k=Registry.CurrentUser.OpenSubKey(ClassicKey,true))
                    k.DeleteSubKey("InprocServer32");
                using(var k=Registry.CurrentUser.OpenSubKey(ClassicKey))
                    if(k.SubKeyCount==0&&k.ValueCount==0)Registry.CurrentUser.DeleteSubKey(ClassicKey,false);
            }
            p.DeleteValue(classicOwner,false);
        }
    }
    static void RestoreExplorer(){
        using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
            if(p==null)return;
            ChangeStart(p,null,false); GeneralSet(p,false);
            foreach(var item in prefsList)item.Restore(p);
            SetClassic(p,false);
        }
    }
    Button explorerTab,explorerApply,explorerRestore;
    Label explorerNote;
    CheckBox[] viewBoxes=new CheckBox[prefsList.Length+1];
    int?[] viewRaw=new int?[prefsList.Length];
    bool[] viewInitial=new bool[prefsList.Length+1];
    void LoadExplorer(string message){
        explorerApply.Enabled=explorerRestore.Enabled=false;
        foreach(var box in viewBoxes)box.Enabled=false;
        try{
            using(var p=Registry.CurrentUser.OpenSubKey(State)){
                for(int i=0;i<prefsList.Length;i++){
                    var pref=prefsList[i];
                    viewRaw[i]=pref.Read();
                    viewBoxes[i].Checked=viewInitial[i]=viewRaw[i].HasValue?viewRaw[i]==pref.On:pref.DefaultOn;
                    viewBoxes[i].Enabled=true;
                    explorerRestore.Enabled|=pref.Owned(p);
                }
                bool exists=ClassicPresent(),own=ClassicOwned(p);
                viewBoxes[prefsList.Length].Checked=viewInitial[prefsList.Length]=ClassicExact();
                using(var os=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")){
                    int build;
                    viewBoxes[prefsList.Length].Enabled=own&&ClassicExact()||(!exists&&os!=null&&int.TryParse(os.GetValue("CurrentBuild") as string,out build)&&build>=22000);
                }
                explorerRestore.Enabled|=own;
                viewBoxes[5].Enabled=buildNumber()>=22000;
                bool typeOwn=TypeOwned(p);
                general.Checked=originalGeneral=GeneralActive();
                general.Enabled=!GeneralExists()||typeOwn&&originalGeneral;
                string configured=StoredPath(p,FolderOwner);
                initialFolder=OwnLink(p)?configured:null;
                folderText.Text=initialFolder??"";
                string pinned=StoredPath(p,HotOwner);
                hotKey.Checked=initialHot=HotMatches(pinned);
                custom.Checked=initialFolder!=null;
                custom.Enabled=!File.Exists(FolderLink)||initialFolder!=null;
                hotAvailable=!ExistsKey(WinERoot)||initialHot;
                UpdateFolderControls();
                explorerRestore.Enabled|=typeOwn||configured!=null||pinned!=null;
                explorerNote.Text=message;
                explorerApply.Enabled=true;
            }
        }catch(Exception e){explorerNote.Text=e.Message;}
    }
    void SaveExplorer(bool restore){
        try{
            if(restore)RestoreExplorer();
            else using(var p=Registry.CurrentUser.CreateSubKey(State,true)){
                string desired=custom.Checked?folderText.Text.Trim():null;
                bool hot=custom.Checked&&hotKey.Checked;
                if(desired!=initialFolder||hot!=initialHot){
                    ChangeStart(p,desired,hot);
                    RecordActivity("Settings","Changed Explorer start folder preferences.");
                }
                if(general.Enabled&&general.Checked!=originalGeneral){
                    GeneralSet(p,general.Checked);
                    RecordActivity("Settings",general.Checked?"Disabled automatic folder type detection.":"Restored automatic folder type detection.");
                }
                for(int i=0;i<prefsList.Length;i++)if(viewBoxes[i].Enabled&&viewBoxes[i].Checked!=viewInitial[i])prefsList[i].Set(p,viewRaw[i],viewBoxes[i].Checked);
                if(viewBoxes[prefsList.Length].Enabled&&viewBoxes[prefsList.Length].Checked!=viewInitial[prefsList.Length]){
                    SetClassic(p,viewBoxes[prefsList.Length].Checked);
                    RecordActivity("Settings",viewBoxes[prefsList.Length].Checked?"Enabled classic menu override.":"Removed classic menu override.");
                }
            }
            LoadExplorer("Saved. Restart Explorer to see all changes.");
        }catch(Exception e){if(batchSaving)throw;LoadExplorer("Check the saved choices. "+e.Message);}
    }
    static string GroupDownloads(dynamic doc,string path,string target){
        if(!CI.Equals((string)doc.Folder.Self.Path,path))throw new Exception("The folder changed. Try again.");
        string old=doc.GroupBy;
        if(String.IsNullOrWhiteSpace(old))throw new Exception("Could not read Downloads grouping.");
        doc.GroupBy=target;
        if(!CI.Equals((string)doc.GroupBy,target))throw new Exception("Explorer did not accept the grouping change.");
        return old;
    }
#if !TEST
    string undoGroup;
#endif
    void Downloads(Button b){
#if !TEST
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            dynamic folder=shell.NameSpace("shell:Downloads");
            string path=folder.Self.Path;
            foreach(dynamic w in shell.Windows()){
                dynamic doc;
                try{
                    if(!CI.Equals((string)w.FullName,ExplorerPath))continue;
                    doc=w.Document;
                    if(!CI.Equals((string)doc.Folder.Self.Path,path))continue;
                }catch(COMException){continue;}
                string current=doc.GroupBy;
                if(undoGroup!=null&&!CI.Equals(current,"System.Null")){
                    undoGroup=null;b.Text=DownloadsLabel;
                    explorerNote.Text="Grouping changed outside Poptart. Left it alone.";return;
                }
                if(undoGroup==null&&CI.Equals(current,"System.Null")){explorerNote.Text="Downloads already shows one list.";return;}
                string old=GroupDownloads(doc,path,undoGroup??"System.Null");
                undoGroup=undoGroup==null?old:null;
                b.Text=undoGroup==null?DownloadsLabel:"Restore grouping";
                RecordActivity("Settings",undoGroup==null?"Restored Downloads grouping.":"Changed Downloads to one list.");
                explorerNote.Text=undoGroup==null?"Downloads grouping restored.":"Downloads now shows one list. You can restore grouping here until Poptart closes.";return;
            }
            shell.Explore(folder.Self);
            explorerNote.Text="Once Downloads opens, click the button again.";
        }catch(Exception ex){explorerNote.Text="Open Downloads in its own window. "+ex.Message;}
#endif
    }
    const string DownloadsLabel="Show Downloads as one list";
    static int buildNumber(){
        using(var os=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")){
            int build;
            return os!=null&&int.TryParse(os.GetValue("CurrentBuild") as string,out build)?build:0;
        }
    }
    TabControl explorerPages;
    CheckBox custom,hotKey,general;
    TextBox folderText;
    Button browseFolder,tryFolder;
    string initialFolder;
    bool originalGeneral,initialHot,hotAvailable;
    void UpdateFolderControls(){
        bool enabled=custom.Enabled&&custom.Checked;
        folderText.Enabled=browseFolder.Enabled=tryFolder.Enabled=enabled;
        hotKey.Enabled=enabled&&hotAvailable;
        if(!custom.Checked)hotKey.Checked=false;
    }
    T InPage<T>(TabPage page,T c,int y,int height,string text,bool bold=false,int x=12,int width=396) where T:Control{
        c.SetBounds(x,y,width,height);c.Text=text;
        c.Font=new Font("Segoe UI",c is Label?9:10,bold?FontStyle.Bold:FontStyle.Regular);
        c.ForeColor=c is Label?Muted:Ink;
        page.Controls.Add(c);return c;
    }
    void BuildExplorer(){
        explorerPages=Put(new TabControl(),20,154,442,316,"",10,true);
        foreach(var label in new[]{" Start folder "," View "," Navigation "})
            explorerPages.TabPages.Add(new TabPage(label){BackColor=Color.White});
        var start=explorerPages.TabPages[0];
        var view=explorerPages.TabPages[1];
        var nav=explorerPages.TabPages[2];
        custom=InPage(start,new CheckBox(),6,29,"  Add “Explorer - My Folder” to Start",true);
        folderText=InPage(start,new TextBox{AccessibleName="Custom folder"},41,28,"",false,14,292);
        browseFolder=InPage(start,new Button(),38,31,"Browse…",false,311,106);
        hotKey=InPage(start,new CheckBox(),75,31,"  Also use for Win+E (experimental)",true);
        tryFolder=InPage(start,new Button(),74,32,"Test folder",false,311,106);
        InPage(start,new Label(),111,40,"The shortcut opens your folder. Windows may ignore Win+E or use its own pinned shortcut.");
        viewBoxes[2]=InPage(start,new CheckBox(),153,30,"  Open regular Explorer windows to This PC",true,12,414);
        general=InPage(start,new CheckBox(),190,30,"  Stop automatic folder type detection",true);
        InPage(start,new Label(),224,49,"Use General items for new folder views. Your saved layouts and custom folders stay intact.",false,34,378);
        custom.CheckedChanged+=(o,e)=>UpdateFolderControls();
        browseFolder.Click+=(o,e)=>{
            using(var pick=new FolderBrowserDialog{Description="Choose your Explorer start folder",ShowNewFolderButton=false}){
                if(pick.ShowDialog(this)==DialogResult.OK)folderText.Text=pick.SelectedPath;
            }
        };
        tryFolder.Click+=(o,e)=>{
            try{
                string path=CheckFolder(folderText.Text);
                Process.Start(new ProcessStartInfo(ExplorerPath,FolderArgs(path)){UseShellExecute=false}).Dispose();
            }catch(Exception ex){explorerNote.Text=ex.Message;}
        };
        int y=5;
        foreach(int i in new[]{0,1,5,6,8,10,11}){
            viewBoxes[i]=InPage(view,new CheckBox(),y,34,"  "+prefsList[i].Label,true);y+=38;
        }
        y=4;
        foreach(int i in new[]{3,4,7,9,12}){
            viewBoxes[i]=InPage(nav,new CheckBox(),y,29,"  "+prefsList[i].Label,true);y+=32;
        }
        viewBoxes[prefsList.Length]=InPage(nav,new CheckBox(),y,30,"  Classic right-click menu (experimental)",true);
        InPage(nav,new Label(),196,23,"Windows 11 may ignore the classic menu setting.",false,34,380);
        var b=InPage(nav,new Button(),225,48,DownloadsLabel,false,12,198);
        b.Click+=(o,e)=>Downloads(b);
        InPage(nav,new Label(),225,52,"Hides headings like Today and Yesterday. Your files stay where they are.",false,218,208);
        explorerNote=Caption("",28,470,426,50,9,Muted);
        explorerRestore=ActionButton("Restore settings",28,179,false);explorerRestore.Top+=44;
        explorerApply=ActionButton("Apply changes",259,195,true);explorerApply.Top+=44;
        explorerApply.Click+=(o,e)=>SaveExplorer(false);
        explorerRestore.Click+=(o,e)=>RestoreSection(6,()=>SaveExplorer(true));
    }
}
