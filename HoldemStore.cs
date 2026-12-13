using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace Tellbook
{
    internal sealed class DeskPreferences
    {
        public bool Audio=false, Animations=true, LargeText=false;
        public string Difficulty="Standard";
    }
    // Windows 10/11 provides winsqlite3 with the operating system.
    internal sealed partial class HoldemStore : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        delegate int Row(IntPtr state,int count,IntPtr values,IntPtr names);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]
        static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string path,out IntPtr db);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]
        static extern int sqlite3_close(IntPtr db);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]
        static extern int sqlite3_exec(IntPtr db,byte[] sql,Row row,IntPtr state,out IntPtr error);
        [DllImport("winsqlite3",CallingConvention=CallingConvention.Cdecl)]
        static extern void sqlite3_free(IntPtr ptr);
        IntPtr db;
        public readonly string DirectoryPath;
        public static readonly JavaScriptSerializer Json=new JavaScriptSerializer();
        public HoldemStore(string directory)
        {
            Directory.CreateDirectory(directory);DirectoryPath=directory;
            if(sqlite3_open16(Path.Combine(directory,"holdem.sqlite3"),out db)!=0) {Dispose();throw new IOException("Could not open the local game database.");}
            try
            {
                Run(@"PRAGMA busy_timeout=4000; PRAGMA journal_mode=WAL; PRAGMA synchronous=FULL;
CREATE TABLE IF NOT EXISTS settings(key TEXT PRIMARY KEY,value TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS active(slot INTEGER PRIMARY KEY CHECK(slot=1),id TEXT NOT NULL,revision INTEGER NOT NULL,state TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS profiles(id TEXT PRIMARY KEY,name TEXT NOT NULL,human INTEGER NOT NULL,hands INTEGER NOT NULL DEFAULT 0,wins INTEGER NOT NULL DEFAULT 0,net INTEGER NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS session_seats(profile TEXT PRIMARY KEY,balance INTEGER NOT NULL DEFAULT 1000 CHECK(balance>=0));
CREATE TABLE IF NOT EXISTS hands(session TEXT NOT NULL,number INTEGER NOT NULL,summary TEXT NOT NULL,actions TEXT NOT NULL,PRIMARY KEY(session,number));");
            }catch {Dispose();throw;}
        }
        static string ReadText(IntPtr ptr)
        {
            if(ptr==IntPtr.Zero)return "";
            int size=0;while(Marshal.ReadByte(ptr,size)!=0)size++;
            byte[] bytes=new byte[size];Marshal.Copy(ptr,bytes,0,size);return Encoding.UTF8.GetString(bytes);
        }
        static string TextValue(string s)
        {
            if(s.IndexOf('\0')>=0)throw new ArgumentException("Text contains a null character.");
            return "'"+s.Replace("'","''")+"'";
        }
        List<string[]> Run(string sql)
        {
            var result=new List<string[]>();
            Row callback=delegate(IntPtr _,int n,IntPtr values,IntPtr names)
            {
                var row=new string[n];for(int i=0;i<n;i++)row[i]=ReadText(Marshal.ReadIntPtr(values,i*IntPtr.Size));
                result.Add(row);return 0;
            };
            IntPtr error;
            if(sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),callback,IntPtr.Zero,out error)!=0)
            {
                string message=ReadText(error);sqlite3_free(error);throw new IOException("SQLite: "+message);
            }
            return result;
        }
        static string Key(Seat s) {return TextValue((s.Human?"human/":"ai/")+s.Name.ToUpperInvariant());}
        void Transaction(Action action)
        {
            Run("BEGIN IMMEDIATE");try {action();Run("COMMIT");}catch {Run("ROLLBACK");throw;}
        }
        public Holdem Load()
        {
            var row=Run("SELECT state FROM active").FirstOrDefault();
            return row==null?null:Json.Deserialize<Holdem>(row[0]);
        }
        public void Save(Holdem game,bool fresh,Action onHandComplete=null)
        {
            Transaction(delegate {
                if(!fresh)
                {
                    var existing=Run("SELECT id,revision FROM active").SingleOrDefault();
                    if(existing==null || existing[0]!=game.Id || Int32.Parse(existing[1])!=game.Revision-1) throw new InvalidOperationException("Session changed. Reopen your saved table.");
                }
                Run("DELETE FROM session_seats");
                foreach(Seat s in game.Seats)
                {
                    Run("INSERT OR IGNORE INTO profiles(id,name,human) VALUES("+Key(s)+","+TextValue(s.Name)+","+(s.Human?1:0)+")");
                    Run("INSERT INTO session_seats(profile,balance) VALUES("+Key(s)+","+s.Stack+")");
                }
                Run("INSERT OR REPLACE INTO active VALUES(1,"+TextValue(game.Id)+","+game.Revision+","+TextValue(Json.Serialize(game))+")");
                if(game.Stage!=Street.Complete)return;
                if(onHandComplete!=null)onHandComplete();
                var record=new {game.Dealer,game.Difficulty,game.Board,game.Decisions,Seats=game.Seats.Select(s=>new {s.Name,s.Human,s.Style,s.InHand,s.Start,s.Stack,s.Award}).ToArray()};
                Run("INSERT INTO hands VALUES("+TextValue(game.Id)+","+game.Number+","+TextValue(String.Join("\n",game.Log))+","+TextValue(Json.Serialize(record))+")");
                foreach(Seat s in game.Seats.Where(s=>s.InHand))
                {
                    Run("UPDATE profiles SET hands=hands+1,wins=wins+"+(s.Award>0?1:0)+",net=net+("+ (s.Stack-s.Start)+") WHERE id="+Key(s));
                }
            });
        }
        public List<string[]> History() {return Run("SELECT number,summary FROM hands ORDER BY rowid DESC LIMIT 100");}
        public List<string[]> Statistics() {return Run("SELECT name,human,hands,wins,net,COALESCE(balance,'—') FROM profiles LEFT JOIN session_seats ON profile=id ORDER BY human DESC,hands DESC,name");}
        public DeskPreferences Preferences()
        {
            var row=Run("SELECT value FROM settings WHERE key='desk'").FirstOrDefault();
            return row==null?new DeskPreferences():Json.Deserialize<DeskPreferences>(row[0]);
        }
        public void Preferences(DeskPreferences p) {Run("INSERT OR REPLACE INTO settings VALUES('desk',"+TextValue(Json.Serialize(p))+")");}
        public void ClearHistory() {Run("DELETE FROM hands");}
        public void Dispose() {if(db!=IntPtr.Zero){sqlite3_close(db);db=IntPtr.Zero;}}
    }
}
