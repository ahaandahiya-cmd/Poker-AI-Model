using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace Tellbook
{
    static class Launcher
    {
        static int Main(string[] args)
        {
            string command=args.Length==0?"open":args[0].ToLowerInvariant();
            if(args.Length>1 || (command!="open" && command!="quit" && command!="status" && command!="update"))
            { Console.WriteLine("Usage: tellbook [open | status | update | quit]"); return 2; }
            try
            {
                if(command=="update") { Distribution.Updates(); return 0; }
                if(command=="status") { Console.WriteLine(Runtime.Signal("Ready")?"Tellbook is running.":"Tellbook is stopped."); return 0; }
                if(command=="quit")
                {
                    if(!Runtime.Signal("Stop")) {Console.WriteLine("Tellbook is stopped."); return 0;}
                    for(int i=0;i<100 && Runtime.Signal("Ready");i++) Thread.Sleep(100);
                    if(Runtime.Signal("Ready")) {Console.Error.WriteLine("Still running. Check the window for a save error."); return 1;}
                    Console.WriteLine("Tellbook saved and stopped."); return 0;
                }
                if(!Runtime.Signal("Show"))
                {
                    using(var process=Process.Start(new ProcessStartInfo(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Tellbook.Studio.exe")){UseShellExecute=false}))
                    {
                        for(int i=0;i<100 && !Runtime.Signal("Ready");i++) {if(process.HasExited && process.ExitCode!=0) break; Thread.Sleep(100);}
                    }
                    if(!Runtime.Signal("Ready")) { Console.Error.WriteLine("Studio did not start. Check the window or close an older version."); return 1; }
                }
                Console.WriteLine("Tellbook is open. Close the window to train in the background. Type quit to stop."); return 0;
            }
            catch(Exception e) { Console.Error.WriteLine(e.Message); return 1; }
        }
    }
}
