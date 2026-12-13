using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Tellbook
{
    internal sealed class Observation
    {
        public int[] Pocket, Board;
        public int Opponents, Pot, Pressure, Choices;
        public string Style, Difficulty;
        public Legal Legal;
        public static Observation ForActor(Holdem g)
        {
            int seat=g.Actor;
            var other=g.Decisions.Where(a=>a.Actor!=seat).ToArray();
            return new Observation{Pocket=g.VisibleCards(seat,seat),Board=g.Board.ToArray(),Legal=g.Options(),
                Opponents=g.Seats.Count(s=>s.InHand && !s.Folded)-1,Pot=g.Pot(),
                Style=g.Seats[seat].Style,Difficulty=g.Difficulty,Choices=other.Length,
                Pressure=other.Count(a=>a.Choice==Move.Raise || a.Choice==Move.Bet || (a.Choice==Move.AllIn && a.Paid>a.ToCall))};
        }
    }
    internal sealed class Choice
    {
        public Move Move;
        public int Target;
        public Choice(Move move,int target=0) {Move=move;Target=target;}
    }
    public sealed class HoldemModel
    {
        public int Version=1;
        public double Bias;
        public bool Valid() {return Version==1 && Math.Abs(Bias)<=0.16;}
    }
    internal static class HoldemPolicy
    {
        public static HoldemModel Load(string directory)
        {
            string path=Path.Combine(directory,"holdem-policy.json");
            try
            {
                if(File.Exists(path))
                {
                    var model=HoldemStore.Json.Deserialize<HoldemModel>(File.ReadAllText(path));
                    if(model!=null && model.Valid())return model;
                }
            } catch(IOException) {} catch(ArgumentException) {} catch(InvalidOperationException) {}
            return new HoldemModel();
        }
        static double Equity(Observation v,Random rng,int samples)
        {
            var known=new HashSet<int>(v.Pocket.Concat(v.Board));
            int[] unseen=Enumerable.Range(0,52).Where(c=>!known.Contains(c)).ToArray();
            int need=5-v.Board.Length+2*v.Opponents;
            double total=0;
            for(int t=0;t<samples;t++)
            {
                for(int i=0;i<need;i++){int j=rng.Next(i,unseen.Length),a=unseen[i];unseen[i]=unseen[j];unseen[j]=a;}
                int k=5-v.Board.Length;
                int[] board=v.Board.Concat(unseen.Take(k)).ToArray();
                int mine=Cards.Rank(board.Concat(v.Pocket)), tied=1;
                for(int n=0;n<v.Opponents;n++)
                {
                    int them=Cards.Rank(board.Concat(new[]{unseen[k++],unseen[k++]}));
                    if(them>mine){tied=0;break;}if(them==mine)tied++;
                }
                if(tied>0)total+=1.0/tied;
            }
            return total/samples;
        }
        public static Choice Choose(Observation v,HoldemModel model,Random rng,int samples=0)
        {
            if(samples==0)samples=v.Difficulty=="Deep"?96:v.Difficulty=="Quick"?12:40;
            var o=v.Legal;double eq=Equity(v,rng,samples);
            double bias=model.Bias;
            if(v.Style=="Conservative")bias-=0.09;
            if(v.Style=="Aggressive")bias+=0.12;
            if(v.Style=="Adaptive" && v.Choices>0)bias+=0.12*((double)v.Pressure/v.Choices-0.35);
            bool bluff=rng.NextDouble()<Math.Max(.01,.06+bias*.35);
            Move raise=o.Actions.Contains(Move.Bet)?Move.Bet:Move.Raise;
            if(o.Actions.Contains(raise) && (eq+bias>.63 || bluff))
            {
                int target=Math.Max(o.MinTo,(o.MinTo-Holdem.Blind)+Math.Max(Holdem.Blind,v.Pot/2));
                return new Choice(raise,Math.Min(o.MaxTo,target));
            }
            if(o.Actions.Contains(Move.Check))return new Choice(Move.Check);
            double odds=(double)o.ToCall/(v.Pot+o.ToCall);
            return new Choice(eq+bias+.04>=odds?Move.Call:Move.Fold);
        }
    }
    // Independent CLI. Search on training deals, then gate on disjoint paired deals.
    internal static class HoldemTraining
    {
        static double[] Pairs(double candidate,double baseline,int seed,int pairs,int players=2)
        {
            var results=new double[pairs];var decks=new Random(seed);
            for(int n=0;n<pairs;n++)
            {
                int[] deck=Holdem.Shuffle(decks);int policySeed=decks.Next();
                for(int position=0;position<players;position++)
                {
                    var seats=Enumerable.Range(0,players).Select(i=>new Seat{Name="Seat "+i,Style="Balanced"}).ToArray();
                    var g=Holdem.Create(seats,"Quick");g.Deal(deck);
                    var streams=Enumerable.Range(0,players).Select(i=>new Random(i==0?policySeed:i==1?~policySeed:unchecked(policySeed+731*i))).ToArray();
                    while(g.Stage!=Street.Complete)
                    {
                        int i=g.Actor;
                        var choice=HoldemPolicy.Choose(Observation.ForActor(g),new HoldemModel{Bias=i==position?candidate:baseline},streams[i]);
                        g.Act(i,g.Revision,choice.Move,choice.Target);
                    }
                    results[n]+=(g.Seats[position].Stack-1000)/(double)players;
                }
            }
            return results;
        }
        static bool Pass(double[] samples)
        {
            double mean=samples.Average(), sd=Math.Sqrt(samples.Sum(x=>(x-mean)*(x-mean))/(samples.Length-1));
            return mean>1.96*sd/Math.Sqrt(samples.Length) && mean>0;
        }
        static int Main(string[] args)
        {
            try
            {
                if(args.Length!=2 || (args[0]!="train" && args[0]!="evaluate" && args[0]!="promote")) {Console.WriteLine("Tellbook.Train train|evaluate|promote candidate.json");return 2;}
                string path=Path.GetFullPath(args[1]);
                string directory=Environment.GetEnvironmentVariable("TELLBOOK_DATA_DIR");
                if(String.IsNullOrWhiteSpace(directory))directory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Tellbook");
                string active=Path.Combine(directory,"holdem-policy.json");
                if(args[0]=="train")
                {
                    if(File.Exists(path) || String.Equals(path,active,StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Choose a new candidate filename outside the active policy path.");
                    var winner=new[]{-.12,-.06,0,.06,.12}.OrderByDescending(b=>Pairs(b,0,1791,32).Average()).First();
                    File.WriteAllText(path,HoldemStore.Json.Serialize(new HoldemModel{Bias=winner}));
                    Console.WriteLine("Candidate written. Evaluate separately before installing.");return 0;
                }
                var candidate=HoldemStore.Json.Deserialize<HoldemModel>(File.ReadAllText(path));
                if(candidate==null || !candidate.Valid())throw new InvalidDataException("Unknown policy format.");
                var baseline=HoldemPolicy.Load(directory);
                var results=Pairs(candidate.Bias,baseline.Bias,97641,256);
                Console.WriteLine("256 paired holdout deals, mean {0:F2} points/hand. Gate: {1}.",results.Average(),Pass(results)?"passed":"rejected");
                var four=Pairs(candidate.Bias,baseline.Bias,71359,160,4);
                Console.WriteLine("160 four-player holdout deals, rotated through each seat, mean {0:F2} points/hand. Gate: {1}.",four.Average(),Pass(four)?"passed":"rejected");
                if(!Pass(results) || !Pass(four))return 1;
                if(args[0]=="promote")
                {
                    Directory.CreateDirectory(directory);
                    string temp=active+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        File.WriteAllText(temp,HoldemStore.Json.Serialize(candidate));
                        if(File.Exists(active))File.Replace(temp,active,active+".bak");else File.Move(temp,active);
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                    Console.WriteLine("Policy installed. Restart Tellbook to load it.");
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e.Message);return 2;}
        }
    }
}
