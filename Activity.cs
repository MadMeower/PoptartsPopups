using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pop {
    const string ActivityKey="ActivityLog";
    const int ActivityLimit=500;
    static string OneLine(string text){
        var s=new string((text??"").Take(350).Select(c=>Char.IsControl(c)||Char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format?' ':c).ToArray());
        return s.Trim();
    }
    // Use the same reentrant mutex as Scan so clearing also covers the legacy Recent changes list.
    static void ActivityLock(Action action){
        using(var gate=new Mutex(false,@"Local\"+Product+"PatrolScan"+Sid)){
            try{if(!gate.WaitOne(5000))throw new Exception("Patrol is busy. Try again.");}catch(AbandonedMutexException){}
            try{action();}finally{gate.ReleaseMutex();}
        }
    }
    static string[] ActivityRows(RegistryKey p){
        if(p==null)return new string[0];
        if(p.GetValue(ActivityKey)!=null)return PatrolList(p,ActivityKey);
        return PatrolList(p,"PatrolLog").Select(v=>"Earlier\tStartup\t"+OneLine(v)).ToArray();
    }
    static void RecordActivity(string category,params string[] messages){
        if(messages.Length==0)return;
        try{
            ActivityLock(delegate{
                using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
                    if(p==null)return;
                    string prefix=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+"\t"+category+"\t";
                    var rows=messages.Reverse().Select(s=>prefix+OneLine(s)).Concat(ActivityRows(p)).Take(ActivityLimit).ToArray();
                    p.SetValue(ActivityKey,rows,RegistryValueKind.MultiString);
                    p.DeleteValue("ActivityError",false);
                }
            });
        }catch(Exception){
            // A log failure must never prevent or undo a successful settings change.
            try{using(var p=Registry.CurrentUser.OpenSubKey(State,true))if(p!=null)p.SetValue("ActivityError",1);}catch{}
        }
    }
    static void ClearActivity(){
        ActivityLock(delegate{
            using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
                if(p==null)return;
                p.DeleteValue("PatrolLog",false);p.DeleteValue(ActivityKey,false);p.DeleteValue("ActivityError",false);
            }
        });
    }
    static Form ActivityDialog(){
        var d=new Form{Text=Brand+"  •  Activity log",Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath),
            ClientSize=new Size(824,548),MinimumSize=new Size(680,460),Font=new Font("Segoe UI",10),BackColor=Color.White,
            ForeColor=Ink,StartPosition=FormStartPosition.CenterScreen};
        var horizontal=AnchorStyles.Left|AnchorStyles.Right;
        var bottom=AnchorStyles.Bottom|AnchorStyles.Left;
        var heading=new Label{Text="Patrol activity",Bounds=new Rectangle(18,15,425,39),Font=new Font("Segoe UI",18,FontStyle.Bold)};
        var note=new Label{Text="Times show when Poptart noticed a change. Windows doesn’t tell Poptart which app made it.",Bounds=new Rectangle(21,58,783,43),ForeColor=Muted,Anchor=horizontal|AnchorStyles.Top};
        var filter=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(22,102,176,30)};
        filter.Items.AddRange(new[]{"All activity","New menu","Startup","Settings","Patrol","Errors"});filter.SelectedIndex=0;
        var label=new Label{Text="Find",Bounds=new Rectangle(220,105,45,28)};
        var query=new TextBox{Bounds=new Rectangle(268,102,377,28),Anchor=horizontal|AnchorStyles.Top,AccessibleName="Find activity"};
        var reload=new Button{Text="Refresh",Bounds=new Rectangle(664,98,137,35),Anchor=AnchorStyles.Right|AnchorStyles.Top,FlatStyle=FlatStyle.Flat,ForeColor=Purple};
        var events=new ListView{View=View.Details,Bounds=new Rectangle(22,145,779,255),Anchor=horizontal|AnchorStyles.Top|AnchorStyles.Bottom,
            HeaderStyle=ColumnHeaderStyle.Nonclickable,FullRowSelect=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle};
        events.Columns.Add("Local time",164);events.Columns.Add("Category",102);events.Columns.Add("What happened",486);
        events.Resize+=(s,e)=>events.Columns[2].Width=Math.Max(230,events.ClientSize.Width-events.Columns[0].Width-events.Columns[1].Width-22);
        var spacing=new ImageList{ImageSize=new Size(1,26)};events.SmallImageList=spacing;
        var detail=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Muted,
            Bounds=new Rectangle(23,412,779,55),Anchor=bottom|AnchorStyles.Right};
        var count=new Label{Bounds=new Rectangle(22,484,451,52),Anchor=bottom|AnchorStyles.Right,ForeColor=Muted};
        var clear=new Button{Text="Clear log…",Bounds=new Rectangle(507,481,139,42),Anchor=AnchorStyles.Right|AnchorStyles.Bottom,FlatStyle=FlatStyle.Flat,ForeColor=Purple};
        var close=new Button{Text="Close",Bounds=new Rectangle(662,481,139,42),Anchor=AnchorStyles.Right|AnchorStyles.Bottom,FlatStyle=FlatStyle.Flat,BackColor=Purple,ForeColor=Color.White};
        d.Controls.AddRange(new Control[]{heading,note,filter,label,query,reload,events,detail,count,clear,close});
        d.Disposed+=(s,e)=>spacing.Dispose();
        string[] rows=new string[0];bool failed=false;
        Action show=()=>{
            events.BeginUpdate();events.Items.Clear();
            foreach(string row in rows){
                var parts=row.Split(new[]{'\t'},3);
                if(parts.Length!=3||(filter.SelectedIndex!=0&&filter.Text!=parts[1])||row.IndexOf(query.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
                var item=new ListViewItem(parts);
                item.ForeColor=parts[1]=="Errors"?Color.SaddleBrown:parts[1]=="New menu"?Purple:Ink;
                events.Items.Add(item);
            }
            events.EndUpdate();clear.Enabled=rows.Length!=0||failed;
            count.Text=failed?"Some activity could not be recorded.":events.Items.Count+" of "+rows.Length+" events shown   •   Last 500 kept on this PC";
            detail.Text=rows.Length==0?"No activity recorded yet.":events.Items.Count==0?"No matching activity.":"Select an event for the full description.";
        };
        Action read=()=>{
            try{
                using(var p=Registry.CurrentUser.OpenSubKey(State)){rows=ActivityRows(p);failed=p!=null&&p.GetValue("ActivityError")!=null;}
                show();
            }catch(Exception ex){Error(ex);}
        };
        events.SelectedIndexChanged+=(s,e)=>{if(events.SelectedItems.Count>0)detail.Text=events.SelectedItems[0].SubItems[2].Text;};
        query.TextChanged+=(s,e)=>show();filter.SelectedIndexChanged+=(s,e)=>show();reload.Click+=(s,e)=>read();
        clear.Click+=(s,e)=>{
            if(MessageBox.Show(d,"Clear all activity and recent startup changes, including filtered entries? Your settings and startup baseline will stay in place.",Brand,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try{ClearActivity();read();}catch(Exception ex){Error(ex);}
        };
        close.Click+=(s,e)=>d.Close();d.CancelButton=close;read();return d;
    }
#if TEST
    static void TestActivity(RegistryKey shell){
        using(var p=Registry.CurrentUser.OpenSubKey(State,true)){
            var current=ActivityRows(p);
            Check(current.Any(s=>s.Contains("Enabled in Poptart"))&&current.Any(s=>s.Contains("Disabled in Poptart")),"startup activity");
            Check(current.Any(s=>s.Contains("Applied —"))&&current.Any(s=>s.Contains("Restored previous setting")),"cleanup history");
            var baseline=PatrolList(p,"PatrolBaseline");
            ClearActivity();
            p.SetValue("PatrolLog",new[]{"Jan 1, 08:15:00   Added   Example"});
            RecordActivity("Patrol","Test");
            Check(ActivityRows(p).Length==2&&ActivityRows(p)[1].Contains("Example"),"import earlier history once");
            RecordActivity("Startup","Demo\r\n\tname");
            Check(ActivityRows(p)[0].Split('\t').Length==3,"safe rows");
            RecordActivity("Settings",Enumerable.Range(1,505).Select(n=>"Change "+n).ToArray());
            var capped=ActivityRows(p);
            Check(capped.Length==500&&capped.First().EndsWith("Change 505")&&capped.Last().EndsWith("Change 6"),"rolling history");
            ClearActivity();
            Check(ActivityRows(p).Length==0&&PatrolList(p,"PatrolLog").Length==0&&baseline.SequenceEqual(PatrolList(p,"PatrolBaseline")),"clear preserves baseline");
            string[] sample={".gdoc",".gsheet",".gslides",".txt","Folder"};
            shell.SetValue("Classes",sample);
            Clean(p,ids,false);
            Persist(p,"Hide",ids);
            p.SetValue("Delay",60);
            p.SetValue("PatrolAlerts",1);
            shell.SetValue("Classes",sample);
            int notifications=0;
            ReapplySavedNewMenu(true,"Standing guard",s=>notifications++);
            ReapplySavedNewMenu(true,"Standing guard",s=>notifications++);
            var log=ActivityRows(p);
            Check(notifications==1&&log.Length==3&&log[0].Contains("Automatically hid")&&log[1].Contains("Reappeared")&&log[1].Contains("Google Docs"),"one alert per verified repair");
            Clean(p,new string[0],false);
            Check(ActivityRows(p)[0].Contains("Restored Google Docs")&&sample.SequenceEqual(Read(shell)),"undo in activity");
            RecordActivity("Settings","Applied — Hide Widgets and weather");
            RecordActivity("Startup","Added   Personal / Sample editor");
            using(var form=ActivityDialog()){
                form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-4000,-4000);form.Show();form.Refresh();
                var list=form.Controls.OfType<ListView>().Single();
                using(var image=new Bitmap(form.Width,form.Height)){form.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));image.Save("activity-preview.png");}
                var filter=form.Controls.OfType<ComboBox>().Single();filter.SelectedIndex=1;
                Check(list.Items.Count==4,"activity category");
                form.Controls.OfType<TextBox>().Single(b=>!b.ReadOnly).Text="reappeared";
                Check(list.Items.Count==1,"activity search");
                form.Close();
            }
            foreach(string fixture in new[]{"Hide","HideClasses","Removed","RemovedClasses","Delay","Original"})p.DeleteValue(fixture,false);
            p.SetValue("PatrolAlerts",0);
            ClearActivity();
        }
    }
#endif
}
