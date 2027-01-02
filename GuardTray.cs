using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pop {
    static string GuardStopName { get { return @"Local\"+Product+".GuardStop."+Sid; } }
    static bool SignalGuardStop(){
        EventWaitHandle handle;
        if(!EventWaitHandle.TryOpenExisting(GuardStopName,out handle))return false;
        using(handle)return handle.Set();
    }
    static string AlertMessage(string[] changes){
        return changes[0].Substring(0,Math.Min(140,changes[0].Length))+
            (changes.Length>1?" and "+(changes.Length-1)+" more":"")+". Review in Poptart.";
    }
    static void OpenFromTray(string args){
        try{StartInteractive(Exe,args).Dispose();}catch(Exception e){Error(e);}
    }
    static int RunGuard(){
        bool created;
        using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,GuardStopName,out created)){
            if(!created)return 0;
            using(var marshal=new Control())
            using(var menu=new ContextMenuStrip())
            using(var pic=Icon.ExtractAssociatedIcon(Application.ExecutablePath))
            using(var icon=new NotifyIcon{Icon=pic,Text=Brand+" - Standing guard",ContextMenuStrip=menu}){
                // Marshal all tray activity to a Windows message loop, even during a blocking registry wait.
                marshal.CreateControl();
                var status=menu.Items.Add("Standing guard");status.Enabled=false;
                menu.Items.Add(new ToolStripSeparator());
                var open=menu.Items.Add("Open "+Brand,null,(s,e)=>OpenFromTray(""));
                menu.Items.Add("Activity log…",null,(s,e)=>OpenFromTray("--activity"));
                menu.Items.Add("Patrol settings…",null,(s,e)=>OpenFromTray("--patrol-settings"));
                menu.Items.Add("Manage startup…",null,(s,e)=>OpenFromTray("--manage-startup"));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Exit guard until next sign-in",null,(s,e)=>{RecordActivity("Patrol","Exited Standing guard until next sign-in.");stop.Set();});
                icon.MouseDoubleClick+=(s,e)=>{if(e.Button==MouseButtons.Left)open.PerformClick();};
                icon.BalloonTipClicked+=(s,e)=>OpenFromTray("--activity");
                Action<string> alert=message=>{
                    string text=OneLine(message);
                    try{marshal.BeginInvoke((Action)delegate{icon.ShowBalloonTip(5000,"Poptart Patrol",text.Substring(0,Math.Min(220,text.Length)),ToolTipIcon.Info);});}
                    catch(InvalidOperationException){}
                };
                int result=0;
                var worker=new Thread(delegate(){
                    try{
                        while(!stop.WaitOne(0)){
                            using(var src=new PatrolSources()){
                                src.Open(true);
                                var changes=Scan(src);
                                using(var p=Registry.CurrentUser.OpenSubKey(State)){
                                    if(p==null||(int)p.GetValue("PatrolMode",-1)!=2)break;
                                    if(changes.Length>0&&(int)p.GetValue("PatrolAlerts",0)==1){
                                        string message=AlertMessage(changes);
                                        alert(message);
                                    }
                                }
                                WaitForPatrolChange(src.Signal,stop,alert);
                                if(stop.WaitOne(400))break;
                            }
                        }
                    }catch(Exception ex){result=1;PatrolError(ex);RecordActivity("Errors","Standing guard stopped unexpectedly ("+ex.GetType().Name+").");}
                    finally{
                        try{marshal.BeginInvoke((Action)delegate{Application.ExitThread();});}
                        catch(InvalidOperationException){}
                    }
                }){IsBackground=true,Name="Poptart guard"};
                icon.Visible=true;
                RecordActivity("Patrol","Standing guard started.");
#if TEST
                var field=typeof(NotifyIcon).GetField("added",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                if(field==null||!(bool)field.GetValue(icon))throw new Exception("Explorer did not accept the tray icon.");
                using(var p=Registry.CurrentUser.OpenSubKey(State,true))p.SetValue("TestTray",icon.Text);
                menu.CreateControl();
                menu.PerformLayout();
                using(var image=new Bitmap(menu.Width,menu.Height)){
                    menu.DrawToBitmap(image,new Rectangle(Point.Empty,image.Size));
                    image.Save(System.IO.Path.Combine(Dir,"tray-preview.png"));
                }
#endif
                try{
                    worker.Start();
                    Application.Run();
                }finally{
                    icon.Visible=false;
#if TEST
                    using(var p=Registry.CurrentUser.OpenSubKey(State,true))if(p!=null)p.DeleteValue("TestTray",false);
#endif
                    stop.Set();
                    worker.Join(2000);
                }
                return result;
            }
        }
    }
}
