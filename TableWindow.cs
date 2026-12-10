using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Tellbook
{
    internal sealed partial class TableWindow : Form
    {
        const int W=1160, H=754;
        readonly Store store;
        readonly Random random;
        readonly Timer clock=new Timer();
        readonly Button table=new Button(), lab=new Button(), rules=new Button(), reset=new Button(),
            left=new Button(), right=new Button(), opening=new Button(), checkedTo=new Button();
        internal Match Game { get; private set; }
        bool laboratory, afterCheck, ready, unsaved;
        float scale, dx, dy;
        string saveError="";
        internal TableWindow(Store store, Memory memory, Random random)
        {
            this.store=store; this.random=random; contributions=new Community(store.DirectoryPath);
            Text="Tellbook | Poker AI Studio"; BackColor=Art.C(Art.Paper);
            AutoScaleMode=AutoScaleMode.None; DoubleBuffered=true; KeyPreview=true;
            StartPosition=FormStartPosition.CenterScreen; MinimumSize=new Size(720,495);
            Rectangle screen=Screen.PrimaryScreen.WorkingArea;
            ClientSize=new Size(Math.Min(W,screen.Width-32),Math.Min(H,screen.Height-74));
            using(Bitmap icon=new Bitmap(48,48))
            {
                using(Graphics g=Graphics.FromImage(icon)) { g.SmoothingMode=SmoothingMode.AntiAlias; Art.Logo(g,22,23); }
                IntPtr handle=icon.GetHicon();
                try { using(Icon borrowed=System.Drawing.Icon.FromHandle(handle)) Icon=(Icon)borrowed.Clone(); }
                finally { DestroyIcon(handle); }
            }
            Setup(table,"Play table",delegate { View(false); }); Setup(lab,"Model lab",delegate { View(true); });
            Setup(rules,"Rules",delegate { HelpDialog(); }); Setup(reset,"New match",delegate { NewMatch(); });
            Setup(left,"Check",delegate { HumanAction(0); }); Setup(right,"Bet 1",delegate { Primary(); });
            Setup(opening,"Opening bet",delegate { afterCheck=false; RefreshUI(); });
            Setup(checkedTo,"After a check",delegate { afterCheck=true; RefreshUI(); });
            clock.Interval=570; clock.Tick+=delegate { clock.Stop(); Game.Computer(); RefreshUI(); };
            Setup(settingsButton,"Studio settings",OpenSettings); SetupRooms(memory); ready=true; Start(memory);
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr handle);
        void Start(Memory memory)
        {
            if(Game!=null) Game.Completed-=HandCompleted;
            Game=new Match(memory,random); Game.Completed+=HandCompleted; laboratory=false; RefreshUI();
        }
        internal void Save()
        {
            try { store.Save(Game.Model); unsaved=false; saveError=""; }
            catch(Exception e) { unsaved=true; saveError=e.Message; }
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (HideOnClose && e.CloseReason==CloseReason.UserClosing) { e.Cancel=true; Hide(); clock.Stop(); return; }
            if(unsaved) { Save(); if(unsaved && MessageBox.Show(this,"Latest learning could not be saved. Close anyway?\n\n"+saveError,
                "Unsaved model",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes) e.Cancel=true; }
            base.OnFormClosing(e);
        }
        void NewMatch()
        {
            if(rooms.Visible) { rooms.NewRoom(); return; }
            if(Game.Log.Count<Match.Length && (Game.Log.Count>0 || Game.History.Length>0))
            {
                clock.Stop();
                if(MessageBox.Show(this,"Start again at hand 1? Learning from completed hands carries over.",
                    "Start a new match",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes) { RefreshUI(); return; }
            }
            Start(Game.Model);
        }
        void View(bool model) { rooms.Visible=false; laboratory=model; RefreshUI(); }
        void HumanAction(int choice) { Game.Human(choice); RefreshUI(); }
        void Primary()
        {
            if(!Game.Ended) HumanAction(1);
            else if(Game.Log.Count==Match.Length) Start(Game.Model);
            else { Game.Deal(); RefreshUI(); }
        }
        void HelpDialog()
        {
            clock.Stop();
            MessageBox.Show(this,
                "A match lasts 20 hands. You and Tellbook each get one private card from a three-card deck. King beats Queen, and Queen beats Jack. The third card stays out. You take turns opening each hand.\n\n"+
                "Both players ante 1 practice point. Check to pass the turn, or bet 1. Facing a bet, call for 1 to compare cards, or fold to concede the pot. Two checks also reveal the cards. A called bet is worth 2 net points to the winner.\n\n"+
                "A bet with a Jack is a bluff. The AI sees its own card and public moves. Its baseline comes from self-play, and it adjusts as it observes your decisions. Open Model lab to see what it has learned.\n\n"+
                "Keyboard: 1 for check or fold, 2 for bet or call, and Enter for the next hand. Tab moves between controls.",
                "How to play Kuhn poker",MessageBoxButtons.OK,MessageBoxIcon.Information);
            RefreshUI();
        }
        void Setup(Button b,string label,Action act)
        {
            b.Text=label; b.FlatStyle=FlatStyle.Flat; b.UseVisualStyleBackColor=false;
            b.Cursor=Cursors.Hand; b.Click+=delegate { act(); }; Controls.Add(b);
        }
        void Place(Button b,int x,int y,int w,int h,string fill,string ink,string edge,int font=14)
        {
            b.SetBounds((int)(dx+x*scale),(int)(dy+y*scale),(int)(w*scale),(int)(h*scale));
            b.BackColor=Art.C(fill); b.ForeColor=Art.C(ink);
            b.FlatAppearance.BorderSize=edge==null?0:1;
            if(edge!=null) b.FlatAppearance.BorderColor=Art.C(edge);
            float size=Math.Max(8,font*scale);
            if(b.Font.Unit!=GraphicsUnit.Pixel || Math.Abs(b.Font.Size-size)>.05)
            {
                Font old=b.Font; b.Font=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel);
                if(old.Unit==GraphicsUnit.Pixel) old.Dispose();
            }
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if(ready && Game!=null) RefreshUI(); }
        void RefreshUI()
        {
            scale=Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H);
            dx=(ClientSize.Width-W*scale)/2; dy=(ClientSize.Height-H*scale)/2;
            Place(table,304,15,97,34,(laboratory || rooms.Visible)?Art.Paper:Art.Green,(laboratory || rooms.Visible)?Art.Sub:Art.Paper,null);
            Place(lab,406,15,99,34,laboratory?Art.Ink:Art.Paper,laboratory?Art.White:Art.Sub,null);
            Place(roomTab,515,15,126,34,rooms.Visible?Art.Green:Art.Paper,rooms.Visible?Art.Paper:Art.Sub,null);
            Place(settingsButton,656,15,144,34,Art.Paper,Art.Sub,null);
            Place(rules,914,15,98,34,Art.Paper,Art.Sub,null);
            Place(reset,1019,15,108,34,Art.White,Art.Ink,Art.Border);
            opening.Visible=checkedTo.Visible=laboratory;
            Place(opening,58,268,126,34,afterCheck?Art.Paper:Art.Green,afterCheck?Art.Ink:Art.White,Art.Border);
            Place(checkedTo,190,268,133,34,afterCheck?Art.Green:Art.Paper,afterCheck?Art.White:Art.Ink,Art.Border);
            bool human=!Game.Ended && !Game.AiTurn;
            left.Visible=!rooms.Visible && !laboratory && human; right.Visible=!rooms.Visible && !laboratory && (human || Game.Ended);
            if(human)
            {
                left.Text=Kuhn.Action(Game.History,0)+"   [1]";
                right.Text=(Kuhn.FacingBet(Game.History)?"Call 1":"Bet 1")+"   [2]";
            }
            else right.Text=Game.Log.Count==Match.Length?"Play again":"Next hand  →";
            Place(left,797,638,145,52,Art.White,Art.Ink,Art.Border,16); Place(right,954,638,151,52,Art.Lime,Art.Paper,Art.Lime,16);
            rooms.SetBounds((int)(dx+32*scale),(int)(dy+75*scale),(int)(1096*scale),(int)(633*scale));
            if(rooms.Visible) rooms.BringToFront();
            if(Visible && !rooms.Visible && !laboratory && Game.AiTurn) clock.Start(); else clock.Stop();
            Invalidate();
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(!laboratory && !rooms.Visible)
            {
                if((key==Keys.D1 || key==Keys.NumPad1) && left.Visible) { left.PerformClick(); return true; }
                if((key==Keys.D2 || key==Keys.NumPad2) && right.Visible && !Game.Ended) { right.PerformClick(); return true; }
                if(key==Keys.Enter && Game.Ended && (ActiveControl==right || ActiveControl==left || ActiveControl==null))
                { Primary(); return true; }
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if(!ready || Game==null) return;
            Graphics g=e.Graphics; g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.TranslateTransform(dx,dy); g.ScaleTransform(scale,scale);
            Art.Logo(g,49,33); Art.Txt(g,"Tellbook",73,9,152,44,29,Art.Ink,true,"Segoe UI Semibold");
            Art.Small(g,"POKER AI",221,23,78,Art.Sub); Art.Line(g,32,64,1128,64,Art.Border,1);
            if(rooms.Visible) { } else if(laboratory) PaintLab(g);
            else { PaintHeader(g); PaintTable(g); PaintSide(g); PaintActions(g); }
            Art.Line(g,32,716,1128,716,Art.Border,1); Art.Disc(g,34,733,7,unsaved?Art.Red:Art.Green);
            Art.Small(g,unsaved?"SAVE PENDING  /  "+saveError:"LOCAL MODEL   /   "+((long)Game.Model.Base.Iterations*6).ToString("N0")+" SELF-PLAY DEALS",48,726,620,unsaved?Art.Red:Art.Sub);
            Art.Txt(g,"Kuhn poker   /   Practice points only",732,722,397,26,13,Art.Sub,false,"Segoe UI",StringAlignment.Far);
        }
        void PaintHeader(Graphics g)
        {
            Art.Small(g,"PLAY ROOM   /   HEADS-UP",32,80,370,Art.Sub);
            Art.Txt(g,"Heads-up table",30,101,620,57,43,Art.Ink,false,"Segoe UI Semibold");
            Art.Small(g,"HAND",795,91,100,Art.Sub); Art.Small(g,"YOUR NET SCORE",954,91,173,Art.Sub);
            Art.Txt(g,Game.Number.ToString("00")+" / 20",793,109,139,40,27,Art.Ink,true,"Consolas");
            Art.Txt(g,Signed(Game.Score)+" pts",952,109,169,40,27,Game.Score<0?Art.Red:Art.Green,true,"Consolas");
            Art.Line(g,932,95,932,145,Art.Border,1);
        }
        static string Signed(int n) { return n>0?"+"+n:n.ToString(); }
        void PaintTable(Graphics g)
        {
            using(GraphicsPath shape=Art.Shape(32,166,735,439,14))
            {
                using(LinearGradientBrush felt=new LinearGradientBrush(new Rectangle(32,166,735,439),Art.C("#1D494B"),Art.C("#112A33"),70))
                    g.FillPath(felt,shape);
                GraphicsState clip=g.Save(); g.SetClip(shape,CombineMode.Intersect);
                using(Pen p=new Pen(Color.FromArgb(13,218,237,197)))
                    for(int y=170;y<606;y+=9) for(int x=34+(y%3)*2;x<767;x+=10) g.DrawLine(p,x,y,x+1,y+1);
                for(int i=0;i<3;i++)
                    using(GraphicsPath rim=Art.Shape(62+i*6,203+i*6,675-i*12,362-i*12,156-i*6))
                    using(Pen p=new Pen(Art.C(i==1?"#437674":"#2E5458"),i==1?1.5f:1)) g.DrawPath(p,rim);
                g.Restore(clip);
            }
            Art.Small(g,"TABLE 01",51,176,104,"#D5E2CD");
            Art.Txt(g,"THREE-CARD KUHN",562,176,184,20,12,"#D5E2CD",true,"Consolas",StringAlignment.Far);
            bool reveal=Game.Ended && Kuhn.Showdown(Game.History);
            Art.Card(g,402,282,.84f,-6,Game.AiCard,!reveal);
            Art.Small(g,"TELLBOOK AI",461,261,175,"#DBE8D8");
            Art.Txt(g,Game.AiSeat==0?"First to act":"Second to act",461,281,156,22,14,"#BBD1BE");
            Art.Box(g,332,358,140,44,21,"#153D34","#74937A"); Art.Chip(g,349,371);
            Art.Txt(g,"Pot  "+Kuhn.Pot(Game.History),383,361,79,37,19,Art.Ink,true);
            Art.Card(g,402,480,1.14f,5,Game.HumanCard,false);
            Art.Small(g,"YOUR CARD",471,464,165,"#DFEDDA");
            Art.Txt(g,Game.HumanCard==0?"Jack":Game.HumanCard==1?"Queen":"King",470,482,170,27,20,Art.Ink,false,"Segoe UI Semibold");
            string moves="";
            for(int i=0;i<Game.History.Length;i++)
            {
                string action=Kuhn.Action(Game.History.Substring(0,i),Game.History[i]=='b'?1:0).ToLowerInvariant();
                moves+=(i==0?"":"   /   ")+(i%2==Game.AiSeat?"AI ":"You ")+action;
            }
            Art.Txt(g,moves.Length==0?"Both players ante 1":moves,77,563,644,28,14,"#D3E1CD",false,"Segoe UI",StringAlignment.Center);
        }
        void PaintSide(Graphics g)
        {
            Art.Box(g,787,166,341,196,9,Art.White,Art.Border);
            Art.Small(g,"LIVE MODEL",808,182,135,Art.Sub); Art.Disc(g,1089,189,9,Art.Green);
            Art.Txt(g,"Opponent read",805,209,301,40,27,Art.Ink,false,"Segoe UI Semibold");
            bool collecting=Game.Log.Count<3;
            string read=collecting?"Observing":Learner.Types[Game.ReadType];
            Art.Box(g,809,257,129,27,13,"#25433E",null);
            Art.Txt(g,read,810,258,127,24,14,Art.Green,true,"Segoe UI",StringAlignment.Center);
            Art.Txt(g,collecting?"Gathering opening hands":"AI style  ·  "+Learner.Responses[Game.ReadType],808,293,300,28,16,Art.Ink);
            Art.Txt(g,Game.Log.Count+" of 20 hands observed",809,324,284,22,13,Art.Sub);
            Art.Box(g,787,378,341,227,9,Art.White,Art.Border);
            Art.Small(g,"MATCH HISTORY",808,393,240,Art.Sub);
            int count=Game.Log.Count;
            if(count==0)
            {
                Art.Txt(g,"A fresh table.",806,444,280,39,25,Art.Ink,false,"Segoe UI Semibold");
                Art.Txt(g,"Your completed hands appear here.",807,485,296,28,15,Art.Sub);
            }
            for(int j=0;j<Math.Min(count,4);j++)
            {
                HandRecord row=Game.Log[count-1-j]; int y=424+j*43;
                Art.Line(g,808,y-2,1106,y-2,Art.Border,.8f);
                Art.Txt(g,row.Number.ToString("00"),807,y,32,36,14,Art.Sub,true,"Consolas");
                Art.Txt(g,row.Detail,848,y,190,36,15,Art.Ink);
                Art.Txt(g,Signed(row.HumanNet),1037,y,68,36,17,row.HumanNet>0?Art.Green:Art.Red,true,"Consolas",StringAlignment.Far);
            }
        }
        void PaintActions(Graphics g)
        {
            Art.Box(g,32,619,1096,88,9,Art.White,Art.Border);
            string eyebrow,headline;
            if(Game.Ended)
            {
                bool last=Game.Log.Count==Match.Length; HandRecord row=Game.Log[Game.Log.Count-1];
                eyebrow=last?"MATCH COMPLETE":"HAND COMPLETE";
                headline=last?(Game.Score==0?"Match tied":Game.Score>0?"You win the match":"Tellbook wins the match")+"  ·  "+Signed(Game.Score)+" pts":
                    (row.HumanNet>0?"You win":"Tellbook wins")+"  ·  "+Signed(row.HumanNet)+" for you";
            }
            else
            {
                eyebrow=Game.AiTurn?"TELLBOOK'S TURN":"YOUR MOVE";
                headline=Game.AiTurn?"Reading the table…":Kuhn.FacingBet(Game.History)?"Call the bet or fold.":Game.History==""?"You open the hand.":"Tellbook checked to you.";
            }
            Art.Small(g,eyebrow,54,631,360,Art.Sub); Art.Txt(g,headline,52,653,682,39,25,Art.Ink,false,"Segoe UI Semibold");
        }
        void PaintLab(Graphics g)
        {
            Memory m=Game.Model;
            Art.Small(g,"RESEARCH ROOM   /   SELF-PLAY",32,80,500,Art.Sub);
            Art.Txt(g,"Model lab",30,101,620,57,43,Art.Ink,false,"Segoe UI Semibold");
            Art.Box(g,32,166,654,437,10,Art.White,Art.Border); Art.Small(g,"01   /   CFR BLUEPRINT",56,184,520,Art.Sub);
            Art.Txt(g,"When does it bet?",54,206,595,52,32,Art.Ink,false,"Segoe UI Semibold");
            for(int i=0;i<3;i++)
            {
                int y=329+i*69; double p=m.Base.Probability(i,afterCheck?"p":"");
                Art.Txt(g,new string[]{"Jack","Queen","King"}[i],56,y,108,33,22,Art.Ink,false,"Segoe UI Semibold");
                Art.Box(g,171,y+10,366,12,6,"#32404D",null);
                if(p>.005) Art.Box(g,171,y+10,(float)Math.Max(3,366*p),12,(float)Math.Min(6,366*p/2),i==0?"#F1BA7C":Art.Green,null);
                Art.Txt(g,p.ToString("P1"),543,y,115,33,18,Art.Ink,true,"Consolas",StringAlignment.Far);
            }
            Art.Line(g,56,538,656,538,Art.Border,1); Art.Txt(g,"A Jack is the lowest card. Every bet with it is a bluff.",55,552,605,35,16,Art.Sub);
            Art.Box(g,706,166,422,437,10,Art.White,Art.Border); Art.Small(g,"02   /   MATCH INFERENCE",729,184,360,Art.Sub);
            Art.Txt(g,"Reading your style",727,206,380,52,30,Art.Ink,false,"Segoe UI Semibold");
            Art.Txt(g,Game.Log.Count==0?"Starting estimates from local model memory.":"Updated after each completed hand.",729,262,376,27,15,Art.Sub);
            for(int i=0;i<Game.Weights.Length;i++)
            {
                int y=310+i*52; Art.Txt(g,Learner.Types[i],730,y,135,33,16,Art.Ink,true);
                Art.Box(g,873,y+11,149,10,5,"#32404D",null);
                float width=(float)(149*Game.Weights[i]);
                if(width>=2) Art.Box(g,873,y+11,width,10,Math.Min(5,width/2),Art.Green,null);
                Art.Txt(g,Game.Weights[i].ToString("P0"),1021,y,84,33,14,Art.Sub,true,"Consolas",StringAlignment.Far);
            }
            Art.Box(g,32,619,1096,88,9,Art.White,Art.Border);
            Art.Small(g,"SELF-PLAY DEALS",55,632,300,"#C0D2BD"); Art.Small(g,"HUMAN HANDS LEARNED",400,632,320,"#C0D2BD");
            Art.Small(g,"AI BLUFFS / JACK BET OPPORTUNITIES",745,632,361,"#C0D2BD");
            Art.Txt(g,((long)m.Base.Iterations*6).ToString("N0"),53,652,300,40,27,Art.Lime,true,"Consolas");
            Art.Txt(g,m.Hands.ToString("N0"),399,652,280,40,27,Art.Lime,true,"Consolas");
            Art.Txt(g,m.Bluffs+" / "+m.BluffChances,744,652,335,40,27,Art.Lime,true,"Consolas");
        }
        protected override void Dispose(bool disposing) { if(disposing) { clock.Dispose(); if(rooms!=null) rooms.Dispose(); } base.Dispose(disposing); }
    }
}
