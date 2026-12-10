using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Tellbook
{
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [STAThread] static int Main()
        {
            SetProcessDPIAware(); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            bool first;
            using(var instance=new Mutex(true,@"Global\Tellbook_PokerStudio_v1_"+Runtime.Scope,out first))
            {
                if(!first) { Runtime.Signal("Show"); return 0; }
                try
                {
                    Store store; Memory memory;
                    string chosen=Environment.GetEnvironmentVariable("TELLBOOK_DATA_DIR");
                    try
                    {
                        store=new Store(String.IsNullOrEmpty(chosen)?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tellbook"):chosen);
                        memory=store.Load();
                    }
                    catch(UnauthorizedAccessException)
                    {
                        if(!String.IsNullOrEmpty(chosen)) throw;
                        store=new Store(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"TellbookData",Runtime.Sid)); memory=store.Load();
                    }
                    using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,Runtime.Prefix+"Show"))
                    using(var stop=new EventWaitHandle(false,EventResetMode.AutoReset,Runtime.Prefix+"Stop"))
                    using(var app=new TableWindow(store,memory,new Random()))
                    using(var tray=new NotifyIcon())
                    using(var menu=new ContextMenuStrip())
                    using(var tick=new System.Windows.Forms.Timer())
                    using(var ready=new EventWaitHandle(true,EventResetMode.ManualReset,Runtime.Prefix+"Ready"))
                    {
                        app.HideOnClose=true;
                        Action exit=delegate { app.Save(); app.HideOnClose=false; app.Close(); };
                        menu.Items.Add("Open Tellbook",null,delegate {app.ResumeTable();});
                        menu.Items.Add("Save and quit",null,delegate {exit();});
                        tray.Icon=app.Icon; tray.Text="Tellbook · Local model"; tray.ContextMenuStrip=menu; tray.DoubleClick+=delegate {app.ResumeTable();}; tray.Visible=true;
                        DateTime practice=DateTime.UtcNow,checkpoint=practice;
                        tick.Interval=250; tick.Tick+=delegate {
                            if(stop.WaitOne(0)) {exit(); return;}
                            if(show.WaitOne(0)) app.ResumeTable();
                            app.SyncContributions();
                            if(app.Visible) { practice=DateTime.UtcNow; return; }
                            DateTime now=DateTime.UtcNow;
                            if((now-practice).TotalSeconds>=3)
                            {
                                memory.Practice(); practice=now; tray.Text="Tellbook · Background self-play";
                                if((now-checkpoint).TotalSeconds>=15) {app.Save(); checkpoint=now;}
                            }
                        };
                        app.VisibleChanged+=delegate {if(app.Visible) tray.Text="Tellbook · Local model"; else if(app.HideOnClose) {app.Save(); tray.Text="Tellbook · Background self-play";}};
                        tick.Start(); Application.Run(app); tray.Visible=false;
                    }
                    return 0;
                }
                catch(Exception e) { MessageBox.Show("Tellbook could not open.\n\n"+e.Message,"Tellbook",MessageBoxButtons.OK,MessageBoxIcon.Error); return 1; }
            }
        }
    }
}
