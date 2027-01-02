using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pop {
    readonly string[] titles={"New menu","Send To","Open with","AI actions","Windows","Applications","Start folder","Appearance","Navigation","Overview","Startup manager","Poptart Patrol","Activity log","Cleanup","Settings","Buy Poptart treats"};
    readonly string[] glyphs={"\uE8A5","\uE724","\uE8A7","\uE945","\uE80A","\uECA5","\uE838","\uE7F4","\uE8B5","\uE80F","\uE7E8","\uEA18","\uE9D5","\uEA99","\uE713","\uEB51"};
    readonly Color navy=Color.FromArgb(22,22,50),lavender=Color.FromArgb(236,229,255),paper=Color.FromArgb(248,248,253);
    Panel[] sheets=new Panel[7];
    Button[] links=new Button[16];
    Label[] symbols=new Label[16],counts=new Label[4],eventsText=new Label[4],times=new Label[4],marks=new Label[4];
    Panel home,settingsPage,body,rail;
    Button commit,discard;
    Label pending,heading,guardTitle,guardHint,light,quip;
    TextBox query;
    ListBox results;
    int activePage=9;
    bool batchSaving,restartSuggested;
    HashSet<string> originalNew=new HashSet<string>(CI);
    decimal originalDelay;
    bool originalAuto;
    readonly List<int> hits=new List<int>();
    const AnchorStyles StretchX=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
    const AnchorStyles Stretch=StretchX|AnchorStyles.Bottom;

    class Card:Panel {
        public Card(){DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            using(var path=new GraphicsPath()){
                int r=20,w=Width-1,h=Height-1;
                path.AddArc(0,0,r,r,180,90);path.AddArc(w-r,0,r,r,270,90);
                path.AddArc(w-r,h-r,r,r,0,90);path.AddArc(0,h-r,r,r,90,90);path.CloseFigure();
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                using(var brush=new SolidBrush(Parent.BackColor))using(var outer=new Region(ClientRectangle)){
                    outer.Exclude(path);e.Graphics.FillRegion(brush,outer);
                }
                using(var border=new Pen(Color.FromArgb(218,218,236)))e.Graphics.DrawPath(border,path);
            }
        }
    }
    T Place<T>(Control parent,T item,int x,int y,int w,int h,AnchorStyles anchors=AnchorStyles.Top|AnchorStyles.Left) where T:Control{
        item.SetBounds(x,y,w,h);parent.Controls.Add(item);item.Anchor=anchors;return item;
    }
    Label TextAt(Control parent,string text,int x,int y,int w,int h,float size,bool bold=false,Color? color=null){
        return Place(parent,new Label{Text=text,UseMnemonic=false,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),ForeColor=color??Ink},x,y,w,h);
    }
    Label IconAt(Control parent,string code,int x,int y,int size,Color color){
        return Place(parent,new Label{Text=code,TextAlign=ContentAlignment.MiddleCenter,Font=new Font("Segoe MDL2 Assets",size),ForeColor=color},x,y,size*2+6,size*2+6);
    }
    void StyleButton(Button b,bool primary){
        b.FlatStyle=FlatStyle.Flat;b.Cursor=Cursors.Hand;b.FlatAppearance.BorderSize=primary?0:1;
        b.FlatAppearance.BorderColor=Color.FromArgb(199,184,248);b.BackColor=primary?Purple:Color.White;
        b.ForeColor=primary?Color.White:Purple;
    }
    Button Clicker(Control parent,string text,int x,int y,int w,Action action,bool primary=false){
        var b=Place(parent,new Button{Text=text,Font=new Font("Segoe UI",10,FontStyle.Bold)},x,y,w,38);
        StyleButton(b,primary);b.Click+=(s,e)=>action();return b;
    }
    void Portrait(Control parent,string resource,int x,int y,int w,int h){
        using(var stream=typeof(Pop).Assembly.GetManifestResourceStream(resource))
        using(var src=Image.FromStream(stream)){
            var box=Place(parent,new PictureBox{SizeMode=PictureBoxSizeMode.Zoom,Image=new Bitmap(src)},x,y,w,h);
            if(resource=="guard")box.Anchor=AnchorStyles.Top|AnchorStyles.Right;
            box.Disposed+=(s,e)=>box.Image.Dispose();
        }
    }
    void LinkAt(int id,int top){
        var b=links[id]=Place(rail,new Button{Text=titles[id],FlatStyle=FlatStyle.Flat,ForeColor=Color.White,
            TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(40,0,0,0),Font=new Font("Segoe UI",10.5f),Cursor=Cursors.Hand},11,top,220,31);
        b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=Color.FromArgb(66,53,124);
        symbols[id]=IconAt(b,glyphs[id],6,2,11,lavender);
        symbols[id].Click+=(s,e)=>b.PerformClick();
        b.Click+=(s,e)=>Navigate(id);
    }
    void BuildDashboard(Control[][] groups){
        Purple=Color.FromArgb(104,51,218);
        BackColor=paper;DoubleBuffered=true;ClientSize=new Size(1040,706);MinimumSize=new Size(740,490);
        AutoScroll=true;
        var canvas=Place(this,new Panel{MinimumSize=new Size(1040,706)},0,0,1040,706);
        ClientSizeChanged+=(s,e)=>{
            if(!IsHandleCreated)return;
            canvas.Size=new Size(Math.Max(canvas.MinimumSize.Width,ClientSize.Width),Math.Max(canvas.MinimumSize.Height,ClientSize.Height));
        };
        rail=Place(canvas,new Panel{BackColor=navy},0,0,242,706,AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left);
        Portrait(rail,"shield",12,10,76,76);
        TextAt(rail,"Poptart’s\nPopups",96,10,142,76,18,true,Color.White);
        LinkAt(9,95);
        TextAt(rail,"RIGHT-CLICK MENUS",23,130,196,24,9,true,Color.Thistle);
        int y=156;
        foreach(int id in new[]{0,1,2,4,5,3}){LinkAt(id,y);y+=33;}
        TextAt(rail,"FILE EXPLORER",23,355,200,24,9,true,Color.Thistle);
        for(int i=0;i<3;i++)LinkAt(6+i,379+i*33);
        TextAt(rail,"SYSTEM",23,477,200,24,9,true,Color.Thistle);
        for(int i=0;i<4;i++)LinkAt(10+i,500+i*33);
        LinkAt(14,634);LinkAt(15,667);
        links[14].Anchor=links[15].Anchor=AnchorStyles.Left|AnchorStyles.Bottom;
        sendTab=links[1];storeTab=links[2];actionsTab=links[3];windowsTab=links[4];appsTab=links[5];explorerTab=links[6];patrolButton=links[11];
        body=Place(canvas,new Panel(),266,0,750,706,Stretch);
        heading=TextAt(body,"Overview",0,8,410,60,25,true);
        BuildSearch();
        BuildRestartBar();
        var old=restartButton.Parent;
        var bar=Place(body,new Card{BackColor=Color.White},0,629,750,64,AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Bottom);
        pending=TextAt(bar,"No pending changes",17,10,225,44,11,true);
        Place(bar,restartButton,244,13,156,38);
        old.Visible=false;
        discard=Clicker(bar,"Discard",425,13,122,Discard);
        commit=Clicker(bar,"Apply changes",562,13,170,ApplyAll,true);
        foreach(var b in new[]{discard,commit,restartButton})b.Anchor=AnchorStyles.Top|AnchorStyles.Right;
        BuildOverview();
        settingsPage=Place(body,new Card{BackColor=Color.White},0,76,750,535,Stretch);
        TextAt(settingsPage,Brand+"  •  0.16.0",30,25,660,40,16,true);
        TextAt(settingsPage,"Sign-in cleanup",30,100,650,34,13,true);
        TextAt(settingsPage,"Set the delay on the New menu page. Apply changes takes effect immediately.",30,140,675,42,11,false,Muted);
        Clicker(settingsPage,"New menu",30,191,170,()=>Navigate(0));
        TextAt(settingsPage,"Monitoring and alerts",30,270,650,34,13,true);
        TextAt(settingsPage,"Choose when Poptart checks for changes and whether you receive notifications.",30,310,670,40,11,false,Muted);
        Clicker(settingsPage,"Poptart Patrol",30,363,170,()=>OpenTool(11));
        LayoutPages(groups);
        Navigate(9);
        Activated+=(s,e)=>{if(activePage==9&&!batchSaving)UpdateOverview();};
        FormClosing+=(s,e)=>{
#if !TEST
            if(!e.Cancel&&e.CloseReason==CloseReason.UserClosing&&Total()>0)
                e.Cancel=MessageBox.Show(this,"Discard your pending changes and close?",Brand,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes;
#endif
        };
        Shown+=(s,e)=>{
            var screen=Screen.FromControl(this).WorkingArea;
            if(Width>screen.Width||Height>screen.Height)Bounds=screen;
        };
    }

    void LayoutPages(Control[][] groups){
        var saves=new[]{applyNew,applySend,storeApply,null,windowsApply,appsApply,explorerApply};
        for(int i=0;i<groups.Length;i++){
            var page=sheets[i]=Place(body,new Card{BackColor=Color.White},0,76,750,535,Stretch);
            foreach(var c in groups[i]){
                if(c==saves[i]){page.Controls.Add(c);c.Visible=false;continue;}
                int x=c.Left,y=c.Top-132,w=c.Width,h=c.Height;
                if(x>250)x+=265;else if(w>300)w+=265;
                if(i==6&&c==explorerPages){
                    var clip=Place(page,new Panel(),26,22,695,364,StretchX);
                    explorerPages.Appearance=TabAppearance.FlatButtons;
                    explorerPages.SizeMode=TabSizeMode.Fixed;explorerPages.ItemSize=new Size(1,1);
                    Place(clip,c,-5,-10,706,386,StretchX);
                    foreach(TabPage sub in explorerPages.TabPages)foreach(Control item in sub.Controls){
                        item.Top=(int)(item.Top*1.25)+10;
                        if(item.Left>300)item.Left+=230;else if(item.Width>260)item.Width+=230;
                        if(item is Button)StyleButton((Button)item,false);
                        if(item is CheckBox)item.Height+=5;
                    }
                    continue;
                }
                if(i==6)y+=70;
                if(c is Button)StyleButton((Button)c,c.Text=="Open Actions settings");
                if(c is Label&&c.Font.Bold&&y<60)c.ForeColor=Purple;
                Place(page,c,x,y,w,h,x>500?AnchorStyles.Top|AnchorStyles.Right:w>550?StretchX:AnchorStyles.Top|AnchorStyles.Left);
            }
        }
        foreach(var c in options.Concat(appOptions).Concat(viewBoxes).Concat(new[]{custom,hotKey,general,storeBox,automatic}))
            c.CheckedChanged+=Edited;
        folderText.TextChanged+=Edited;delay.ValueChanged+=Edited;
        explorerPages.SelectedIndexChanged+=(s,e)=>{
            if(activePage<6||activePage>8)return;
            links[activePage].BackColor=navy;
            activePage=6+explorerPages.SelectedIndex;
            heading.Text=titles[activePage];links[activePage].BackColor=Purple;
        };
        RememberNew();
        explorerRestore.Text="Restore all Explorer settings";explorerRestore.Width=250;
    }
    void RememberNew(){
        originalNew=new HashSet<string>(rows.Where(x=>x.Value.Checked).Select(x=>x.Key),CI);
        originalAuto=automatic.Checked;originalDelay=delay.Value;
        if(commit!=null)UpdatePending();
    }
    void Edited(object s,EventArgs e){if(commit!=null&&!batchSaving)UpdatePending();}
    int Changes(int id){
        switch(id){
            case 0:return !applyNew.Enabled?0:rows.Count(x=>x.Value.Checked!=originalNew.Contains(x.Key))+
                (automatic.Checked!=originalAuto?1:0)+(automatic.Checked&&delay.Value!=originalDelay?1:0);
            case 1:return hidden==null||!applySend.Enabled?0:boxes.Count(x=>x.Value.Checked!=hidden.Contains(x.Key));
            case 2:return storeBox.Enabled&&storeBox.Checked!=initialStore?1:0;
            case 4:case 5:
                var before=id==4?initial:appInitial;
                return (id==4?options:appOptions).Where((box,i)=>box.Enabled&&box.Checked!=before[i]).Count();
            case 6:return !explorerApply.Enabled?0:viewBoxes.Where((box,i)=>box.Enabled&&box.Checked!=viewInitial[i]).Count()+
                ((custom.Checked?folderText.Text.Trim():null)!=initialFolder?1:0)+(general.Checked!=originalGeneral?1:0)+(hotKey.Checked!=initialHot?1:0);
            default:return 0;
        }
    }
    int Total(){return Enumerable.Range(0,7).Sum(i=>Changes(i));}
    void UpdatePending(){
        int n=Total();
        commit.Enabled=discard.Enabled=n>0;
        commit.BackColor=n>0?Purple:lavender;
        for(int i=0;i<6;i++)links[i].Text=titles[i]+(Changes(i)>0?"  •":"");
        for(int i=6;i<9;i++){
            bool dirty=explorerApply.Enabled&&((i==6&&((custom.Checked?folderText.Text.Trim():null)!=initialFolder||general.Checked!=originalGeneral||hotKey.Checked!=initialHot))||
                viewBoxes.Where((box,j)=>box.Parent==explorerPages.TabPages[i-6]&&box.Enabled&&box.Checked!=viewInitial[j]).Any());
            links[i].Text=titles[i]+(dirty?"  •":"");
        }
        pending.Text=n==0?(restartSuggested?"Restart recommended":"No pending changes"):n+" pending change"+(n==1?"":"s");
        restartButton.Enabled=n==0&&!restarting;
    }
    void RestoreSection(int i,Action restore){
#if !TEST
        string name=i==6?"all three Explorer pages":titles[i];
        if(MessageBox.Show(this,"Restore "+name+" now? Pending edits in this section will be discarded.",Brand,
            MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
#endif
        restore();
        if(i>=4)restartSuggested=true;
        UpdatePending();
    }
    bool CanReset(int i){
#if TEST
        return true;
#else
        if(Changes(i)==0)return true;
        return MessageBox.Show(this,"Discard pending edits in "+(i==6?"all Explorer pages":titles[i])+"?",Brand,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
#endif
    }
    void ReloadPage(int i){
        switch(i){
            case 0:RefreshNew(false);break;
            case 1:LoadSend("Hidden shortcuts move to a backup folder. No sign-in task is needed.");break;
            case 2:LoadStore("Applies to the Windows app picker. No sign-in task is needed.");break;
            case 4:case 5:LoadWindows(i==5?"Dimmed commands are unavailable. Some apps may keep commands after restart.":"Changes apply to your account.",i==5);break;
            case 6:LoadExplorer("Restore settings affects all three Explorer pages.");break;
        }
        UpdatePending();
    }
    void Discard(){
        foreach(int i in Enumerable.Range(0,7).Where(i=>Changes(i)>0).ToArray())ReloadPage(i);
    }
    void ApplyAll(){
        int page=-1;
        batchSaving=true;
        try{
            if(Changes(6)>0&&custom.Checked&&folderText.Text.Trim()!=initialFolder){page=6;CheckFolder(folderText.Text);}
            for(page=0;page<7;page++){
                if(Changes(page)==0)continue;
                switch(page){
                    case 0:SaveNew(false);break;
                    case 1:ChangeSend(false);break;
                    case 2:SetStore(storeBox.Checked);LoadStore("Saved. Reopen Open with to see the change.");break;
                    case 4:case 5:ApplyWindows(false,page==5);break;
                    case 6:SaveExplorer(false);break;
                }
                if(page>=4)restartSuggested=true;
            }
            if(activePage==9)UpdateOverview();
        }catch(Exception ex){
            if(page>=0&&page<7)Navigate(page);
            Error(new Exception("Saving stopped. Earlier changes may have been saved.\n\n"+ex.Message));
        }finally{batchSaving=false;UpdatePending();}
    }
    void Navigate(int id){
        results.Visible=false;
        if(id>=10&&id!=14){OpenTool(id);return;}
        activePage=id;
        heading.Text=titles[id];
        for(int i=0;i<links.Length;i++)links[i].BackColor=i==id?Purple:navy;
        home.Visible=id==9;settingsPage.Visible=id==14;
        int index=id<=8?Math.Min(6,id):-1;
        for(int i=0;i<7;i++)sheets[i].Visible=index==i;
        if(index>=0&&!batchSaving&&Changes(index)==0)ReloadPage(index);
        if(index==6)explorerPages.SelectedIndex=id-6;
        if(id==9)UpdateOverview();
        UpdatePending();
    }
    void OpenTool(int id){
        try{
            using(var d=id==10?StartupManager():id==11?PatrolDialog():id==12?ActivityDialog():id==13?CleanupDialog():SupportDialog())
                d.ShowDialog(this);
        }catch(Exception ex){Error(ex);}
        if(id==11)patrolButton.Text=titles[11];
        if(activePage==9)UpdateOverview();
    }
    void BuildSearch(){
        var frame=Place(body,new Panel{BackColor=Color.White,BorderStyle=BorderStyle.FixedSingle},418,19,332,37,AnchorStyles.Top|AnchorStyles.Right);
        IconAt(frame,"\uE721",6,4,10,Muted);
        query=Place(frame,new TextBox{AccessibleName="Search settings",BorderStyle=BorderStyle.None,Font=new Font("Segoe UI",11)},39,7,278,26);
        query.HandleCreated+=(s,e)=>Cue(query.Handle,0x1501,new IntPtr(1),"Search settings");
        results=Place(body,new ListBox{Visible=false,IntegralHeight=false,Font=new Font("Segoe UI",10.5f),ForeColor=Ink},351,58,399,200,AnchorStyles.Top|AnchorStyles.Right);
        Action search=()=>{
            hits.Clear();results.Items.Clear();
            string term=query.Text.Trim();
            if(term.Length==0){results.Visible=false;return;}
            string[] extra={"Google Docs Sheets Slides delay sign-in","destinations shortcuts","Store history","AI actions","Defender Share","Drive Spybot","This PC Win+E custom","View","Downloads grouping","","startup programs","guard alerts","log","","","donate"};
            for(int i=0;i<titles.Length;i++){
                IEnumerable<Control> controls=i<6?sheets[i].Controls.Cast<Control>():i<9?explorerPages.TabPages[i-6].Controls.Cast<Control>():Enumerable.Empty<Control>();
                if(i==0)controls=controls.Concat(rows.Values);
                if(i==1)controls=controls.Concat(boxes.Values);
                var match=controls.Where(c=>c is CheckBox||c is Button).Select(c=>c.Text.Trim()).FirstOrDefault(t=>t.IndexOf(term,StringComparison.OrdinalIgnoreCase)>=0);
                if(match==null&&(titles[i]+" "+extra[i]).IndexOf(term,StringComparison.OrdinalIgnoreCase)<0)continue;
                hits.Add(i);results.Items.Add(titles[i]+(match==null?"":"  ·  "+match));
            }
            if(hits.Count==0)results.Items.Add("No matching settings");
            results.Height=results.ItemHeight*results.Items.Count+6;
            results.SelectedIndex=0;results.Visible=true;results.BringToFront();
        };
        Action choose=()=>{int n=results.SelectedIndex;if(n<0||n>=hits.Count)return;int i=hits[n];query.Clear();Navigate(i);};
        query.TextChanged+=(s,e)=>search();query.Enter+=(s,e)=>search();
        results.MouseClick+=(s,e)=>choose();
        frame.Leave+=(s,e)=>{if(IsHandleCreated&&!Disposing)BeginInvoke((Action)(()=>{if(!results.Focused&&!query.Focused)results.Visible=false;}));};
        results.Leave+=(s,e)=>results.Visible=false;
        KeyEventHandler key=(s,e)=>{
            if(e.KeyCode==Keys.Escape)query.Clear();
            else if(e.KeyCode==Keys.Enter)choose();
            else if(results.Visible&&(e.KeyCode==Keys.Down||e.KeyCode==Keys.Up))
                results.SelectedIndex=Math.Max(0,Math.Min(results.Items.Count-1,results.SelectedIndex+(e.KeyCode==Keys.Down?1:-1)));
            else return;
            e.SuppressKeyPress=true;
        };
        query.KeyDown+=key;results.KeyDown+=key;
    }
    [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="SendMessageW",CharSet=System.Runtime.InteropServices.CharSet.Unicode)]
    static extern IntPtr Cue(IntPtr h,int msg,IntPtr param,string text);

    void BuildOverview(){
        home=Place(body,new Panel(),0,74,750,540,Stretch);
        var banner=Place(home,new Card{BackColor=lavender},0,0,750,154,StretchX);
        Portrait(banner,"guard",506,2,229,151);
        light=TextAt(banner,"●",21,14,32,42,20,true);
        guardTitle=TextAt(banner,"",53,14,453,42,19,true);
        guardHint=TextAt(banner,"",24,56,484,45,10.5f);
        Clicker(banner,"Patrol settings",25,102,163,()=>OpenTool(11));
        string[] stats={"Menu items hidden","Explorer tweaks","Startup apps off","Repairs today"};
        string[] icons={"\uE8FD","\uE838","\uE7E8","\uE90F"};
        var cards=new Panel[4];
        for(int i=0;i<4;i++){
            var card=cards[i]=Place(home,new Card{BackColor=Color.White},i*190,170,180,82);
            IconAt(card,icons[i],12,11,16,Purple);
            counts[i]=TextAt(card,"—",61,6,108,43,21,true);
            TextAt(card,stats[i],15,47,160,25,10,false,Muted);
        }
        home.Resize+=(s,e)=>{
            int gap=Math.Max(6,banner.Height/15),w=(home.Width-3*gap)/4;
            for(int i=0;i<4;i++){cards[i].Left=i*(w+gap);cards[i].Width=w;}
        };
        var feed=Place(home,new Card{BackColor=Color.White},0,269,750,269,Stretch);
        TextAt(feed,"Recent activity",21,11,384,39,16,true);
        var log=Clicker(feed,"View activity log",559,12,170,()=>OpenTool(12));
        log.Anchor=AnchorStyles.Top|AnchorStyles.Right;log.FlatAppearance.BorderSize=0;
        for(int i=0;i<4;i++){
            int y=56+i*40;
            marks[i]=IconAt(feed,"\uEA18",17,y+3,12,Purple);
            eventsText[i]=TextAt(feed,"",57,y,536,36,10.5f);eventsText[i].Anchor=StretchX;
            times[i]=TextAt(feed,"",598,y,128,36,10,false,Muted);times[i].TextAlign=ContentAlignment.MiddleRight;
            times[i].Anchor=AnchorStyles.Top|AnchorStyles.Right;
            Place(feed,new Panel{BackColor=Color.Lavender},22,y+37,704,1,StretchX);
        }
        quip=TextAt(feed,"",21,220,700,40,11,false,Muted);
        quip.Font=new Font("Segoe UI",11,FontStyle.Italic);
    }
    static int HiddenNewCount(RegistryKey p){
        var removed=Saved(p,"Removed");
        if(removed.Length==0)return 0;
        using(var k=Registry.CurrentUser.OpenSubKey(Shell))return removed.Except(Read(k),CI).Count();
    }
    static string Metric(Func<int> read){
        try{return read().ToString();}catch{return "—";}
    }
    void UpdateOverview(){
        try{
            using(var p=Registry.CurrentUser.OpenSubKey(State)){
                int mode=PatrolMode();
                System.Threading.EventWaitHandle h;
                bool live=System.Threading.EventWaitHandle.TryOpenExisting(GuardStopName,out h);
                if(live)using(h)live=!h.WaitOne(0);
                light.ForeColor=live?Color.SeaGreen:mode==2?Color.DarkOrange:Purple;
                guardTitle.Text=live?"Poptart is standing guard":mode==2?"Standing guard is paused":mode==1?"Poptart is on patrol":"Poptart is sleeping";
                guardHint.Text=live?(p!=null&&(int)p.GetValue("Delay",0)>0&&Saved(p,"Hide").Length>0?
                    "Watching for startup changes and unwanted New menu items.":"Watching startup entries. Enable sign-in cleanup to guard the New menu."):
                    mode==2?"Open Patrol settings and save Standing guard to start it again.":mode==1?"Checking startup entries once at sign-in.":"Background monitoring is off.";
                counts[0].Text=Metric(()=>HiddenNewCount(p)+Destinations(Stored).Count()+commands.Concat(appCommands).Count(set=>set.Any(v=>v.Mine)));
                counts[1].Text=Metric(()=>prefsList.Count(x=>x.Owned(p))+(TypeOwned(p)?1:0)+(ClassicOwned(p)?1:0)+(OwnLink(p)?1:0));
                counts[2].Text=Metric(()=>{var inv=new StartupInventory();inv.Read(false);return inv.Rows.Count(r=>r.StateText=="Disabled");});
                var entries=ActivityRows(p).Select(r=>r.Split(new[]{'\t'},3)).Where(x=>x.Length==3).ToArray();
                string today=DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture);
                var repairs=entries.Where(x=>x[0].StartsWith(today)&&x[1]=="New menu"&&x[2].StartsWith("Automatically hid ")).ToArray();
                counts[3].Text=repairs.Length.ToString();
                for(int i=0;i<4;i++){
                    bool exists=i<entries.Length;
                    marks[i].Visible=exists;
                    string message=exists?entries[i][2]:"";
                    eventsText[i].Text=!exists&&i==0?"No activity recorded yet.":message;
                    DateTime date;
                    times[i].Text=!exists?"":DateTime.TryParse(entries[i][0],System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,out date)?
                        (date.Date==DateTime.Today?date.ToShortTimeString():date.ToString("MMM d, t")):"Earlier";
                    bool warning=exists&&(entries[i][1]=="Errors"||message.StartsWith("Reappeared"));
                    bool repaired=message.StartsWith("Automatically hid ");
                    marks[i].Text=warning?"\uE7BA":repaired?"\uE930":"\uEA18";
                    marks[i].ForeColor=warning?Color.IndianRed:repaired?Color.SeaGreen:Purple;
                }
                quip.Text=repairs.Any(x=>x[2].Contains("Google"))?"“Google put it back. I took it out again.”  — Poptart":
                    live?"“I’m on duty. You’re on treat duty.”  — Poptart":"“Wake me if you need me.”  — Poptart";
            }
        }catch(Exception ex){guardTitle.Text="Status unavailable";guardHint.Text=ex.Message;light.ForeColor=Muted;}
    }
}

