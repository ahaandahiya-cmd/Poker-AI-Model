using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Tellbook
{
    internal static class Setup
    {
        static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","Tellbook");
        const string uninstallKey=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\TellbookStudio";
        static readonly string[] payload={"tellbook.exe","Tellbook.Studio.exe","Tellbook.model.xml","quit.cmd","LICENSE"};
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr wParam,string lParam,uint flags,uint timeout,out IntPtr result);
        internal static string ChangePath(string original,string directory,bool add)
        {
            var entries=(original??"").Split(';').Where(s=>s.Length!=0 && !String.Equals(s.Trim().Trim('"').TrimEnd('\\'),directory.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)).ToList();
            if(add) entries.Add(directory);
            return String.Join(";",entries);
        }
        static void RegisterPath(bool add)
        {
            using(var key=Registry.CurrentUser.CreateSubKey("Environment"))
            {
                string current=Convert.ToString(key.GetValue("Path","",RegistryValueOptions.DoNotExpandEnvironmentNames));
                var kind=key.GetValue("Path")==null?RegistryValueKind.ExpandString:key.GetValueKind("Path");
                key.SetValue("Path",ChangePath(current,root,add),kind);
            }
            IntPtr result; SendMessageTimeout(new IntPtr(0xffff),0x1a,IntPtr.Zero,"Environment",2,1000,out result);
        }
        internal static void Extract(string directory)
        {
            Directory.CreateDirectory(directory);
            foreach(string name in payload)
            {
                string dest=Path.Combine(directory,name),temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
                try
                {
                    using(Stream input=Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
                    using(var file=File.Create(temp)) {input.CopyTo(file); file.Flush(true);}
                    if(File.Exists(dest)) File.Replace(temp,dest,null); else File.Move(temp,dest);
                }
                finally { if(File.Exists(temp)) File.Delete(temp); }
            }
        }
        static void Install()
        {
            if(Runtime.Signal("Ready")) throw new IOException("Type quit in your terminal to stop Tellbook before installing.");
            Extract(root);
            string dest=Path.Combine(root,"Tellbook-Setup.exe");
            string self=Assembly.GetExecutingAssembly().Location;
            if(!String.Equals(dest,self,StringComparison.OrdinalIgnoreCase)) File.Copy(self,dest,true);
            RegisterPath(true);
            using(var key=Registry.CurrentUser.CreateSubKey(uninstallKey))
            {
                key.SetValue("DisplayName","Tellbook Poker AI Studio"); key.SetValue("DisplayVersion",typeof(Setup).Assembly.GetName().Version.ToString(3));
                key.SetValue("DisplayIcon",Path.Combine(root,"Tellbook.Studio.exe"));
                key.SetValue("UninstallString","\""+dest+"\" --uninstall");
            }
        }
        static int Remove(bool detached)
        {
            if(!detached)
            {
                if(MessageBox.Show("Remove the app and its terminal commands? Your trained model will be kept.","Uninstall Tellbook",MessageBoxButtons.YesNo)!=DialogResult.Yes) return 0;
                if(Runtime.Signal("Ready")) throw new IOException("Type quit to stop Tellbook, then uninstall again.");
                string copy=Path.Combine(Path.GetTempPath(),"Tellbook-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");
                File.Copy(Assembly.GetExecutingAssembly().Location,copy);
                Process.Start(copy,"--finish-uninstall "+Process.GetCurrentProcess().Id); return 0;
            }
            RegisterPath(false);
            foreach(string file in payload.Concat(new[]{"Tellbook-Setup.exe"})) File.Delete(Path.Combine(root,file));
            Registry.CurrentUser.DeleteSubKeyTree(uninstallKey,false);
            if(Directory.Exists(root) && !Directory.EnumerateFileSystemEntries(root).Any()) Directory.Delete(root);
            return 0;
        }
        [STAThread] static int Main(string[] args)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if(args.Length==2 && args[0]=="--extract") { Extract(Path.GetFullPath(args[1])); return 0; }
                if(args.Length==1 && args[0]=="--install") { Install(); return 0; }
                if(args.Length==1 && args[0]=="--uninstall") return Remove(false);
                if(args.Length==2 && args[0]=="--finish-uninstall")
                {
                    try { using(var p=Process.GetProcessById(Int32.Parse(args[1]))) p.WaitForExit(6000); } catch(ArgumentException) {}
                    return Remove(true);
                }
                using(var f=new Form{Text="Tellbook Setup",ClientSize=new Size(510,276),StartPosition=FormStartPosition.CenterScreen,
                    BackColor=Color.FromArgb(16,21,29),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false})
                {
                    var title=new Label{Text="Tellbook Studio",Left=26,Top=24,Width=450,Height=50,ForeColor=Color.White,Font=new Font("Segoe UI",24,FontStyle.Bold)};
                    var detail=new Label{Text="Install the poker studio and its trained model for your Windows account. Launch with tellbook in a new terminal.",Left=28,Top=93,Width=450,Height=80,ForeColor=Color.Gainsboro,Font=new Font("Segoe UI",12)};
                    var button=new Button{Text="Install Tellbook",Left=28,Top=194,Width=174,Height=44,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(157,246,216),ForeColor=Color.FromArgb(16,21,29)};
                    bool installed=false;
                    button.Click+=delegate {
                        if(installed) {f.Close(); return;}
                        try { Install(); installed=true; detail.Text="Installed. Open a new Command Prompt or PowerShell and type tellbook. Type quit to stop the model."; button.Text="Finish"; }
                        catch(Exception e) {MessageBox.Show(f,e.Message,"Installation",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
                    };
                    f.Controls.AddRange(new Control[]{title,detail,button}); Application.Run(f);
                }
                return 0;
            }
            catch(Exception e) { if(args.Length==0 || args[0]=="--uninstall") MessageBox.Show(e.Message,"Tellbook Setup"); return 1; }
        }
    }
}
