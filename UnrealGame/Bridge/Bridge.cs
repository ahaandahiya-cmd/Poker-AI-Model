using System;
using System.IO;
using System.Linq;
using System.Text;

namespace Tellbook
{
    public sealed class TableCommand
    {
        public int protocol,revision=-1,actor=-1,humans=1,count=4,target;
        public string command,id,move,readyToken,difficulty="Standard";
        public string[] names;
    }
    internal static class Bridge
    {
        static readonly Random rng=new Random();
        static object Execute(TableCommand q,HoldemStore db)
        {
            if(q==null || q.protocol!=1)throw new ArgumentException("Unsupported protocol.");
            if(q.command=="memory" || q.command=="remember" || q.command=="forget"){
                if(q.command!="memory")db.SetOpponentMemory(q.command=="remember");
                return new {remember=db.RemembersOpponents()};
            }
            if(q.command=="stats")return new {rows=db.Statistics()};
            if(q.command=="history")return new {rows=db.History()};
            var g=db.Load();
            string gate=Path.Combine(db.DirectoryPath,"turn.ready");
            string issued=null;
            if(q.command=="view" && File.Exists(gate))File.Delete(gate);
            if(q.command=="start")
            {
                if(q.count!=2 && q.count!=4 || q.humans<1 || q.humans>q.count || q.count==2 && q.humans!=1)throw new ArgumentException("Invalid seats.");
                if(g!=null && (q.id!=g.Id || q.revision!=g.Revision))throw new InvalidOperationException("Refresh before starting another table.");
                var seats=Enumerable.Range(0,q.count).Select(i=>new Seat{Human=i<q.humans,
                    Name=i<q.humans?(q.names!=null && i<q.names.Length?q.names[i]:"Player "+(i+1)):new[]{"You","Vega","Atlas","Nova"}[i],
                    Style=new[]{"Balanced","Adaptive","Conservative","Aggressive"}[i]}).ToArray();
                g=Holdem.Create(seats,q.difficulty);g.Deal(Holdem.Shuffle(rng));db.Save(g,true);
            }
            else if(q.command!="view")
            {
                if(g==null || g.Id!=q.id || g.Revision!=q.revision || g.Actor!=q.actor)throw new InvalidOperationException("Turn has changed.");
                if(q.command=="next")g.Deal(Holdem.Shuffle(rng));
                else if(q.command=="ai" && g.Actor>=0 && !g.Seats[g.Actor].ControlledByHuman())
                {
                    var observation=Observation.ForActor(g);
                    db.RecallOpponents(g,observation);
                    var c=HoldemPolicy.Choose(observation,HoldemPolicy.Load(db.DirectoryPath),rng);
                    g.Act(g.Actor,g.Revision,c.Move,c.Target);
                }
                else if((q.command=="act" || q.command=="leave") && g.Actor>=0 && g.Seats[g.Actor].ControlledByHuman())
                {
                    if(g.SharedDevice && (String.IsNullOrEmpty(q.readyToken) || !File.Exists(gate) ||
                        File.ReadAllText(gate)!=g.Id+"/"+g.Revision+"/"+g.Actor+"/"+q.readyToken))
                        throw new InvalidOperationException("Confirm readiness before acting.");
                    if(q.command=="leave")g.LeaveSeat(g.Actor,g.Revision);
                    else g.Act(g.Actor,g.Revision,(Move)Enum.Parse(typeof(Move),q.move),q.target);
                }
                else if(q.command!="ready" || g.Actor<0 || !g.Seats[g.Actor].ControlledByHuman())throw new ArgumentException("Invalid command.");
                if(q.command=="ready" && g.SharedDevice){
                    issued=Guid.NewGuid().ToString("N");
                    File.WriteAllText(gate,g.Id+"/"+g.Revision+"/"+g.Actor+"/"+issued);
                }
                if(q.command!="ready"){db.Save(g,false,delegate{db.RememberHand(g);});if(File.Exists(gate))File.Delete(gate);}
            }
            if(g==null)return new {active=false};
            bool human=g.Actor>=0 && g.Seats[g.Actor].ControlledByHuman();
            bool curtain=g.SharedDevice && human && q.command!="ready";
            int viewer=g.SharedDevice?(human && !curtain?g.Actor:-1):0;
            var opt=g.Options();
            return new {active=true,g.Id,g.Number,g.Revision,g.Actor,g.Dealer,stage=g.Stage.ToString(),pot=g.Pot(),board=g.Board,
                curtain,human,readyToken=issued,canDeal=g.Stage==Street.Complete && g.Seats.Count(s=>s.Stack>0)>=2,
                seats=g.Seats.Select((s,i)=>new {s.Name,s.Stack,s.Round,s.Folded,s.InHand,s.Award,human=s.ControlledByHuman(),pocket=curtain?new int[0]:g.VisibleCards(i,viewer)}).ToArray(),
                moves=human && !curtain?opt.Actions.Select(a=>a.ToString()).ToArray():new string[0],opt.ToCall,opt.MinTo,opt.MaxTo,status=g.Log.LastOrDefault()};
        }
        static int Main(string[] args)
        {
            Console.OutputEncoding=new UTF8Encoding(false);
            try
            {
                if(args.Length!=1 || args[0].Length>8192)throw new ArgumentException("Expected one encoded command.");
                var q=HoldemStore.Json.Deserialize<TableCommand>(Encoding.UTF8.GetString(Convert.FromBase64String(args[0])));
                string dir=Environment.GetEnvironmentVariable("TELLBOOK_DATA_DIR");
                if(String.IsNullOrWhiteSpace(dir))dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tellbook","Unreal");
                // Serialize local clients so checking the revision and committing form one command.
                Directory.CreateDirectory(dir);
                using(var lease=new FileStream(Path.Combine(dir,"table.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
                using(var db=new HoldemStore(dir))Console.WriteLine(HoldemStore.Json.Serialize(new {ok=true,view=Execute(q,db)}));
                return 0;
            }
            catch(Exception e){Console.WriteLine(HoldemStore.Json.Serialize(new {ok=false,error=e.Message}));return 1;}
        }
    }
}
