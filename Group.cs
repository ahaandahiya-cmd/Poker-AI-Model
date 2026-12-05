using System;
using System.Collections.Generic;
using System.Xml.Serialization;

namespace Tellbook
{
    public sealed class GroupNode
    {
        public string Key;
        public double R0,R1,S0,S1;
        public double Policy { get { double a=Math.Max(0,R0), b=Math.Max(0,R1); return a+b==0?.5:b/(a+b); } }
        public double Average { get { return S0+S1==0?.5:S1/(S0+S1); } }
    }
    public sealed class GroupModel
    {
        public List<GroupNode> Nodes=new List<GroupNode>();
        public long Deals, Hands, Calls, Folds;
        [XmlIgnore] Dictionary<string,GroupNode> index;
        public GroupNode Node(int card,string h)
        {
            if(index==null) { index=new Dictionary<string,GroupNode>(); foreach(GroupNode n in Nodes) index[n.Key]=n; }
            string key=card.ToString()+h; GroupNode node;
            if(!index.TryGetValue(key,out node)) { node=new GroupNode { Key=key }; index.Add(key,node); Nodes.Add(node); }
            return node;
        }
        public void Train(int count)
        {
            Random rng=new Random(unchecked((int)(Deals*1009+917)));
            for(int i=0;i<count;i++) { Walk(GroupHand.Deal(3,rng),"",new double[]{1,1,1}); Deals++; }
        }
        double[] Walk(int[] cards,string h,double[] reach)
        {
            if(GroupHand.Done(3,h)) return GroupHand.Pay(cards,h);
            int seat=h.Length%3; GroupNode node=Node(cards[seat],h);
            double p=node.Policy, original=reach[seat];
            reach[seat]=original*(1-p); double[] a=Walk(cards,h+GroupHand.Token(h,0),reach);
            reach[seat]=original*p; double[] b=Walk(cards,h+GroupHand.Token(h,1),reach);
            reach[seat]=original;
            double diff=b[seat]-a[seat], other=reach[(seat+1)%3]*reach[(seat+2)%3];
            node.R0-=other*p*diff; node.R1+=other*(1-p)*diff;
            node.S0+=original*(1-p); node.S1+=original*p;
            for(int j=0;j<3;j++) a[j]+=p*(b[j]-a[j]);
            return a;
        }
    }
    public sealed class RoomState
    {
        public int Seats, HumanSeat, Actor, Number, Card=-1, Pot, Winner=-1;
        public int[] Scores, Revealed;
        public string History, Feed, Code, Address;
        public bool HasAI, Ended, Finished, Waiting;
    }
    public sealed class GroupHand
    {
        public readonly int Seats;
        public readonly bool HasAI;
        readonly Memory model;
        readonly Random rng;
        readonly int[] scores;
        int[] cards;
        int first, winner=-1, calls, folds;
        string h="";
        public int Number=1;
        public bool Ended { get { return Done(Seats,h); } }
        public int Actor { get { return (first+h.Length)%Seats; } }
        public GroupHand(Memory memory,bool ai,Random random)
        {
            model=memory; HasAI=ai; Seats=ai?3:2; rng=random; scores=new int[Seats]; cards=Deal(Seats,rng);
            if(ai && model.Group.Deals==0) model.Group.Train(400);
        }
        internal static int[] Deal(int seats,Random rng)
        {
            int[] deck=seats==2?new int[]{0,1,2}:new int[]{0,1,2,3};
            for(int i=0;i<seats;i++) { int j=rng.Next(i,deck.Length); int swap=deck[i]; deck[i]=deck[j]; deck[j]=swap; }
            Array.Resize(ref deck,seats); return deck;
        }
        internal static bool Done(int seats,string history)
        { int b=history.IndexOf('b'); return history.Length==(b<0?seats:b+seats); }
        internal static char Token(string history,int move)
        { return history.IndexOf('b')<0?(move==0?'x':'b'):(move==0?'f':'c'); }
        static int[] Contributions(int n,string h)
        {
            int[] paid=new int[n];
            for(int i=0;i<n;i++) paid[i]=1;
            for(int i=0;i<h.Length;i++) if(h[i]=='b' || h[i]=='c') paid[i%n]++;
            return paid;
        }
        internal static int Best(int[] cards,string h)
        {
            int n=cards.Length, best=-1; bool[] folded=new bool[n];
            for(int i=0;i<h.Length;i++) if(h[i]=='f') folded[i%n]=true;
            for(int i=0;i<n;i++) if(!folded[i] && (best<0 || cards[i]>cards[best])) best=i;
            return best;
        }
        internal static double[] Pay(int[] cards,string h)
        {
            int[] paid=Contributions(cards.Length,h); int pot=0; double[] net=new double[cards.Length];
            for(int i=0;i<paid.Length;i++) { pot+=paid[i]; net[i]=-paid[i]; }
            net[Best(cards,h)]+=pot; return net;
        }
        public bool Move(int seat,int choice)
        {
            if(Ended || seat!=Actor || choice<0 || choice>1) return false;
            char token=Token(h,choice);
            if(HasAI && seat!=2) { if(token=='f') folds++; if(token=='c') calls++; }
            h+=token;
            if(Ended)
            {
                double[] net=Pay(cards,h);
                winner=(Best(cards,h)+first)%Seats;
                for(int i=0;i<Seats;i++) scores[(first+i)%Seats]+=(int)net[i];
                if(HasAI) { model.Group.Hands++; model.Group.Calls+=CountHuman('c'); model.Group.Folds+=CountHuman('f'); }
            }
            return true;
        }
        int CountHuman(char action)
        {
            int count=0;
            for(int i=0;i<h.Length;i++) if((first+i)%Seats!=2 && h[i]==action) count++;
            return count;
        }
        public void Computer()
        {
            if(!HasAI || Ended || Actor!=2) return;
            int rank=cards[h.Length%Seats];
            double p=model.Group.Node(rank,h).Average;
            if(h.IndexOf('b')<0 && rank==0)
            {
                double foldRate=(3+folds+4.0*(model.Group.Folds+1)/(model.Group.Folds+model.Group.Calls+2))/(8+calls+folds);
                p=Math.Max(.01,Math.Min(.92,p+(foldRate-.45)*.8));
            }
            Move(2,rng.NextDouble()<p?1:0);
        }
        public bool Next()
        {
            if(!Ended || Number>=20) return false;
            first=(first+1)%Seats; Number++; h=""; winner=-1; cards=Deal(Seats,rng); return true;
        }
        public RoomState State(int seat,bool expose)
        {
            int remaining=Seats; foreach(char c in h) if(c=='f') remaining--;
            int[] shown=new int[Seats]; for(int i=0;i<Seats;i++) shown[i]=-1;
            if(Ended && remaining>1)
                for(int i=0;i<Seats;i++)
                {
                    bool folded=false; for(int k=i;k<h.Length;k+=Seats) if(h[k]=='f') folded=true;
                    if(!folded) shown[(i+first)%Seats]=cards[i];
                }
            int pot=0; foreach(int v in Contributions(Seats,h)) pot+=v;
            var events=new List<string>();
            for(int i=0;i<h.Length;i++) events.Add(Name((first+i)%Seats)+" "+(h[i]=='x'?"checked":h[i]=='b'?"bet":h[i]=='f'?"folded":"called"));
            return new RoomState {Seats=Seats,HasAI=HasAI,HumanSeat=seat,Actor=Actor,Number=Number,History=h,Pot=pot,
                Scores=(int[])scores.Clone(),Revealed=shown,Ended=Ended,Finished=Ended&&Number==20,Winner=winner,Feed=String.Join("   /   ",events),
                Card=expose && seat>=0 && seat<Seats?cards[(seat-first+Seats)%Seats]:-1};
        }
        public static string Name(int seat) { return seat==2?"Tellbook AI":"Player "+(seat+1); }
        public static string Rank(int r) { return new string[]{"Jack","Queen","King","Ace"}[r]; }
    }
}
