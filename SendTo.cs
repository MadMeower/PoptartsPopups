using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;

partial class Pop
{
#if TEST
    static string SendFolder = Dir + "-Fixture";
#else
    static string SendFolder = Environment.GetFolderPath(Environment.SpecialFolder.SendTo);
#endif
    static string Stored = Path.Combine(Dir,"Hidden SendTo");
    static string[] Types = { ".lnk", ".ZFSendToTarget", ".DeskLink", ".mydocs", ".MAPIMail" };
    static IEnumerable<string> Destinations(string folder)
    {
        if (folder == Stored && !Directory.Exists(folder)) yield break;
        foreach (string path in Directory.GetFiles(folder))
        {
            if (!Types.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase)) continue;
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0)
                yield return Path.GetFileName(path);
        }
    }
    static void MoveItems(IEnumerable<string> hide, IEnumerable<string> restore)
    {
        var moves = new List<KeyValuePair<string,string>>();
        foreach (string name in hide.Concat(restore))
        {
            bool hiding = hide.Contains(name);
            string src = Path.Combine(hiding ? SendFolder : Stored,name);
            string dst = Path.Combine(hiding ? Stored : SendFolder,name);
            if (File.Exists(dst) || Directory.Exists(dst))
                throw new IOException("Two copies of " + name + " exist. Rename one before continuing. No files were replaced.\n\n" + SendFolder + "\n" + Stored);
            if (!File.Exists(src)) throw new IOException(name+" changed. Reopen the Send To tab.");
            moves.Add(new KeyValuePair<string,string>(src,dst));
        }
        if (hide.Any()) Directory.CreateDirectory(Stored);
        var done = new Stack<KeyValuePair<string,string>>();
        try
        {
            foreach(var m in moves) { File.Move(m.Key,m.Value); done.Push(m); }
        }
        catch
        {
            foreach(var m in done) File.Move(m.Value,m.Key);
            throw;
        }
        if (Directory.Exists(Stored) && !Directory.EnumerateFileSystemEntries(Stored).Any()) Directory.Delete(Stored);
    }

    Button actionsTab,sendTab, applySend, resetSend;
    Panel list;
    Label notice;
    Dictionary<string,CheckBox> boxes = new Dictionary<string,CheckBox>(StringComparer.OrdinalIgnoreCase);
    HashSet<string> hidden;
    void LoadSend(string message)
    {
        applySend.Enabled = resetSend.Enabled = false;
        while(list.Controls.Count>0) list.Controls[0].Dispose();
        boxes.Clear();
        try
        {
            hidden = new HashSet<string>(Destinations(Stored),StringComparer.OrdinalIgnoreCase);
            string[] active = Destinations(SendFolder).ToArray();
            var names = active.Union(hidden,StringComparer.OrdinalIgnoreCase).OrderBy(n=>n,StringComparer.CurrentCultureIgnoreCase).ToArray();
            int scale = list.Width;
            foreach(string n in names)
            {
                var row = new CheckBox { Text="   "+Path.GetFileNameWithoutExtension(n), UseMnemonic=false,
                    Checked=hidden.Contains(n), AutoEllipsis=true, Font=list.Font,
                    Bounds=new Rectangle(4,boxes.Count*list.Font.Height*2,scale-28,list.Font.Height*2) };
                row.CheckedChanged+=Edited;boxes.Add(n,row); list.Controls.Add(row);
            }
            notice.ForeColor = Muted;
            notice.Text = names.Length==0 ? "No supported Send To destinations found." : message;
            applySend.Enabled = names.Length>0;
            resetSend.Enabled = hidden.Count>0;
            if(active.Any(hidden.Contains)){
                notice.ForeColor=Color.SaddleBrown;
                notice.Text="Duplicate destination: "+active.First(hidden.Contains)+". Restore to see both locations.";
            }
        }
        catch(Exception ex){notice.Text=ex.Message;notice.ForeColor=Color.SaddleBrown;}
    }
    void ChangeSend(bool restoreAll)
    {
        try
        {
            var hide = boxes.Keys.Where(n=>!restoreAll && boxes[n].Checked && !hidden.Contains(n)).ToArray();
            var restore = hidden.Where(n=>restoreAll || !boxes[n].Checked).ToArray();
            MoveItems(hide,restore);
            if(hide.Length+restore.Length>0)RecordActivity("Settings","Send To — "+hide.Length+" hidden, "+restore.Length+" restored.");
            LoadSend("Saved. Reopen Send To to see your changes.");
        }
        catch(Exception ex){if(batchSaving)throw;LoadSend("Check the destinations and try again.");Error(ex);}
    }
    void BuildTabs()
    {
        var first = Controls.Cast<Control>().ToArray();
        foreach(var c in first)c.Top+=44;
        Caption("Manage Send To",27,155,256,34,14,Ink,true);
        var add=Put(new Button(),298,155,156,34,"Add folder…",10,true);
        add.Click+=(o,e)=>ChooseDestination();
        Caption("Check destinations to hide. Uncheck to restore.",28,191,430,26,10,Muted);
        list=Put(new Panel {AutoScroll=true},28,228,426,224,"",10.5f);
        notice=Caption("",28,456,426,58,9.5f,Muted);
        resetSend=ActionButton("Restore all",28,179,false);resetSend.Top+=44;
        applySend=ActionButton("Apply changes",259,195,true);applySend.Top+=44;
        resetSend.Click+=(o,e)=>RestoreSection(1,()=>ChangeSend(true));
        applySend.Click+=(o,e)=>ChangeSend(false);
        var second=Controls.Cast<Control>().Where(c=>!first.Contains(c)).ToArray();
        BuildStore();
        var third=Controls.Cast<Control>().Where(c=>!first.Contains(c) && !second.Contains(c)).ToArray();
        Caption("AI actions in File Explorer",27,155,430,34,14,Ink,true);
        Caption("Explorer may still show AI actions with “No actions available” after you turn off every app.",28,193,426,60,10,Muted);
        Caption("1    Open Settings > Apps > Actions.",28,264,430,34,10,Ink,true);
        Caption("2    Turn off apps to disable their actions.",28,304,438,34,10,Ink,true);
        Caption("3    Right-click an image to check the result.",28,344,438,34,10,Ink,true);
        Put(new Panel {BackColor=Color.Lavender},28,395,426,1,"",9);
        Caption("These switches can affect suggestions elsewhere in Windows. Turn apps back on in Settings to restore their actions.",28,403,426,86,10,Muted);
        var launch=ActionButton("Open Actions settings",28,426,true);
        launch.Top+=44;
        launch.Click+=(o,e)=>{
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:appactions"){ UseShellExecute=true }); }
            catch(Exception ex){Error(ex);}
        };
        var fourth=Controls.Cast<Control>().Except(first).Except(second).Except(third).ToArray();
        BuildWindows();
        var fifth=Controls.Cast<Control>().Except(first).Except(second).Except(third).Except(fourth).ToArray();
        BuildApps();
        var sixth=Controls.Cast<Control>().Except(first).Except(second).Except(third).Except(fourth).Except(fifth).ToArray();
        var prior=Controls.Cast<Control>().ToArray();
        BuildExplorer();
        var seventh=Controls.Cast<Control>().Except(prior).ToArray();
        BuildDashboard(new[]{first,second,third,fourth,fifth,sixth,seventh});
    }
}
