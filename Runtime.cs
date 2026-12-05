using System;
using System.IO;
using System.Security.Principal;
using System.Threading;

namespace Tellbook
{
    internal static class Runtime
    {
        public static readonly string Sid=WindowsIdentity.GetCurrent().User.Value;
        public static readonly string Scope=ModelScope();
        public static readonly string Prefix=@"Local\TellbookStudio2_"+Scope;
        static string ModelScope()
        {
            string directory=Environment.GetEnvironmentVariable("TELLBOOK_DATA_DIR");
            if(String.IsNullOrEmpty(directory)) return Sid;
            using(var hash=System.Security.Cryptography.SHA256.Create())
                return Sid+"_"+BitConverter.ToString(hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Path.GetFullPath(directory).ToUpperInvariant()))).Replace("-","");
        }
        public static bool Signal(string name)
        {
            try { using(var e=EventWaitHandle.OpenExisting(Prefix+name)) { if(name!="Ready") e.Set(); return true; } }
            catch(WaitHandleCannotBeOpenedException) { return false; }
        }
    }
}
