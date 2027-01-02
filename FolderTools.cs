using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using System.Windows.Forms;

partial class Pop
{
    static string AddDestination(string path){
        if(!Directory.Exists(path))throw new IOException("Choose an existing folder.");
        var dir=new DirectoryInfo(path);
        string name=dir.Name;
        if(name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)throw new IOException("Choose a folder inside the drive.");
        string link=Path.Combine(SendFolder,name+".lnk");
        if(File.Exists(link)||File.Exists(Path.Combine(Stored,name+".lnk")))throw new IOException("A shortcut with that name already exists.");
        dynamic w=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        var tmp=Path.Combine(SendFolder,Guid.NewGuid().ToString("N")+".lnk");
        try{
            dynamic sc=w.CreateShortcut(tmp);
            sc.TargetPath=dir.FullName;sc.Save();
            if(!CI.Equals((string)w.CreateShortcut(tmp).TargetPath,dir.FullName))throw new IOException("Could not verify the shortcut.");
            File.Move(tmp,link);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
        return link;
    }
    void ChooseDestination(){
        try{
            if(boxes.Any(pair=>pair.Value.Checked!=hidden.Contains(pair.Key))){
                notice.Text="Apply your pending choices before adding a folder.";return;
            }
            using(var pick=new FolderBrowserDialog{Description="Select a folder to add to Send To immediately."}){
                if(pick.ShowDialog(this)!=DialogResult.OK)return;
                AddDestination(pick.SelectedPath);
                LoadSend("Shortcut added. It stays in Send To if you uninstall Poptart.");
            }
        }catch(Exception e){notice.Text=e.Message;}
    }
#if TEST
    const string ExtRoot=Shell+@"\FileExts";
#else
    const string ExtRoot=ExplorerPathKey+@"\FileExts";
#endif
    const string historyPrefix="OpenWith.";
    static string HistoryPath(string ext){
        if(!Editable(ext)||ext.Length>128||ext.Contains("..")||ext.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
            throw new ArgumentException("Select a valid file extension.");
        return ExtRoot+@"\"+ext+@"\OpenWithList";
    }
    // Element zero is the MRU order. Remaining elements correspond to its letters.
    static string[] History(string ext){
        using(var key=Registry.CurrentUser.OpenSubKey(HistoryPath(ext))){
            if(key==null)return null;
            string order=key.GetValue("MRUList") as string;
            if(order==null||order.Any(c=>c<'a'||c>'z')||order.Distinct().Count()!=order.Length)return null;
            var names=new List<string>{order};
            foreach(char c in order){
                var app=key.GetValue(c.ToString()) as string;
                if(String.IsNullOrWhiteSpace(app)||key.GetValueKind(c.ToString())!=RegistryValueKind.String)return null;
                names.Add(app);
            }
            return names.ToArray();
        }
    }
    static string[] Exclude(string[] original,string skip){
        var order=new string(original[0].Where(c=>!skip.Contains(c)).ToArray());
        return new[]{order}.Concat(order.Select(c=>original[original[0].IndexOf(c)+1])).ToArray();
    }
    static void EditHistory(string ext,string[] seen,string skip,bool restore){
        string id=historyPrefix+ext;
        using(var p=Registry.CurrentUser.CreateSubKey(State)){
            var original=p.GetValue(id) as string[];
            var current=History(ext);
            if(original!=null){
                if(!restore)throw new Exception("Restore the previous cleanup for this type first.");
                skip=(string)p.GetValue("Skip."+ext);
                if(skip==null||current==null||!current.SequenceEqual(Exclude(original,skip)))
                    throw new Exception("Windows changed this list. Its newer entries were preserved.");
            }else{
                if(restore||String.IsNullOrEmpty(skip))return;
                if(current==null||!current.SequenceEqual(seen))throw new Exception("The list changed. Reopen it.");
                original=current;
            }
            var target=restore?original:Exclude(original,skip);
            using(var k=Registry.CurrentUser.OpenSubKey(HistoryPath(ext),true)){
                if(k==null||!current.SequenceEqual(History(ext)??new string[0]))throw new Exception("The list changed.");
                if(restore&&skip.Any(c=>k.GetValueNames().Contains(c.ToString(),CI)))throw new Exception("Another app reused an entry. No changes made.");
                if(!restore){
                    p.SetValue("Skip."+ext,skip);p.SetValue(id,original,RegistryValueKind.MultiString);
                }
                try{
                    foreach(char c in skip){
                        if(restore)k.SetValue(c.ToString(),original[original[0].IndexOf(c)+1]);
                        else k.DeleteValue(c.ToString());
                    }
                    k.SetValue("MRUList",target[0]);
                    if(!(History(ext)??new string[0]).SequenceEqual(target))throw new Exception("Could not verify the updated list.");
                }catch{
                    foreach(char c in skip){
                        if(restore)k.DeleteValue(c.ToString(),false);
                        else k.SetValue(c.ToString(),original[original[0].IndexOf(c)+1]);
                    }
                    k.SetValue("MRUList",current[0]);
                    if(!restore){p.DeleteValue(id,false);p.DeleteValue("Skip."+ext,false);}
                    throw;
                }
                if(restore){p.DeleteValue(id);p.DeleteValue("Skip."+ext,false);}
            }
        }
    }
    static string[] BackedExtensions(){
        using(var p=Registry.CurrentUser.OpenSubKey(State))
            return p==null?new string[0]:p.GetValueNames().Where(s=>s.StartsWith(historyPrefix,StringComparison.Ordinal)).Select(s=>s.Substring(historyPrefix.Length)).ToArray();
    }
    static void RestoreHistories(){
        foreach(var ext in BackedExtensions()){
            using(var p=Registry.CurrentUser.OpenSubKey(State))
            using(var k=Registry.CurrentUser.OpenSubKey(HistoryPath(ext))){
                var original=(string[])p.GetValue(historyPrefix+ext);
                var skip=(string)p.GetValue("Skip."+ext);
                var current=History(ext);
                if(skip==null||current==null||!current.SequenceEqual(Exclude(original,skip))||skip.Any(c=>k.GetValueNames().Contains(c.ToString(),CI)))continue;
            }
            EditHistory(ext,null,null,true);
        }
    }
    static string[] HistoryTypes(){
        var valid=new HashSet<string>(BackedExtensions(),CI);
        using(var k=Registry.CurrentUser.OpenSubKey(ExtRoot)){
            if(k!=null)foreach(string ext in k.GetSubKeyNames()){
                try{
                    var entries=History(ext);
                    if(entries!=null && entries.Length>1)valid.Add(ext);
                }catch(ArgumentException){}
                catch(UnauthorizedAccessException){}
                catch(System.Security.SecurityException){}
                catch(IOException){}
            }
        }
        return valid.OrderBy(x=>x,CI).ToArray();
    }
    void HistoryDialog(){
        using(var d=new Form{Text="Open with history",ClientSize=new Size(440,415),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,Font=new Font("Segoe UI",10),BackColor=Color.White}){
            var hint=new Label{Text="Select a file type and check old apps to remove from its history. This leaves your default app alone.",Bounds=new Rectangle(20,15,400,55)};
            var types=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(20,73,400,30)};
            var apps=new CheckedListBox{CheckOnClick=true,Bounds=new Rectangle(20,113,400,162)};
            var note=new Label{Bounds=new Rectangle(20,279,400,77)};
            var undo=new Button{Text="Restore this type",Bounds=new Rectangle(20,360,182,38)};
            var apply=new Button{Text="Apply changes",Bounds=new Rectangle(218,360,202,38),BackColor=Purple,ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
            d.Controls.AddRange(new Control[]{hint,types,apps,note,undo,apply});
            string[] seen=null;
            Action refresh=()=>{
                apps.Items.Clear();apply.Enabled=undo.Enabled=false;
                string ext=types.SelectedItem as string;
                if(ext==null){note.Text="No recent app history available.";return;}
                try{
                    seen=History(ext);
                    undo.Enabled=BackedExtensions().Contains(ext,CI);
                    if(seen!=null)apps.Items.AddRange(seen.Skip(1).Cast<object>().ToArray());
                    apps.Enabled=apply.Enabled=!undo.Enabled&&apps.Items.Count>0;
                    note.Text=undo.Enabled?"Cleanup saved. Restore this type before editing it again.":"Registered apps may still appear. Windows can add an app again when you use it.";
                }catch(Exception ex){note.Text=ex.Message;}
            };
            types.SelectedIndexChanged+=(o,e)=>refresh();
            Action<bool> change=restore=>{
                try{
                    string skip=restore?null:new string(apps.CheckedIndices.Cast<int>().Select(i=>seen[0][i]).ToArray());
                    if(!restore&&skip.Length==0){note.Text="Check an app to remove first.";return;}
                    EditHistory((string)types.SelectedItem,seen,skip,restore);refresh();
                }catch(Exception ex){note.Text=ex.Message;}
            };
            apply.Click+=(o,e)=>change(false);undo.Click+=(o,e)=>change(true);
            types.Items.AddRange(HistoryTypes());
            if(types.Items.Count>0)types.SelectedIndex=0;else refresh();
#if TEST
            d.ShowInTaskbar=false;d.StartPosition=FormStartPosition.Manual;d.Location=new Point(-4000,-4000);d.Show();
            Check(types.Items.Count==1&&apps.Items.Count==3&&apply.Enabled,"history picker skips invalid entries");
            apps.SetItemChecked(1,true);
            using(var bmp=new Bitmap(d.Width,d.Height)){d.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("history-preview.png");}
            apply.PerformClick();Check(undo.Enabled&&apps.Items.Count==2,"history picker apply");
            undo.PerformClick();Check(!undo.Enabled&&apps.Items.Count==3,"history picker restore");d.Close();
#else
            d.ShowDialog(this);
#endif
        }
    }
}
