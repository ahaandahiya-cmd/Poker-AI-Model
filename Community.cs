using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Tellbook
{
    internal sealed class Distribution
    {
        static Distribution() { ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; }
        internal const string ReleasePage="https://github.com/ahaandahiya-cmd/Poker-AI-Model/releases/latest";
        internal const string Raw="https://raw.githubusercontent.com/ahaandahiya-cmd/Poker-AI-Model/main/";
        public int schema {get;set;}
        public string collector {get;set;}
        public string publishable_key {get;set;}
        public string store_url {get;set;}
        public bool CanSubmit()
        {
            Uri url;
            return schema==1 && Uri.TryCreate(collector,UriKind.Absolute,out url) && url.Scheme=="https" &&
                url.Host.EndsWith(".supabase.co",StringComparison.OrdinalIgnoreCase) && url.IsDefaultPort &&
                url.UserInfo=="" && url.PathAndQuery=="/" && url.Fragment=="" && publishable_key!=null &&
                publishable_key.StartsWith("sb_publishable_",StringComparison.Ordinal) && publishable_key.Length<256;
        }
        internal static T Fetch<T>(string url,string json=null,string publicKey=null)
        {
            var req=(HttpWebRequest)WebRequest.Create(url); req.UserAgent="Tellbook-Studio"; req.Timeout=8000;
            req.ReadWriteTimeout=8000; req.AllowAutoRedirect=false;
            if(publicKey!=null) req.Headers["apikey"]=publicKey;
            if(json!=null)
            {
                req.Method="POST"; req.ContentType="application/json";
                byte[] bytes=Encoding.UTF8.GetBytes(json); req.ContentLength=bytes.Length;
                using(var s=req.GetRequestStream()) s.Write(bytes,0,bytes.Length);
            }
            using(var response=(HttpWebResponse)req.GetResponse())
            using(var s=response.GetResponseStream())
            using(var data=new MemoryStream())
            {
                if(response.StatusCode!=HttpStatusCode.OK) throw new IOException("Unexpected response.");
                byte[] buf=new byte[4096]; int n;
                while((n=s.Read(buf,0,buf.Length))>0) { if(data.Length+n>65536) throw new IOException("Response too large."); data.Write(buf,0,n); }
                return new JavaScriptSerializer().Deserialize<T>(Encoding.UTF8.GetString(data.ToArray()));
            }
        }
        public static Distribution Read() { return Fetch<Distribution>(Raw+"channel.json"); }
        public static void Updates() { Process.Start(new ProcessStartInfo(ReleasePage){UseShellExecute=true}); }
    }
    internal sealed class CommunityPolicy
    {
        public int revision {get;set;}
        public double[] probabilities {get;set;}
        public bool Valid() { return revision>=0 && probabilities!=null && (revision==0?probabilities.Length==0:
            probabilities.Length==12 && probabilities.All(p=>p>=0 && p<=1)); }
    }
    internal sealed class Contribution
    {
        public string batch_id {get;set;}
        public int[] counts {get;set;}
        public DateTime created {get;set;}
    }
    internal sealed class Preferences
    {
        public bool Share {get;set;}
        public int Hands {get;set;}
        public int[] Counts {get;set;}
        public List<Contribution> Queue {get;set;}
        public Preferences() { Counts=new int[24]; Queue=new List<Contribution>(); }
    }
    internal sealed class Community
    {
        readonly string path;
        Preferences state;
        bool busy;
        int generation;
        Match partialMatch;
        int partialHand;
        DateTime retryAfter;
        readonly JavaScriptSerializer json=new JavaScriptSerializer();
        internal string Status="Sharing is off.";
        public bool Enabled {get {return state.Share;}}
        public int Pending {get {return state.Queue.Count;}}
        public Community(string directory)
        {
            path=Path.Combine(directory,"community-v1.json");
            try { state=json.Deserialize<Preferences>(File.ReadAllText(path));
                if(state==null || state.Hands<0 || state.Hands>=64 || state.Counts==null || state.Counts.Length!=24 || state.Queue==null)
                    throw new InvalidDataException();
            } catch {state=new Preferences();}
            if(Enabled) Status="Sharing enabled.";
        }
        void Save(Preferences value)
        {
            string temp=path+".tmp";
            File.WriteAllText(temp,json.Serialize(value),new UTF8Encoding(false));
            if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
        }
        public void Consent(bool allow, Match current=null)
        {
            if(allow==Enabled) return;
            var next=new Preferences{Share=allow}; Save(next); state=next; generation++;
            partialMatch=allow && current!=null && !current.Ended && current.History.Length>0?current:null;
            partialHand=partialMatch==null?0:current.Number;
            Status=allow?"Sharing enabled for future solo hands.":"Sharing off. Unsent counts cleared.";
        }
        public void Observe(Match match)
        {
            if(!Enabled || !match.Ended) return;
            if(partialMatch==match && partialHand==match.Number) return;
            partialMatch=null;
            for(int i=0;i<match.History.Length;i++)
            {
                if(i%2==match.AiSeat) continue;
                int bin=(match.HumanCard*4+Kuhn.Index(match.History.Substring(0,i)))*2;
                state.Counts[bin+(match.History[i]=='b'?1:0)]++;
            }
            if(++state.Hands==64)
            {
                if(state.Queue.Count>=8) state.Queue.RemoveAt(0);
                state.Queue.Add(new Contribution{batch_id=Guid.NewGuid().ToString(),counts=state.Counts,created=DateTime.UtcNow});
                state.Hands=0; state.Counts=new int[24];
            }
            try {Save(state);} catch(IOException) {Status="Could not save contribution counts.";}
            catch(UnauthorizedAccessException) {Status="Could not save contribution counts.";}
        }
        public async void Flush()
        {
            if(!Enabled || busy || state.Queue.Count==0 || DateTime.UtcNow<retryAfter) return;
            busy=true; int epoch=generation;
            try
            {
                state.Queue.RemoveAll(b=>b.created<DateTime.UtcNow.AddDays(-30));
                if(state.Queue.Count==0) { Save(state); return; }
                var batch=state.Queue[0];
                var channel=await Task.Run(()=>Distribution.Read());
                if(epoch!=generation) return;
                if(!channel.CanSubmit()) {Status="Collector offline. Counts are queued locally.";return;}
                string payload=json.Serialize(new {batch_id=batch.batch_id,counts=batch.counts});
                bool accepted=await Task.Run(()=>Distribution.Fetch<bool>(channel.collector.TrimEnd('/')+"/rest/v1/rpc/tellbook_submit",payload,channel.publishable_key));
                if(epoch!=generation) return;
                if(accepted) {state.Queue.Remove(batch);Save(state);Status="Batch received by the shared model service.";}
            }
            catch(Exception) {if(epoch==generation) Status="Upload pending. Tellbook will retry.";}
            finally {busy=false;retryAfter=DateTime.UtcNow.AddMinutes(5);}
        }
    }
}
