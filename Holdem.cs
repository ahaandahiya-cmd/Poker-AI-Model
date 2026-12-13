using System;
using System.Collections.Generic;
using System.Linq;

namespace Tellbook
{
    public enum Move { Fold, Check, Call, Bet, Raise, AllIn }
    public enum Street { Preflop, Flop, Turn, River, Complete }
    public sealed class Seat
    {
        public string Name, Style;
        public bool Human, Folded, InHand, Substitute;
        public bool ControlledByHuman() {return Human && !Substitute;}
        public int Stack = 1000, Start, Paid, Round, Award, LastActedAt = -1;
        public int[] Pocket = new int[0];
    }
    public sealed class Legal
    {
        public int ToCall, MinTo, MaxTo;
        public bool MayRaise;
        public Move[] Actions;
    }
    public sealed class HandAction
    {
        public Street Street;
        public int Actor, PotBefore, Paid, ToCall, MinTo, MaxTo;
        public int[] Board;
        public Move Choice;
        public Move[] Available;
    }
    // Card IDs are suit * 13 + rank, with deuce at rank zero.
    internal static class Cards
    {
        public static string Label(int c) { return "23456789TJQKA"[c%13].ToString()+"♣♦♥♠"[c/13]; }
        static int Straight(int mask)
        {
            for(int top=12; top>=4; top--) if(((mask>>(top-4)) & 31)==31) return top+2;
            return (mask & 4111)==4111 ? 5 : 0;
        }
        static int Score(int category, IEnumerable<int> ranks)
        {
            int n=0, result=category;
            foreach(int rank in ranks.Take(5)) {result=result*15+rank; n++;}
            while(n++<5) result*=15;
            return result;
        }
        public static int Rank(IEnumerable<int> cards)
        {
            int[] counts=new int[15], suits=new int[4], masks=new int[4];
            int mask=0;
            foreach(int c in cards)
            {
                int bit=1<<(c%13); counts[2+c%13]++; suits[c/13]++;
                masks[c/13]|=bit; mask|=bit;
            }
            int flush=Array.FindIndex(suits,s=>s>=5);
            if(flush>=0 && Straight(masks[flush])>0) return Score(8,new[]{Straight(masks[flush])});
            var ranks=Enumerable.Range(2,13).Reverse().Where(r=>counts[r]>0).ToArray();
            int quad=ranks.FirstOrDefault(r=>counts[r]==4);
            if(quad>0) return Score(7,new[]{quad,ranks.First(r=>r!=quad)});
            int trips=ranks.FirstOrDefault(r=>counts[r]>=3);
            int pair=ranks.FirstOrDefault(r=>counts[r]>=2 && r!=trips);
            if(trips>0 && pair>0) return Score(6,new[]{trips,pair});
            if(flush>=0) return Score(5,ranks.Where(r=>(masks[flush] & (1<<(r-2)))!=0));
            int run=Straight(mask);
            if(run>0) return Score(4,new[]{run});
            if(trips>0) return Score(3,new[]{trips}.Concat(ranks.Where(r=>r!=trips).Take(2)));
            int[] pairs=ranks.Where(r=>counts[r]>=2).Take(2).ToArray();
            if(pairs.Length==2) return Score(2,pairs.Concat(ranks.Except(pairs).Take(1)));
            if(pairs.Length==1) return Score(1,pairs.Concat(ranks.Except(pairs).Take(3)));
            return Score(0,ranks);
        }
    }
    public sealed class Holdem
    {
        public const int Blind=20;
        public string Id, Difficulty="Standard";
        public Seat[] Seats;
        public int Dealer=-1, BigBlindSeat=-1, Actor=-1, Number, Revision, Price, Increment, Cursor;
        public int[] Deck;
        public List<int> Board=new List<int>();
        public List<string> Log=new List<string>();
        public List<HandAction> Decisions=new List<HandAction>();
        public Street Stage=Street.Complete;
        public bool Showdown;
        public bool SharedDevice;
        public int LastPot;
        public int Pot() {return Stage==Street.Complete?LastPot:Seats.Sum(s=>s.Paid);}
        public static Holdem Create(Seat[] seats,string difficulty)
        {
            if(seats==null || (seats.Length!=2 && seats.Length!=4)) throw new ArgumentException("Choose two or four seats.");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var s in seats)
            {
                if(s==null || String.IsNullOrWhiteSpace(s.Name) || s.Name.Any(Char.IsControl) || s.Name.Trim().Length>26 || !names.Add(s.Name.Trim())) throw new ArgumentException("Enter a distinct name of up to 26 characters for each seat.");
                s.Name=s.Name.Trim(); s.Stack=1000;
            }
            return new Holdem{Id=Guid.NewGuid().ToString("N"),Seats=seats,Difficulty=difficulty,SharedDevice=seats.Count(s=>s.Human)>1};
        }
        int Next(int after,Func<Seat,bool> predicate)
        {
            for(int d=1;d<=Seats.Length;d++) {int i=(after+d)%Seats.Length;if(predicate(Seats[i]))return i;}
            return -1;
        }
        static bool Live(Seat s) {return s.InHand && !s.Folded;}
        static bool CanAct(Seat s) {return Live(s) && s.Stack>0;}
        public static int[] Shuffle(Random rng)
        {
            var deck=Enumerable.Range(0,52).ToArray();
            for(int i=51;i>0;i--) {int j=rng.Next(i+1), t=deck[i];deck[i]=deck[j];deck[j]=t;}
            return deck;
        }
        public void Deal(int[] deck)
        {
            if(Stage!=Street.Complete || Seats.Count(s=>s.Stack>0)<2) throw new InvalidOperationException("Start a fresh session to play again.");
            if(deck==null || !deck.OrderBy(c=>c).SequenceEqual(Enumerable.Range(0,52))) throw new ArgumentException("Invalid deck.");
            Deck=(int[])deck.Clone(); Cursor=0; Board.Clear(); Log.Clear(); Decisions.Clear();
            Number++;Revision++;LastPot=0;Showdown=false;Stage=Street.Preflop;Price=Increment=Blind;
            bool headsUpTransition=Seats.Count(s=>s.InHand)>2 && Seats.Count(s=>s.Stack>0)==2;
            for(int i=0;i<Seats.Length;i++)
            {
                Seat s=Seats[i];
                if(s.Substitute)
                {
                    string name="Reserve "+(i+1);
                    while(Seats.Any(other=>String.Equals(other.Name,name,StringComparison.OrdinalIgnoreCase)))name+=" AI";
                    s.Name=name;s.Human=false;s.Substitute=false;
                }
                s.Start=s.Stack;s.InHand=s.Stack>0;s.Folded=false;s.Paid=s.Round=s.Award=0;
                s.LastActedAt=-1;s.Pocket=new int[s.InHand?2:0];
            }
            Dealer=headsUpTransition?Next(Next(BigBlindSeat,s=>s.InHand),s=>s.InHand):Next(Dealer,s=>s.InHand);
            int count=Seats.Count(s=>s.InHand), small=count==2?Dealer:Next(Dealer,s=>s.InHand);
            int big=Next(small,s=>s.InHand), at=Dealer;BigBlindSeat=big;
            for(int r=0;r<2;r++) for(int n=0;n<count;n++) {at=Next(at,s=>s.InHand);Seats[at].Pocket[r]=Deck[Cursor++];}
            Post(small,Blind/2,"small blind");Post(big,Blind,"big blind");
            Advance(big);
        }
        void Post(int i,int amount,string blind)
        {
            int paid=Math.Min(amount,Seats[i].Stack); Pay(Seats[i],paid);
            Log.Add(Seats[i].Name+" posts "+blind+" "+paid+".");
        }
        static void Pay(Seat s,int amount) {s.Stack-=amount;s.Round+=amount;s.Paid+=amount;}
        public void LeaveSeat(int index,int revision)
        {
            if(index<1 || index!=Actor || revision!=Revision || Stage==Street.Complete || !Seats[index].ControlledByHuman())
                throw new InvalidOperationException("Only the active guest can leave this seat.");
            Seats[index].Substitute=true;Revision++;
            Log.Add(Seats[index].Name+" leaves. AI will finish the hand.");
        }
        public Legal Options()
        {
            if(Stage==Street.Complete || Actor<0) return new Legal{Actions=new Move[0]};
            Seat s=Seats[Actor];
            int max=s.Stack+s.Round, due=Math.Max(0,Price-s.Round);
            bool opponent=Seats.Where((other,i)=>i!=Actor).Any(CanAct);
            bool open=s.LastActedAt<0 || Price-s.LastActedAt>=Increment;
            bool raise=opponent && open && max>Price;
            var moves=new List<Move>{Move.Fold,due==0?Move.Check:Move.Call};
            int minimum=Price+Increment;
            if(raise && max>=minimum) moves.Add(Price==0?Move.Bet:Move.Raise);
            if(raise || s.Stack<=due) moves.Add(Move.AllIn);
            return new Legal{ToCall=Math.Min(s.Stack,due),MinTo=minimum,MaxTo=max,MayRaise=raise,Actions=moves.ToArray()};
        }
        public void Act(int actor,int revision,Move move,int target)
        {
            if(actor!=Actor || revision!=Revision || Stage==Street.Complete) throw new InvalidOperationException("This turn has ended.");
            var opt=Options();if(!opt.Actions.Contains(move)) throw new InvalidOperationException("Illegal action.");
            Seat s=Seats[actor];
            if((move==Move.Bet || move==Move.Raise) && (target<opt.MinTo || target>opt.MaxTo)) throw new ArgumentOutOfRangeException("target");
            int pay=move==Move.AllIn?s.Stack:move==Move.Call?opt.ToCall:move==Move.Bet || move==Move.Raise?target-s.Round:0;
            Decisions.Add(new HandAction{Street=Stage,Actor=actor,PotBefore=Pot(),Paid=pay,ToCall=opt.ToCall,MinTo=opt.MinTo,MaxTo=opt.MaxTo,
                Board=Board.ToArray(),Choice=move,Available=opt.Actions});
            if(move==Move.Fold) s.Folded=true;
            Pay(s,pay);
            if(s.Round>Price) {int increase=s.Round-Price;if(increase>=Increment) Increment=increase;Price=s.Round;}
            s.LastActedAt=Price;
            Log.Add(s.Name+" · "+move+(pay>0?" "+pay+" pts":""));
            Revision++;Advance(actor);
        }
        void Advance(int previous)
        {
            while(true)
            {
                if(Seats.Count(Live)==1) {Finish(false);return;}
                int capable=Seats.Count(CanAct);
                // A lone player can match an actual wager, never a phantom short blind.
                if(capable==1)
                {
                    int lone=Array.FindIndex(Seats,CanAct);
                    Price=Math.Min(Price,Seats.Where((s,i)=>i!=lone && Live(s)).Max(s=>s.Round));
                }
                Actor=Next(previous,s=>CanAct(s) && (s.Round<Price || (capable>1 && s.LastActedAt<0)));
                if(Actor>=0)return;
                if(Stage==Street.River) {Finish(true);return;}
                Stage++;Cursor++;int n=Stage==Street.Flop?3:1;
                for(int i=0;i<n;i++) Board.Add(Deck[Cursor++]);
                Log.Add(Stage+" · "+String.Join(" ",Board.Select(Cards.Label)));
                Price=0;Increment=Blind;previous=Dealer;
                foreach(var s in Seats) {s.Round=0;s.LastActedAt=-1;}
            }
        }
        internal void Finish(bool showdown)
        {
            LastPot=Seats.Sum(s=>s.Paid);Showdown=showdown;
            var score=Seats.Select(s=>showdown && Live(s)?Cards.Rank(s.Pocket.Concat(Board)):0).ToArray();
            int bottom=0;
            foreach(int top in Seats.Select(s=>s.Paid).Where(x=>x>0).Distinct().OrderBy(x=>x))
            {
                var contributors=Enumerable.Range(0,Seats.Length).Where(i=>Seats[i].Paid>=top).ToArray();
                int amount=(top-bottom)*contributors.Length;bottom=top;
                var eligible=contributors.Where(i=>Live(Seats[i])).ToArray();
                if(contributors.Length==1) {Seats[contributors[0]].Stack+=amount;LastPot-=amount;Log.Add("Uncalled "+amount+" returned to "+Seats[contributors[0]].Name+".");continue;}
                if(eligible.Length==0) throw new InvalidOperationException("Pot has no eligible seat.");
                int best=eligible.Max(i=>score[i]);
                var winners=eligible.Where(i=>score[i]==best).OrderBy(i=>(i-Dealer-1+Seats.Length)%Seats.Length).ToArray();
                for(int w=0;w<winners.Length;w++)
                {
                    int share=amount/winners.Length+(w<amount%winners.Length?1:0);
                    Seats[winners[w]].Award+=share;Seats[winners[w]].Stack+=share;
                }
            }
            if(showdown)foreach(var s in Seats.Where(Live))Log.Add(s.Name+" shows "+String.Join(" ",s.Pocket.Select(Cards.Label))+".");
            foreach(var s in Seats.Where(s=>s.Award>0))Log.Add(s.Name+" wins "+s.Award+" pts.");
            Actor=-1; Stage=Street.Complete;
        }
        public int[] VisibleCards(int seat,int viewer)
        {
            Seat s=Seats[seat];
            if(!Live(s) || (seat!=viewer && !Showdown))return new int[0];
            return (int[])s.Pocket.Clone();
        }
    }
}
