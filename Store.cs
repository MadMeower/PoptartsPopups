using System;
using System.Windows.Forms;
using System.Drawing;
using Microsoft.Win32;

partial class Pop
{
#if TEST
    const string Policy = Shell;
    static bool managedTest;
    static bool MachinePolicy() { return managedTest; }
#else
    const string Policy = @"Software\Policies\Microsoft\Windows\Explorer";
    static bool MachinePolicy()
    {
        using(var k=Registry.LocalMachine.OpenSubKey(Policy))
            return k!=null && k.GetValue(StoreValue)!=null;
    }
#endif
    const string StoreValue="NoUseStoreOpenWith", Owned="StoreSuggestionHidden";
    Button storeTab,storeApply,storeRestore;
    CheckBox storeBox;
    Label storeMessage;
    bool initialStore;

    static bool OwnsStore()
    {
        using(var k=Registry.CurrentUser.OpenSubKey(State))
            return k!=null && object.Equals(k.GetValue(Owned),1);
    }
    static object CurrentStore()
    {
        using(var k=Registry.CurrentUser.OpenSubKey(Policy))
            return k==null?null:k.GetValue(StoreValue);
    }
    static void SetStore(bool hide)
    {
        if(!hide && !OwnsStore())return;
        using(var p=Registry.CurrentUser.CreateSubKey(State))
        {
            if(!hide)
            {
                using(var k=Registry.CurrentUser.OpenSubKey(Policy,true))
                {
                    if(k!=null && object.Equals(k.GetValue(StoreValue),1))
                    {
                        k.DeleteValue(StoreValue);
                        if(k.GetValue(StoreValue)!=null)throw new Exception("Windows kept the Open with policy.");
                        RecordActivity("Settings","Restored Microsoft Store suggestions in Open with.");
                    }
                }
                p.DeleteValue(Owned,false);
                return;
            }
            if(MachinePolicy() || CurrentStore()!=null)
                throw new Exception("An existing Windows policy controls this option.");
            using(var k=Registry.CurrentUser.CreateSubKey(Policy))
            {
                if(k.GetValue(StoreValue)!=null)throw new Exception("The policy changed. Reopen Open with.");
                p.SetValue(Owned,1);
                try { k.SetValue(StoreValue,1,RegistryValueKind.DWord); }
                catch { p.DeleteValue(Owned,false); throw; }
                if(!object.Equals(k.GetValue(StoreValue),1))throw new Exception("Windows did not keep this setting.");
                RecordActivity("Settings","Hid Microsoft Store suggestions in Open with.");
            }
        }
    }
    void LoadStore(string note)
    {
        storeBox.Enabled=storeRestore.Enabled=storeApply.Enabled=false;
        try
        {
            object value=CurrentStore();
            bool own=OwnsStore(), locked=MachinePolicy() || (value!=null && !(own && object.Equals(value,1)));
            storeBox.Checked=initialStore=object.Equals(value,1);
            storeBox.Enabled=!locked;
            storeRestore.Enabled=own;
            storeMessage.Text=locked?"An existing Windows policy controls this option. It will stay unchanged.":note;
        }
        catch(Exception ex){storeMessage.Text=ex.Message;}
    }
    void BuildStore()
    {
        Caption("Open with",27,155,426,34,14,Ink,true);
        Caption("Choose how Windows suggests apps for files.",28,191,430,26,10,Muted);
        storeBox=Put(new CheckBox(),32,238,426,44,"   Hide the Microsoft Store suggestion",11,true);
        Caption("When Windows asks how to open an unfamiliar file, keep the list focused on installed apps.",54,284,389,62,10,Muted);
        Put(new Panel{BackColor=Color.Lavender},28,365,426,1,"",9);
        var history=Put(new Button(),28,383,426,47,"Manage Open with history…",10,true);
        history.Click+=(o,e)=>{try{HistoryDialog();}catch(Exception ex){Error(ex);}};
        storeMessage=Caption("",28,456,426,58,9.5f,Muted);
        storeRestore=ActionButton("Restore default",28,179,false);storeRestore.Top+=44;
        storeApply=ActionButton("Apply changes",259,195,true);storeApply.Top+=44;

        storeBox.CheckedChanged+=(o,e)=>storeApply.Enabled=storeBox.Enabled && storeBox.Checked!=initialStore;

        Action<bool> change=hide=>{
            try{SetStore(hide);LoadStore("Saved. Reopen the Open with dialog to check the change.");}
            catch(Exception ex){LoadStore(ex.Message);}
        };
        storeApply.Click+=(o,e)=>change(storeBox.Checked);
        storeRestore.Click+=(o,e)=>RestoreSection(2,()=>change(false));
    }
}
