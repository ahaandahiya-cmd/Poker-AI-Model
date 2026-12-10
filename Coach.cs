using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Tellbook
{
    internal sealed class CoachPass
    {
        public string Installation {get;set;}
        public bool Active {get;set;}
        public static CoachPass Read(string path)
        {
            if(File.Exists(path)) return new JavaScriptSerializer().Deserialize<CoachPass>(File.ReadAllText(path));
            var pass=new CoachPass {Installation=Guid.NewGuid().ToString()};
            pass.Save(path); return pass;
        }
        public void Save(string path)
        {
            string temp=path+".tmp";
            File.WriteAllText(temp,new JavaScriptSerializer().Serialize(this));
            if(File.Exists(path)) File.Replace(temp,path,null); else File.Move(temp,path);
        }
        internal static string Review(Match game)
        {
            var csv=new StringBuilder("hand,seat,card,public_history,decision,baseline_frequency,net_points\r\n");
            foreach(var hand in game.Log)
            {
                for(int i=0;i<hand.History.Length;i++)
                {
                    if(i%2!=hand.Seat) continue;
                    string history=hand.History.Substring(0,i);
                    int move=hand.History[i]=='b'?1:0;
                    double probability=game.Model.Base.Probability(hand.Card,history);
                    if(move==0) probability=1-probability;
                    csv.AppendFormat(CultureInfo.InvariantCulture,"{0},{1},{2},{3},{4},{5:F4},{6}\r\n",hand.Number,
                        hand.Seat==0?"first":"second",Kuhn.Ranks[hand.Card],history.Length==0?"opening":history,
                        Kuhn.Action(history,move),probability,hand.HumanNet);
                }
            }
            return csv.ToString();
        }
    }
    internal sealed partial class TableWindow
    {
        async void CoachAction(Form owner,Button button,TextBox input,Label status)
        {
            button.Enabled=false;
            try
            {
                string path=Path.Combine(store.DirectoryPath,"coach-pass.json");
                var pass=CoachPass.Read(path);
                if(!pass.Active)
                {
                    Guid code;
                    if(!Guid.TryParseExact(input.Text.Trim(),"N",out code)) {status.Text="Enter the 32-character code from your purchase.";return;}
                    string body=new JavaScriptSerializer().Serialize(new {code=code.ToString("N"),installation=pass.Installation});
                    bool ok=await Task.Run(delegate {
                        var ch=Distribution.Read();
                        if(!ch.CanSubmit()) throw new IOException();
                        return Distribution.Fetch<bool>(ch.collector.TrimEnd('/')+"/rest/v1/rpc/tellbook_redeem",body,ch.publishable_key);
                    });
                    if(!ok) {if(!owner.IsDisposed) status.Text="Code unavailable or redeemed on another installation.";return;}
                    pass.Active=true;pass.Save(path);
                    if(owner.IsDisposed) return;
                    input.Clear();input.Visible=false;button.Text="Export review";status.Text="Coach Pass activated. Export a finished hand to review it.";
                    return;
                }
                if(Game.Log.Count==0) {status.Text="Complete a solo hand before exporting a review.";return;}
                using(var saveFile=new SaveFileDialog{Filter="CSV files (*.csv)|*.csv",FileName="Tellbook-match-review.csv"})
                    if(saveFile.ShowDialog(owner)==DialogResult.OK) {File.WriteAllText(saveFile.FileName,CoachPass.Review(Game),new UTF8Encoding(true));status.Text="Match review exported.";}
            }
            catch(Exception) {if(!owner.IsDisposed)status.Text="Coach action unavailable. Check connectivity and local file permissions.";}
            finally {if(!owner.IsDisposed)button.Enabled=true;}
        }
    }
}
