using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Tellbook
{
    internal sealed partial class TableWindow
    {
        readonly Button settingsButton=new Button();
        readonly Community contributions;
        internal void SyncContributions() { contributions.Flush(); }
        void HandCompleted() { Save(); contributions.Observe(Game); }
        void OpenSettings()
        {
            clock.Stop();
            using(var dialog=new Form { Text="Tellbook · Studio settings", ClientSize=new Size(540,516),StartPosition=FormStartPosition.CenterParent,
                BackColor=Art.C(Art.Paper),ForeColor=Art.C(Art.Ink),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false })
            {
                var title=new Label {Text="Community learning",Font=new Font("Segoe UI",20,FontStyle.Bold),Left=22,Top=17,Width=480,Height=46};
                var text=new Label {Text="After 64 solo hands, share 24 counts of your decisions grouped by card rank and betting situation. Sharing is optional. Switch it off to discard unsent counts. Received counts are pooled.",Left=24,Top=73,Width=490,Height=76,Font=new Font("Segoe UI",10)};
                var consent=new CheckBox {Text="Contribute my future solo decisions",Checked=contributions.Enabled,Left=24,Top=148,Width=450,Height=32};
                var status=new Label {Text=contributions.Status,Left=24,Top=184,Width=486,Height=46,ForeColor=Art.C(Art.Green)};
                var release=new Button {Text="App updates",Left=24,Top=250,Width=132,Height=39};
                var policy=new Button {Text="Refresh model",Left=165,Top=250,Width=140,Height=39};
                var shop=new Button {Text="Store",Left=314,Top=250,Width=104,Height=39};
                var privacy=new LinkLabel {Text="Gameplay data and retention",Left=24,Top=365,Width=310,Height=28,LinkColor=Art.C(Art.Green)};
                var modelStatus=new Label {Text="Installed app "+typeof(TableWindow).Assembly.GetName().Version.ToString(3)+"   /   Community revision "+Game.Model.CommunityRevision,Left=24,Top=306,Width=480,Height=48};
                foreach(var b in new[]{release,policy,shop}) {b.FlatStyle=FlatStyle.Flat;b.BackColor=Art.C(Art.White);b.ForeColor=Art.C(Art.Ink);}
                consent.Click+=delegate {try {contributions.Consent(consent.Checked,Game);status.Text=contributions.Status;}catch(Exception e){consent.Checked=contributions.Enabled;status.Text=e.Message;}};
                release.Click+=delegate {Distribution.Updates();};
                privacy.LinkClicked+=delegate {Process.Start(new ProcessStartInfo("https://github.com/ahaandahiya-cmd/Poker-AI-Model/blob/main/PRIVACY.md"){UseShellExecute=true});};
                policy.Click+=async delegate {
                    policy.Enabled=false;
                    try {
                        var p=await Task.Run(()=>Distribution.Fetch<CommunityPolicy>(Distribution.Raw+"community-policy.json"));
                        if(dialog.IsDisposed) return;
                        if(!p.Valid()) throw new FormatException("Invalid community policy.");
                        bool changed=p.revision!=Game.Model.CommunityRevision;
                        Game.Model.CommunityRevision=p.revision; Game.Model.CommunityOpening=p.probabilities;
                        Save(); modelStatus.Text=unsaved?"Model applied for this session. Save pending.":changed?"Applied community revision "+p.revision+".":"You have the current community model.";
                    } catch(Exception){if(!dialog.IsDisposed) modelStatus.Text="Model check unavailable. Try again when connected.";}
                    finally {if(!dialog.IsDisposed) policy.Enabled=true;}
                };
                shop.Click+=async delegate {
                    shop.Enabled=false;
                    try {
                        var channel=await Task.Run(()=>Distribution.Read());
                        if(dialog.IsDisposed) return;
                        Uri url;
                        if(Uri.TryCreate(channel.store_url,UriKind.Absolute,out url) && url.Scheme=="https" && url.UserInfo=="")
                            Process.Start(new ProcessStartInfo(url.AbsoluteUri){UseShellExecute=true});
                        else modelStatus.Text="The publisher has not opened a storefront yet.";
                    } catch(Exception) {if(!dialog.IsDisposed) modelStatus.Text="Store unavailable. Try again when connected.";}
                    finally {if(!dialog.IsDisposed) shop.Enabled=true;}
                };
                string passPath=System.IO.Path.Combine(store.DirectoryPath,"coach-pass.json");
                bool active=System.IO.File.Exists(passPath) && CoachPass.Read(passPath).Active;
                var codeLabel=new Label {Text=active?"Coach Pass active":"Coach Pass purchase code",Left=24,Top=401,Width=280,Height=22};
                var input=new TextBox {Left=24,Top=430,Width=265,MaxLength=32,Visible=!active};
                var coach=new Button {Text=active?"Export review":"Activate pass",Left=306,Top=422,Width=140,Height=38,BackColor=Art.C(Art.White),ForeColor=Art.C(Art.Ink),FlatStyle=FlatStyle.Flat};
                coach.Click+=delegate {CoachAction(dialog,coach,input,modelStatus);};
                dialog.Controls.AddRange(new Control[]{codeLabel,input,coach,title,text,consent,status,release,policy,shop,privacy,modelStatus}); dialog.ShowDialog(this);
            }
            RefreshUI();
        }
    }
}
