using System;
using System.Globalization;
using System.Linq;

namespace Tellbook
{
    internal sealed partial class HoldemStore
    {
        public bool RemembersOpponents()
        {
            return Run("SELECT 1 FROM settings WHERE key='remember-opponents' AND value='yes'").Count>0;
        }

        public void SetOpponentMemory(bool enabled)
        {
            Transaction(delegate {
                Run("CREATE TABLE IF NOT EXISTS tendencies(observer TEXT,opponent TEXT,choices INTEGER NOT NULL,pressure INTEGER NOT NULL,PRIMARY KEY(observer,opponent))");
                if(enabled)Run("INSERT OR REPLACE INTO settings VALUES('remember-opponents','yes')");
                else {
                    Run("DELETE FROM tendencies");
                    Run("DELETE FROM settings WHERE key='remember-opponents'");
                }
            });
        }

        public void RememberHand(Holdem game)
        {
            if(!RemembersOpponents())return;
            foreach(var observer in game.Seats.Where(s=>!s.Human && s.InHand)){
                foreach(var group in game.Decisions.GroupBy(d=>d.Actor)){
                    Seat player=game.Seats[group.Key];
                    if(!player.Human || player.Substitute)continue;
                    string keys=Key(observer)+","+Key(player);
                    int pressure=group.Count(a=>a.Choice==Move.Raise || a.Choice==Move.Bet || (a.Choice==Move.AllIn && a.Paid>a.ToCall));
                    Run("INSERT OR IGNORE INTO tendencies VALUES("+keys+",0,0)");
                    Run("UPDATE tendencies SET choices=choices+"+group.Count()+",pressure=pressure+"+pressure+
                        " WHERE observer="+Key(observer)+" AND opponent="+Key(player));
                }
            }
        }

        public void RecallOpponents(Holdem game,Observation observation)
        {
            if(observation.Style!="Adaptive" || !RemembersOpponents())return;
            var opponents=game.Seats.Where(s=>s.ControlledByHuman() && s.InHand && !s.Folded).Select(Key).ToArray();
            if(opponents.Length==0)return;
            var counts=Run("SELECT COALESCE(SUM(choices),0),COALESCE(SUM(pressure),0) FROM tendencies WHERE observer="+
                Key(game.Seats[game.Actor])+" AND opponent IN ("+String.Join(",",opponents)+")").Single();
            double choices=Double.Parse(counts[0],CultureInfo.InvariantCulture);
            if(choices==0)return;
            int weight=(int)Math.Min(40,choices);
            observation.Choices+=weight;
            observation.Pressure+=(int)Math.Round(weight*Double.Parse(counts[1],CultureInfo.InvariantCulture)/choices);
        }
    }
}
