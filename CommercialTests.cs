using System;
using System.IO;
using System.Linq;

namespace Tellbook
{
    internal static class CommercialTests
    {
        static void Require(bool ok,string message) {if(!ok) throw new Exception(message);}
        public static void Run(Memory memory)
        {
            string directory=Path.Combine(Path.GetTempPath(),"Tellbook-Contributions-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var cloud=new Community(directory);
                var match=new Match(memory,new Random(705));
                while(!match.Ended) {if(match.AiTurn) match.Computer();else match.Human(1);}
                cloud.Observe(match);
                Require(Directory.GetFiles(directory).Length==0,"Sharing wrote data before consent.");
                cloud.Consent(true);
                for(int i=0;i<64;i++) cloud.Observe(match);
                var state=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Preferences>(
                    File.ReadAllText(Path.Combine(directory,"community-v1.json")));
                Require(state.Queue.Count==1 && state.Queue[0].counts.Sum()>=64 && state.Queue[0].counts.Sum()<=128 &&
                    state.Counts.All(x=>x==0),"Contribution aggregation.");
                Require(new Community(directory).Pending==1,"Queue restart.");
                cloud.Consent(false);
                Require(!new Community(directory).Enabled && new Community(directory).Pending==0,"Opt-out did not discard queue.");
                Require(CoachPass.Review(match).Contains("net_points") && CoachPass.Review(match).Split('\n').Length>=3,"Missing coaching decision.");
                Require(!new CommunityPolicy{revision=1,probabilities=new double[]{2}}.Valid(),"Invalid model accepted.");
                var fresh=new Memory(); fresh.Base.Train(100);
                fresh.CommunityRevision=1;fresh.CommunityOpening=Enumerable.Repeat(.25,12).ToArray();
                Require(Math.Abs(Learner.MoveProbability(fresh,fresh.Prior(),0,0,0,"")-.25)<1e-8,"Published model did not reach play.");
                Console.WriteLine("Passed contribution consent, aggregation, durable queue, withdrawal, review export and model activation.");
            }
            finally
            {
                foreach(string name in new[]{"community-v1.json","community-v1.json.tmp"}) File.Delete(Path.Combine(directory,name));
                Directory.Delete(directory);
            }
        }
    }
}
