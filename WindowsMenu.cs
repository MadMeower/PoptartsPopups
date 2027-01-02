using System;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;
using System.Windows.Forms;

partial class Pop
{
#if TEST
    const string BlockPath = Shell, FavoritesPath = Shell;
    static bool mockMachine;
#else
    const string BlockPath = @"Software\Microsoft\Windows\CurrentVersion\Shell Extensions\Blocked";
    const string FavoritesPath = @"Software\Classes\*\shell\pintohomefile";
#endif
    // Keep the original ShareBlockToken so 0.6 installations can be restored.
    class MenuValue
    {
        public readonly string Path, Name, Owner;
        public MenuValue(string id,string owner,string path=BlockPath)
        {
            Name=id;Owner=owner;Path=path;
        }
        public object ReadValue(RegistryKey root)
        {
            using(var k=root.OpenSubKey(Path)){
                if(k==null||!k.GetValueNames().Contains(Name,CI))return null;
                return k.GetValue(Name,null,RegistryValueOptions.DoNotExpandEnvironmentNames)??new object();
            }
        }
        public bool Machine
        {
            get {
#if TEST
                return mockMachine;
#else
                return ReadValue(Registry.LocalMachine)!=null;
#endif
            }
        }
        public string Token
        {
            get {using(var p=Registry.CurrentUser.OpenSubKey(State))return p==null?null:p.GetValue(Owner) as string;}
        }
        public bool Mine
        {
            get {
                string token=Token;
                return !String.IsNullOrEmpty(token)&&object.Equals(token,ReadValue(Registry.CurrentUser));
            }
        }
        public bool External
        {
            get {return Machine || (ReadValue(Registry.CurrentUser)!=null && !Mine);}
        }
        public void Set(bool hide)
        {
            if(!hide && String.IsNullOrEmpty(Token))return;
            using(var p=Registry.CurrentUser.CreateSubKey(State)){
                if(!hide){
                    if(Mine){
                        using(var k=Registry.CurrentUser.OpenSubKey(Path,true)){
                            if(k!=null && k.GetValueKind(Name)==RegistryValueKind.String &&
                               object.Equals(k.GetValue(Name),Token))k.DeleteValue(Name);
                        }
                        if(Mine)throw new Exception("Windows kept the menu setting. Try restoring again.");
                    }
                    p.DeleteValue(Owner,false);
                    return;
                }
                if(Mine)return;
                if(External)throw new Exception("Another setting controls this entry.");
                using(var k=Registry.CurrentUser.CreateSubKey(Path)){
                    if(k.GetValueNames().Contains(Name,CI))throw new Exception("The setting changed. Reopen the Windows tab.");
                    string token="PopTart "+Guid.NewGuid().ToString("N");
                    p.SetValue(Owner,token);
                    try{k.SetValue(Name,token,RegistryValueKind.String);}
                    catch{p.DeleteValue(Owner,false);throw;}
                    if(!Mine)throw new Exception("Windows did not save the menu setting.");
                }
            }
        }
    }
    static MenuValue[][] commands={
        new[]{new MenuValue("{e2bf9676-5f8f-435c-97eb-11607a5bedf7}","ShareBlockToken")},
        new[]{new MenuValue("{9ad244df-e071-4b65-b741-2a4c5f52bf32}","ShareWithBlockToken")},
        new[]{new MenuValue("{09A47860-11B0-4DA5-AFA5-26D86198A780}","ScanMenuToken")},
        new[]{new MenuValue("{596AB062-B4D2-4215-9F74-E9109B0A8153}","PreviousMenuToken")},
        new[]{new MenuValue("ProgrammaticAccessOnly","FavoritesMenuToken",FavoritesPath)},
        new[]{new MenuValue("{470C0EBD-5D73-4d58-9CED-E91E22E23282}","PinScreenToken"),
              new MenuValue("{a2a9545d-a0c2-42b4-9708-a0b2badd77c8}","PinStartToken")}
    };
#if TEST
    const string TailPath=Shell, TailVerb="TestTailVerb";
#else
    const string TailPath=@"Software\Classes\*\shell\tailscale", TailVerb="ProgrammaticAccessOnly";
#endif
    static MenuValue[][] appCommands={
        new[]{new MenuValue("{EE15C2BD-CECB-49F8-A113-CA1BFC528F5B}","DriveMenuToken")},
        new[]{new MenuValue(TailVerb,"TailscaleMenuToken",TailPath)},
        new[]{new MenuValue("{44176360-2BBF-4EC1-93CE-384B8681A0BC}","SpybotMenuToken")},
        new[]{new MenuValue("{9F156763-7844-4DC4-B2B1-901F640F5155}","TerminalMenuToken")},
        new[]{new MenuValue("{CA6CC9F1-867A-481E-951E-A28C5E4F01EA}","NotepadMenuToken")},
        new[]{new MenuValue("{2430F218-B743-4FD6-97BF-5C76541B4AE9}","PaintMenuToken")}
    };
    static bool Registered(int index)
    {
#if TEST
        return true;
#else
        if(index>=3){
            string[] packages={"Microsoft.WindowsTerminal_","Microsoft.WindowsNotepad_","Microsoft.Paint_"};
            using(var root=Registry.CurrentUser.OpenSubKey(@"Software\Classes\PackagedCom\Package"))
                if(root!=null && root.GetSubKeyNames().Any(name=>name.StartsWith(packages[index-3],StringComparison.OrdinalIgnoreCase)))return true;
        }
        string path=index==1?@"*\shell\tailscale\command":@"CLSID\"+appCommands[index][0].Name+@"\InprocServer32";
        using(var k=Registry.ClassesRoot.OpenSubKey(path))return k!=null&&k.GetValue("")!=null;
#endif
    }
    Button appsTab,appsApply,appsRestore;
    Label appsNote;
    CheckBox[] appOptions=new CheckBox[appCommands.Length];
    bool[] appInitial=new bool[appCommands.Length];
    void BuildApps()
    {
        Caption("App commands",27,154,426,34,14,Ink,true);
        Caption("Check to hide. Uncheck to restore.",28,190,426,25,10,Muted);
        string[] names={"Google Drive commands","Send with Tailscale","Spybot - Search && Destroy","Open in Terminal","Edit with Notepad","Edit with Paint"};
        int[] y={218,300,330,360,390,420};
        for(int i=0;i<names.Length;i++){
            appOptions[i]=Put(new CheckBox(),32,y[i],422,31,"   "+names[i],10.5f,true);
            appOptions[i].CheckedChanged+=(o,e)=>appsApply.Enabled=appOptions.Where((c,j)=>c.Enabled&&c.Checked!=appInitial[j]).Any();
        }
        Caption("Hides Drive commands together, including sharing and link copying. Gemini and offline options may also disappear.",57,249,397,49,9,Muted);


        appsNote=Caption("",28,454,426,59,9.5f,Muted);
        appsRestore=ActionButton("Restore all",28,179,false);appsRestore.Top+=44;
        appsApply=ActionButton("Apply changes",259,195,true);appsApply.Top+=44;
        appsApply.Click+=(o,e)=>ApplyWindows(false,true);
        appsRestore.Click+=(o,e)=>RestoreSection(5,()=>ApplyWindows(true,true));
    }
    static void RestoreWindows()
    {
        foreach(var item in commands.Concat(appCommands).SelectMany(x=>x))item.Set(false);
    }
    Button windowsTab,windowsApply,windowsRestore;
    CheckBox[] options=new CheckBox[commands.Length];
    bool[] initial=new bool[commands.Length];
    Label winNote;
    void LoadWindows(string message, bool apps=false)
    {
        var options=apps?appOptions:this.options;
        var initial=apps?appInitial:this.initial;
        var commands=apps?appCommands:Pop.commands;
        var windowsApply=apps?appsApply:this.windowsApply;
        var windowsRestore=apps?appsRestore:this.windowsRestore;
        var winNote=apps?appsNote:this.winNote;
        windowsApply.Enabled=windowsRestore.Enabled=false;
        foreach(var c in options)c.Enabled=false;
        try{
            bool locked=false;
            for(int i=0;i<options.Length;i++){
                bool owned=commands[i].Any(x=>x.Mine);
                bool external=commands[i].Any(x=>x.External);
                initial[i]=owned||external;
                options[i].Checked=initial[i];
                options[i].Enabled=owned||(!external&&(!apps||Registered(i)));
                locked|=external;
                windowsRestore.Enabled|=owned;
            }
            winNote.Text=locked?"Other Windows settings are preserved. Some commands may stay hidden.":message;
        }catch(Exception ex){winNote.Text=ex.Message;}
        windowsApply.Enabled=false;
    }
    void ApplyWindows(bool restore,bool apps=false)
    {
        var options=apps?appOptions:this.options;
        var initial=apps?appInitial:this.initial;
        var commands=apps?appCommands:Pop.commands;
        var changed=new Stack<MenuValue>();
        var actions=new List<string>();
        try{
            for(int i=0;i<options.Length;i++){
                bool hide=!restore&&options[i].Checked;
                if(!restore&&(!options[i].Enabled||hide==initial[i]))continue;
                int before=changed.Count;
                foreach(var item in commands[i]){
                    if(item.Mine==hide)continue;
                    item.Set(hide);
                    changed.Push(item);
                }
                if(changed.Count>before)actions.Add((hide?"Hid menu entry — ":"Restored menu entry — ")+options[i].Text.Trim());
            }
            RecordActivity("Settings",actions.ToArray());
            LoadWindows("Saved. Restart Explorer to see all changes.",apps);
        }catch(Exception ex){
            bool failed=false;
            foreach(var item in changed)try{item.Set(!item.Mine);}catch{failed=true;}
            if(batchSaving)throw new Exception(failed?"Some changes remain. Review this page.":ex.Message,ex);
            LoadWindows(failed?"Some changes remain. Review the checked entries.":ex.Message,apps);
        }
    }
    void BuildWindows()
    {
        Caption("Windows commands",27,154,426,34,14,Ink,true);
        Caption("Check to hide. Uncheck to restore.",28,190,426,25,10,Muted);
        string[] names={"Share (classic menu)","Share with (Windows 11 submenu)","Scan with Microsoft Defender","Restore previous versions","Add to Favorites","Pin to Start"};
        int[] ys={216,248,301,351,403,435};
        for(int i=0;i<names.Length;i++){
            options[i]=Put(new CheckBox(),32,ys[i],422,30,"   "+names[i],10.5f,true);
            options[i].CheckedChanged+=(o,e)=>windowsApply.Enabled=options.Where((c,j)=>c.Enabled&&c.Checked!=initial[j]).Any();
        }
        Caption("Experimental. The toolbar button may still appear.",57,277,409,21,9,System.Drawing.Color.SaddleBrown);
        Caption("Hides the shortcut. Antivirus protection stays on.",57,330,403,21,9,Muted);
        Caption("May also hide the Previous Versions tab in Properties.",57,380,409,21,9,System.Drawing.Color.SaddleBrown);
        winNote=Caption("",28,466,426,52,9.5f,Muted);
        windowsRestore=ActionButton("Restore all",28,179,false);windowsRestore.Top+=44;
        windowsApply=ActionButton("Apply changes",259,195,true);windowsApply.Top+=44;
        windowsApply.Click+=(o,e)=>ApplyWindows(false);
        windowsRestore.Click+=(o,e)=>RestoreSection(4,()=>ApplyWindows(true));
    }
}
