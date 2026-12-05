using System;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tellbook
{
    internal sealed partial class TableWindow
    {
        readonly Button roomTab=new Button();
        RoomsView rooms;
        internal bool HideOnClose;
        internal void ResumeTable() { Show(); WindowState=FormWindowState.Normal; Activate(); RefreshUI(); }
        void SetupRooms(Memory model)
        {
            rooms=new RoomsView(model,Save); Controls.Add(rooms); rooms.Visible=false;
            Setup(roomTab,"Multiplayer",delegate { laboratory=false; rooms.Visible=true; RefreshUI(); });
        }
    }
    internal sealed class RoomsView : Panel
    {
        readonly Memory memory;
        readonly Action save;
        readonly Random rng=new Random();
        readonly Timer poll=new Timer();
        readonly TableLayoutPanel panel=new TableLayoutPanel();
        readonly FlowLayoutPanel controls=new FlowLayoutPanel();
        readonly Label title,subtitle,score,card,activity,notice;
        readonly TextBox address=new TextBox(), code=new TextBox();
        readonly CheckBox ai=new CheckBox();
        RoomServer server;
        RoomSession session;
        RoomState remote;
        string host,invite,token,endpoint,mode="";
        int port,generation;
        bool revealed,busy;
        public RoomsView(Memory model,Action saveModel)
        {
            memory=model; save=saveModel; BackColor=Art.C(Art.Paper);
            panel.Dock=DockStyle.Fill; panel.Padding=new Padding(18,4,18,6); panel.ColumnCount=1; panel.RowCount=9;
            foreach(float pct in new float[]{12,8,9,17,9,10,10,16,9}) panel.RowStyles.Add(new RowStyle(SizeType.Percent,pct));
            panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100)); Controls.Add(panel);
            title=LabelAt(0,27,Art.Ink,true); subtitle=LabelAt(1,11,Art.Sub,false);
            score=LabelAt(2,13,Art.Green,true); card=LabelAt(3,24,Art.Ink,true); card.BackColor=Art.C(Art.White); card.Padding=new Padding(18,0,0,0);
            activity=LabelAt(4,11,Art.Sub,false);
            var fields=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false}; panel.Controls.Add(fields,0,5);
            fields.Controls.Add(FieldLabel("Host")); fields.Controls.Add(address); fields.Controls.Add(FieldLabel("Code")); fields.Controls.Add(code);
            foreach(TextBox box in new[]{address,code}) { box.Width=180; box.Font=new Font("Consolas",11); box.BackColor=Art.C(Art.White); box.ForeColor=Art.C(Art.Ink); box.BorderStyle=BorderStyle.FixedSingle; }
            ai.Text="Seat Tellbook AI as the third player"; ai.Checked=true; ai.ForeColor=Art.C(Art.Ink); ai.AutoSize=true; ai.Dock=DockStyle.Fill;
            panel.Controls.Add(ai,0,6); controls.Dock=DockStyle.Fill; controls.AutoScroll=true; panel.Controls.Add(controls,0,7);
            notice=LabelAt(8,10,Art.Sub,false);
            poll.Interval=750; poll.Tick+=delegate { if(mode=="guest" && !busy && Visible) Request("state",0); }; poll.Start();
            Lobby();
        }
        Label FieldLabel(string text) { return new Label{Text=text,AutoSize=true,ForeColor=Art.C(Art.Sub),Margin=new Padding(3,4,8,0)}; }
        Label LabelAt(int row,int size,string color,bool bold)
        {
            var label=new Label{Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Art.C(color),
                Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};
            panel.Controls.Add(label,0,row); return label;
        }
        void Buttons()
        { while(controls.Controls.Count>0) controls.Controls[0].Dispose(); }
        void Button(string label,Action action,bool primary=false)
        {
            var b=new Button{Text=label,AutoSize=true,Height=38,Padding=new Padding(10,3,10,3),FlatStyle=FlatStyle.Flat,
                BackColor=Art.C(primary?Art.Lime:Art.White),ForeColor=Art.C(primary?Art.Paper:Art.Ink),Cursor=Cursors.Hand,
                Font=new Font("Segoe UI",10,FontStyle.Bold)};
            b.FlatAppearance.BorderColor=Art.C(Art.Border); b.Click+=delegate { action(); }; controls.Controls.Add(b);
        }
        void CloseSession()
        {
            generation++; busy=false;
            if(server!=null) { server.Dispose(); server=null; }
            remote=null; session=null; mode=""; revealed=false; host=null;
        }
        public void NewRoom()
        {
            if(mode!="" && MessageBox.Show(this,"Leave this room and return to the lobby?","Multiplayer",MessageBoxButtons.YesNo)!=DialogResult.Yes) return;
            CloseSession(); Lobby();
        }
        void Lobby()
        {
            title.Text="Multiplayer lounge"; subtitle.Text="Play with a friend at one PC or host a private table on your local network.";
            score.Text="ROOM SETUP"; card.Text="Two players. One optional AI seat.";
            activity.Text="To join another PC, enter the host address and invitation code.";
            address.Parent.Visible=true; address.ReadOnly=code.ReadOnly=false; address.Text=code.Text=""; ai.Visible=true;
            notice.Text="Everyone antes one practice point. The opening seat rotates each hand.";
            Buttons(); Button("Pass and play",delegate { Start(false); },true); Button("Host on LAN",delegate{Start(true);}); Button("Join on LAN",Join);
        }
        void Start(bool network)
        {
            CloseSession(); session=new RoomSession(new GroupHand(memory,ai.Checked,rng),save); mode=network?"host":"local";
            if(network)
            {
                try
                {
                    var current=session;
                    server=new RoomServer(req=>(RoomReply)Invoke(new Func<RoomReply>(delegate {
                        if(current!=session || IsDisposed) return new RoomReply{Error="Room closed."};
                        var reply=current.Request(req); if(req.Command!="state") Render(); return reply;
                    })));
                    var ip=Dns.GetHostAddresses(Dns.GetHostName()).FirstOrDefault(a=>a.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
                    endpoint=(ip==null?"127.0.0.1":ip.ToString())+":"+server.Port;
                    address.Text=endpoint; code.Text=session.Code; address.ReadOnly=code.ReadOnly=true;
                }
                catch(Exception e) { CloseSession(); Lobby(); notice.Text=e.Message; return; }
            }
            Render();
        }
        void Join()
        {
            Uri uri;
            if(!Uri.TryCreate("tcp://"+address.Text.Trim(),UriKind.Absolute,out uri) || uri.Port<1 || uri.Port>65535 || code.Text.Trim().Length!=12)
            { notice.Text="Enter the host address with its port and the 12-character room code."; return; }
            host=uri.Host; port=uri.Port; invite=code.Text.Trim().ToUpperInvariant(); token=RoomServer.Secret(); mode="guest";
            Buttons(); notice.Text="Connecting…"; Request("join",0);
        }
        async void Request(string command,int choice)
        {
            if(busy || mode!="guest") return;
            busy=true; int version=generation; string target=host; int targetPort=port;
            var req=new RoomRequest{Code=invite,Token=token,Command=command,Choice=choice,Hand=remote==null?0:remote.Number,History=remote==null?"":remote.History};
            try
            {
                var reply=await Task.Run(()=>RoomServer.Exchange(target,targetPort,req));
                if(version!=generation || IsDisposed) return;
                if(reply.Error!=null) throw new InvalidOperationException(reply.Error);
                bool changed=remote==null || remote.Number!=reply.State.Number || remote.History!=reply.State.History;
                remote=reply.State; if(changed || command!="state") Render(); else notice.Text="Connected to "+target+":"+targetPort;
            }
            catch(Exception e)
            {
                if(version!=generation || IsDisposed) return;
                if(e is InvalidOperationException && remote==null) { CloseSession(); Lobby(); }
                else { Buttons(); Button("Leave room",NewRoom); mode="disconnected"; }
                notice.Text="Room connection: "+e.Message;
                if(mode=="disconnected") { Button("Reconnect",delegate {mode="guest"; Request("join",0);}); }
            }
            finally { if(generation==version) busy=false; }
        }
        void Act(int choice)
        {
            if(mode=="guest") { Request("move",choice); return; }
            int seat=mode=="host"?0:session.Game.Actor;
            if(mode=="local" && !revealed) return;
            if(session.Act(seat,choice)) revealed=false;
            Render();
        }
        void Render()
        {
            if(mode=="" || mode=="disconnected") return;
            RoomState s=mode=="guest"?remote:session.Game.State(mode=="host"?0:session.Game.Actor,mode!="local" || revealed);
            if(s==null) return;
            bool waiting=mode=="host" && !session.Connected;
            title.Text=s.HasAI?"Three-seat table":"Heads-up room";
            subtitle.Text=(mode=="local"?"Pass and play":mode=="host"?"LAN host":"LAN guest")+"    /    Hand "+s.Number+" of 20    /    Pot "+s.Pot;
            score.Text=String.Join("      ",Enumerable.Range(0,s.Seats).Select(i=>GroupHand.Name(i)+"   "+s.Scores[i].ToString("+0;-0;0")));
            activity.Text=s.Feed.Length==0?"All players ante 1.":s.Feed;
            address.Parent.Visible=mode=="host"; ai.Visible=false;
            Buttons();
            if(waiting) card.Text="Waiting for Player 2 to join…";
            else if(s.Ended)
            {
                card.Text=GroupHand.Name(s.Winner)+" wins the hand";
                string shown=String.Join("   /   ",Enumerable.Range(0,s.Seats).Where(i=>s.Revealed[i]>=0).Select(i=>GroupHand.Name(i)+" · "+GroupHand.Rank(s.Revealed[i])));
                if(shown!="") activity.Text=shown;
                if(mode!="guest" && !s.Finished) Button("Next hand",delegate{session.Game.Next(); session.Advance(); revealed=false; Render();},true);
                if(s.Finished)
                {
                    var leaders=Enumerable.Range(0,s.Seats).Where(i=>s.Scores[i]==s.Scores.Max()).Select(GroupHand.Name);
                    card.Text="Match complete   /   "+String.Join(" & ",leaders)+" on top";
                }
            }
            else if(mode=="local" && !revealed)
            {
                card.Text="Pass the screen to "+GroupHand.Name(s.Actor);
                Button("Reveal my card",delegate{revealed=true; Render();},true);
            }
            else
            {
                card.Text=GroupHand.Name(s.HumanSeat)+"   /   "+GroupHand.Rank(s.Card);
                if(s.HumanSeat==s.Actor)
                {
                    bool facing=s.History.Contains("b"); Button(facing?"Fold":"Check",delegate{Act(0);}); Button(facing?"Call 1":"Bet 1",delegate{Act(1);},true);
                }
            }
            Button("Leave room",NewRoom);
            notice.Text=waiting?"Share the address and code with the other player on the same network.":s.Ended?"Hand complete.":GroupHand.Name(s.Actor)+" to act.";
        }
        protected override void Dispose(bool disposing) { if(disposing) { CloseSession(); poll.Dispose(); } base.Dispose(disposing); }
    }
}
