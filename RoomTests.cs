using System;
using System.Linq;
using System.Windows.Forms;

namespace Tellbook
{
    static class RoomTests
    {
        static void Check(bool ok,string what) { if(!ok) throw new Exception(what); }
        static void Tree(int[] cards,string h)
        {
            if(!GroupHand.Done(cards.Length,h))
            {
                Tree(cards,h+GroupHand.Token(h,0)); Tree(cards,h+GroupHand.Token(h,1)); return;
            }
            double[] net=GroupHand.Pay(cards,h);
            Check(net.Sum()==0 && net.Count(x=>x>0)==1,"Room pot accounting.");
            for(int i=0;i<h.Length;i++) if(h[i]=='f') Check(net[i%cards.Length]<0,"Fold won the hand.");
        }
        static Button Find(Control p,string name)
        {
            foreach(Control c in p.Controls)
            {
                if(c.Visible && c is Button && c.Text==name) return (Button)c;
                if(c.Visible && c.HasChildren) {var b=Find(c,name); if(b!=null) return b;}
            }
            return null;
        }
        static void Click(Control p,string name) {var b=Find(p,name); Check(b!=null,"Missing "+name); b.PerformClick();}
        internal static void LocalView(TableWindow f)
        {
            Click(f,"Multiplayer"); Click(f,"Pass and play");
            Check(Find(f,"Check")==null,"Private hand exposed at handoff.");
            Click(f,"Reveal my card"); Click(f,"Check");
            Check(Find(f,"Check")==null && Find(f,"Reveal my card")!=null,"Second player's private handoff.");
            Click(f,"Reveal my card"); Click(f,"Bet 1");
            Click(f,"Play table");
        }
        internal static void Run(Memory m)
        {
            Tree(new[]{0,2},""); Tree(new[]{3,0,2},"");
            Check(Setup.ChangePath(@"A;%TOOLS%;B",@"B",true)==@"A;%TOOLS%;B","PATH append duplicated or expanded entries.");
            Check(Setup.ChangePath(@"A;%TOOLS%;B",@"B",false)==@"A;%TOOLS%","PATH removal.");
            long initial=m.Group.Hands;
            foreach(bool ai in new[]{false,true})
            {
                int saved=0; var session=new RoomSession(new GroupHand(m,ai,new Random(14)),delegate {saved++;});
                bool local=Environment.GetEnvironmentVariable("TELLBOOK_TEST_TRANSPORT")=="inprocess";
                using(var server=local?null:new RoomServer(session.Request))
                {
                    Func<RoomRequest,RoomReply> exchange=req=>local?session.Request(req):RoomServer.Exchange("127.0.0.1",server.Port,req);
                    string token=RoomServer.Secret();
                    Func<string,RoomReply> request=cmd=>exchange(new RoomRequest{Code=session.Code,Token=token,Command=cmd});
                    Check(request("join").State.HumanSeat==1,"LAN join failed.");
                    Check(exchange(new RoomRequest{Code=session.Code,Token=RoomServer.Secret(),Command="join"}).Error!=null,"Seat stolen.");
                    for(int hand=0;hand<20;hand++)
                    {
                        while(!session.Game.Ended)
                        {
                            var state=request("state").State;
                            Check(state.Card!=session.Game.State(0,true).Card && state.Revealed.All(r=>r<0),"Private card filtering.");
                            if(state.Actor==0) session.Act(0,hand%2);
                            else if(state.Actor==1)
                            {
                                var move=new RoomRequest{Command="move",Code=session.Code,Token=token,Hand=state.Number,History=state.History,Choice=(hand/2)%2};
                                var first=exchange(move).State;
                                var retry=exchange(move).State;
                                Check(first.History==retry.History && first.History!=state.History,"LAN action replay.");
                            }
                            else session.Advance();
                        }
                        Check(request("state").State.Scores.Sum()==0,"Room score drift.");
                        if(hand<19) { Check(session.Game.Next(),"Next hand failed."); session.Advance(); }
                    }
                    Check(request("state").State.Finished && saved==(ai?20:0),"Room match did not finish.");
                }
            }
            Check(m.Group.Hands==initial+20,"Multiplayer observations missing.");
            long before=m.Group.Deals; m.Practice(); Check(m.Group.Deals>before,"Background group self-play.");
            Console.WriteLine("Passed two full room matches, private seat and handoff checks, duplicate moves, pot conservation and three-seat learning.");
        }
    }
}
