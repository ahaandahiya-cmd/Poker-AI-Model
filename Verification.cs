using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Tellbook
{
    static class Verification
    {
        static void Require(bool yes,string reason) { if(!yes) throw new Exception(reason); }
        static double Tree(Blueprint bp,int a,int b,string h,int pureSeat,int mask)
        {
            if(Kuhn.Index(h)<0) return Kuhn.Payoff(h,a,b);
            int seat=h.Length%2, rank=seat==0?a:b;
            double p=bp.Probability(rank,h);
            if(pureSeat==seat)
            {
                int decision=2*rank+(Kuhn.FacingBet(h)?1:0);
                p=(mask>>decision)&1;
            }
            return (1-p)*Tree(bp,a,b,h+"p",pureSeat,mask)+p*Tree(bp,a,b,h+"b",pureSeat,mask);
        }
        static double Expected(Blueprint bp,int seat,int mask)
        {
            double total=0;
            for(int a=0;a<3;a++) for(int b=0;b<3;b++) if(a!=b) total+=Tree(bp,a,b,"",seat,mask);
            return total/6;
        }
        static void Baseline(Blueprint bp)
        {
            double low=1,high=-1;
            for(int mask=0;mask<64;mask++) { high=Math.Max(high,Expected(bp,0,mask)); low=Math.Min(low,Expected(bp,1,mask)); }
            double value=Expected(bp,-1,0), gap=(high-low)/2;
            double jack=bp.Probability(0,""), king=bp.Probability(2,"");
            Console.WriteLine("CFR: value {0:F5}, exploitability {1:F5}, opening J/K {2:P2}/{3:P2}, ratio {4:F3}.",value,gap,jack,king,jack/king);
            Require(Math.Abs(value+1.0/18)<.005 && gap<.015,"CFR baseline outside tolerance.");
            Require(jack>.03 && Math.Abs(jack/king-1.0/3)<.05,"Bluff ratio outside tolerance.");
            Require(Kuhn.Payoff("pbp",2,0)==-1 && Kuhn.Payoff("bp",0,2)==1 &&
                Kuhn.Payoff("bb",0,1)==-2 && Kuhn.Payoff("pbb",2,0)==2 && Kuhn.Payoff("pp",1,0)==1,"Settlement.");
        }
        static double TrialValue(Match game,int type,int ai,int human,int seat,string h,bool adaptive)
        {
            if(Kuhn.Index(h)<0) return seat==0?Kuhn.Payoff(h,ai,human):-Kuhn.Payoff(h,human,ai);
            double p;
            if(h.Length%2!=seat) p=Learner.Opponent(game.Model.Base,type,human,h);
            else if(adaptive) p=Learner.MoveProbability(game.Model,game.Weights,game.Log.Count,ai,seat,h);
            else p=game.Model.Base.Probability(ai,h);
            return (1-p)*TrialValue(game,type,ai,human,seat,h+"p",adaptive)+p*TrialValue(game,type,ai,human,seat,h+"b",adaptive);
        }
        static double[] Adapt(Memory m,int type)
        {
            Random rng=new Random(55);
            Match match=new Match(m,rng);
            int showdowns=0;
            for(int hand=0;hand<Match.Length;hand++)
            {
                while(!match.Ended)
                {
                    if(match.AiTurn) match.Computer();
                    else match.Human(rng.NextDouble()<Learner.Opponent(m.Base,type,match.HumanCard,match.History)?1:0);
                }
                Require(match.HumanCard!=match.AiCard && match.Log.Count==hand+1,"Invalid deal or double count.");
                if(Kuhn.Showdown(match.History)) showdowns++;
                match.Deal();
            }
            Require(showdowns>0 && match.Ended && m.Hands==20,"Twenty-hand lifecycle.");
            double bluff=Learner.MoveProbability(m,match.Weights,20,0,0,"");
            double gain=0;
            for(int seat=0;seat<2;seat++)
                for(int a=0;a<3;a++) for(int b=0;b<3;b++) if(a!=b)
                    gain+=(TrialValue(match,type,a,b,seat,"",true)-TrialValue(match,type,a,b,seat,"",false))/12;
            Console.WriteLine("Adaptive gain vs fixed blueprint: {0:F4} expected points per hand vs {1}.",gain,Learner.Types[type]);
            Require(gain>.01,"Adaptive decisions did not increase expected score against the scripted player.");
            Console.WriteLine("After 20 hands vs {0}: opening Jack bet {1:P1}; read {2}.",Learner.Types[type],bluff,Learner.Types[match.ReadType]);
            return new double[]{bluff,match.Weights[type]};
        }
        static Button ButtonNamed(TableWindow f,string prefix)
        {
            foreach(Control c in f.Controls)
                if(c is Button && c.Visible && c.Text.StartsWith(prefix,StringComparison.Ordinal)) return (Button)c;
            throw new Exception("Missing button "+prefix);
        }
        static void Shot(Form f,string dir,string file)
        {
            if(String.IsNullOrEmpty(dir)) return;
            using(Bitmap image=new Bitmap(f.Width,f.Height)) { f.DrawToBitmap(image,new Rectangle(Point.Empty,f.Size)); image.Save(Path.Combine(dir,file)); }
        }
        static void Interface(Store store,Memory m)
        {
            string shots=Environment.GetEnvironmentVariable("TELLBOOK_TEST_SCREENSHOTS");
            using(TableWindow f=new TableWindow(store,m,new Random(12)))
            {
                f.Show(); Application.DoEvents();
                Shot(f,shots,"table.png"); ButtonNamed(f,"Model lab").PerformClick(); ButtonNamed(f,"After a check").PerformClick();
                Shot(f,shots,"model.png"); ButtonNamed(f,"Play table").PerformClick();
                for(int hand=0;hand<20;hand++)
                {
                    Stopwatch deadline=Stopwatch.StartNew();
                    while(!f.Game.Ended)
                    {
                        if(f.Game.AiTurn) { Thread.Sleep(12); Application.DoEvents(); }
                        else ButtonNamed(f,Kuhn.FacingBet(f.Game.History)?"Call":"Bet").PerformClick();
                        Require(deadline.ElapsedMilliseconds<7000,"UI turn timeout.");
                    }
                    if(hand<19) ButtonNamed(f,"Next hand").PerformClick();
                }
                Require(f.Game.Log.Count==20 && store.Load().Hands==20,"App did not save completed hands.");
                ButtonNamed(f,"Play again").PerformClick();
                Require(f.Game.Log.Count==0 && f.Game.Model.Hands==20,"New match memory.");
                RoomTests.LocalView(f); f.Close();
            }
        }
        [STAThread] static int Main()
        {
            string dir=Path.Combine(Path.GetTempPath(),"Tellbook-QA-"+Guid.NewGuid().ToString("N"));
            try
            {
                Store s=new Store(dir); Memory m=s.Load(); Baseline(m.Base);
                double[] cautious=Adapt(s.Load(),1), calls=Adapt(s.Load(),2);
                Require(cautious[0]>calls[0]+.15,"Bluff rate did not adapt to contrasting opponents.");
                Memory population=s.Load(); Adapt(population,2); s.Save(population);
                Memory reloaded=s.Load();
                Require(reloaded.Hands==20 && reloaded.Base.Iterations==5480 && reloaded.Prior()[2]>m.Prior()[2],"Persisted model did not learn.");
                Require(new Match(reloaded,new Random(1)).Weights[2]==reloaded.Prior()[2],"Population prior missing.");
                s.Save(m);
                File.WriteAllText(Path.Combine(dir,"model-v1.xml"),"damaged");
                Require(s.Load().Hands==20,"Backup recovery.");
                s.Save(m);
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                Interface(s,m); RoomTests.Run(m); CommercialTests.Run(m);
                Console.WriteLine("Passed rules, CFR, adaptation, persistence, backup recovery and 20 hands through desktop controls.");
                return 0;
            }
            catch(Exception e) { Console.Error.WriteLine(e); return 1; }
            finally
            {
                foreach(string name in new string[]{"model-v1.xml","model-v1.xml.bak","model-v1.xml.tmp"})
                    File.Delete(Path.Combine(dir,name));
                if(Directory.Exists(dir)) Directory.Delete(dir);
            }
        }
    }
}
