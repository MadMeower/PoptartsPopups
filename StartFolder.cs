using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pop
{
#if TEST
    const string GeneralPath=Shell+@"\AllFolders\Shell", WinERoot=Shell+@"\ExplorerLauncher", Cabinet=Shell;
    static string FolderLink=Path.Combine(Dir,"Explorer - My Folder.lnk");
#else
    const string GeneralPath=@"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell";
    const string WinERoot=@"Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}";
    const string Cabinet=ExplorerPathKey+@"\CabinetState";
    static string FolderLink=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Explorer - My Folder.lnk");
#endif
    const string WinECommand=WinERoot+@"\shell\opennewwindow\command";
    const string FolderOwner="StartFolder",HotOwner="WinEFolder",TypeOwner="GeneralFolders";
    static string StoredPath(RegistryKey p,string name){
        return p==null?null:p.GetValue(name) as string;
    }
    static bool ExistsKey(string path){
        using(var k=Registry.CurrentUser.OpenSubKey(path))return k!=null;
    }
    static bool GeneralActive(){
        using(var k=Registry.CurrentUser.OpenSubKey(GeneralPath))
            return k!=null&&object.Equals(k.GetValue("FolderType"),"NotSpecified")&&k.GetValueKind("FolderType")==RegistryValueKind.String;
    }
    static bool GeneralExists(){
        using(var k=Registry.CurrentUser.OpenSubKey(GeneralPath))
            return k!=null&&k.GetValueNames().Contains("FolderType",CI);
    }
    static bool TypeOwned(RegistryKey p){return p!=null&&object.Equals(p.GetValue(TypeOwner),1);}
    static void GeneralSet(RegistryKey p,bool on){
        if(on){
            using(var k=Registry.CurrentUser.CreateSubKey(GeneralPath)){
                if(k.GetValueNames().Contains("FolderType",CI))throw new Exception("A folder template already exists. Reopen Explorer settings.");
                p.SetValue(TypeOwner,1);
                k.SetValue("FolderType","NotSpecified");
            }
            if(!GeneralActive())throw new Exception("Could not verify the folder template.");
        }else if(TypeOwned(p)){
            if(GeneralActive())using(var k=Registry.CurrentUser.OpenSubKey(GeneralPath,true))k.DeleteValue("FolderType",false);
            p.DeleteValue(TypeOwner,false);
        }
    }
    static string CheckFolder(string input){
        string path=input.Trim();
        if(path.Length<3||path.IndexOfAny(Path.GetInvalidPathChars())>=0||
            path.StartsWith(@"\\?\")||path.StartsWith(@"\\.\")||
            !(path.StartsWith(@"\\")||(Char.IsLetter(path[0])&&path[1]==':'&&path[2]=='\\')))
            throw new IOException("Choose an absolute drive or network folder.");
        path=Path.GetFullPath(path);
        if(path.Length>Path.GetPathRoot(path).Length)path=path.TrimEnd('\\');
        if(!Directory.Exists(path))throw new IOException("Folder unavailable. Check the drive or choose another folder.");
        return path;
    }
    static string FolderArgs(string path){return "\""+path+(path.EndsWith("\\")?".":"")+"\"";}
    static string ExplorerCommand(string path){return "\""+ExplorerPath+"\" "+FolderArgs(path);}
    static bool HotMatches(string path){
        if(String.IsNullOrEmpty(path))return false;
        using(var k=Registry.CurrentUser.OpenSubKey(WinECommand))
            return k!=null&&object.Equals(k.GetValue(""),ExplorerCommand(path))&&
                object.Equals(k.GetValue("DelegateExecute"),"")&&k.GetValueKind("")==RegistryValueKind.String&&
                k.GetValueKind("DelegateExecute")==RegistryValueKind.String;
    }
    static void RemoveHot(RegistryKey p){
        string path=StoredPath(p,HotOwner);
        if(path==null)return;
        if(HotMatches(path)){
            using(var k=Registry.CurrentUser.OpenSubKey(WinECommand,true)){
                k.DeleteValue("");k.DeleteValue("DelegateExecute");
            }
            // Only prune empty keys that did not exist before opting in.
            for(string key=WinECommand;;key=key.Substring(0,key.LastIndexOf('\\'))){
                using(var k=Registry.CurrentUser.OpenSubKey(key))
                    if(k==null||k.ValueCount!=0||k.SubKeyCount!=0)break;
                Registry.CurrentUser.DeleteSubKey(key,false);
                if(key==WinERoot)break;
            }
        }
        p.DeleteValue(HotOwner,false);
    }
    static void WriteHot(RegistryKey p,string path){
        if(path==null){RemoveHot(p);return;}
        if(path.Contains("%"))throw new IOException("For Win+E choose a folder without % in its path.");
        string prior=StoredPath(p,HotOwner);
        if(ExistsKey(WinERoot)&&!HotMatches(prior))throw new Exception("Existing Win+E settings were preserved.");
        if(path==prior&&HotMatches(prior))return;
        using(var k=Registry.CurrentUser.CreateSubKey(WinECommand)){
            if(k.ValueCount>0&&!HotMatches(prior))throw new Exception("Win+E changed. Reopen the Explorer tab.");
            try{
                k.SetValue("",ExplorerCommand(path));
                k.SetValue("DelegateExecute","");
                if(!HotMatches(path))throw new IOException("Could not verify Win+E.");
                p.SetValue(HotOwner,path);
            }catch{
                if(prior!=null)k.SetValue("",ExplorerCommand(prior));
                else{k.DeleteValue("",false);k.DeleteValue("DelegateExecute",false);}
                throw;
            }
        }
    }
    static string LinkHash(string file){
        using(var sha=System.Security.Cryptography.SHA256.Create())
        using(var stream=File.OpenRead(file))return Convert.ToBase64String(sha.ComputeHash(stream));
    }
    static bool OwnLink(RegistryKey p){
        return StoredPath(p,FolderOwner)!=null&&File.Exists(FolderLink)&&StoredPath(p,"StartLinkHash")==LinkHash(FolderLink);
    }
    static void ChangeStart(RegistryKey p,string path,bool hot){
        if(path==null){
            RemoveHot(p);
            if(OwnLink(p))File.Delete(FolderLink);
            p.DeleteValue(FolderOwner,false);p.DeleteValue("StartLinkHash",false);
            return;
        }
        path=CheckFolder(path);
        if(File.Exists(FolderLink)&&!OwnLink(p))throw new IOException("Explorer - My Folder already exists. Your shortcut was preserved.");
        if(hot&&(path.Contains("%")||ExistsKey(WinERoot)&&!HotMatches(StoredPath(p,HotOwner))))
            throw new Exception("Win+E is unavailable for this path or already customized. Clear the Win+E checkbox.");
        if(OwnLink(p)&&StoredPath(p,FolderOwner)==path){WriteHot(p,hot?path:null);return;}
        string tmp=Path.Combine(Path.GetDirectoryName(FolderLink),Guid.NewGuid().ToString("N")+".lnk");
        string backup=tmp+".bak";
        string prior=StoredPath(p,FolderOwner),priorHash=StoredPath(p,"StartLinkHash");
        bool replaced=OwnLink(p);
        try{
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic sc=shell.CreateShortcut(tmp);
            sc.TargetPath=ExplorerPath;sc.Arguments=FolderArgs(path);sc.Description="Open "+path;
            sc.Save();
            dynamic saved=shell.CreateShortcut(tmp);
            if(!CI.Equals((string)saved.TargetPath,ExplorerPath)||(string)saved.Arguments!=FolderArgs(path))
                throw new IOException("Could not verify the Explorer shortcut.");
            var hash=LinkHash(tmp);
            if(replaced)File.Replace(tmp,FolderLink,backup);else File.Move(tmp,FolderLink);
            try{
                p.SetValue(FolderOwner,path);p.SetValue("StartLinkHash",hash);
                WriteHot(p,hot?path:null);
            }catch{
                if(replaced)File.Replace(backup,FolderLink,null);else File.Delete(FolderLink);
                if(prior!=null)p.SetValue(FolderOwner,prior);else p.DeleteValue(FolderOwner,false);
                if(priorHash!=null)p.SetValue("StartLinkHash",priorHash);else p.DeleteValue("StartLinkHash",false);
                throw;
            }
            if(replaced)File.Delete(backup);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
