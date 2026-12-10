using System;
using System.IO;
using System.Xml.Serialization;

namespace Tellbook
{
    public sealed class Memory
    {
        public int Version = 1;
        public Blueprint Base = new Blueprint();
        public int Hands, BluffChances, Bluffs;
        public GroupModel Group = new GroupModel();
        public double[] Rehearsed = new double[12];
        public long PracticeBatches;
        public int CommunityRevision;
        public double[] CommunityOpening=new double[0];
        public void Practice()
        {
            Base.Train(48);
            Group.Train(16);
            if(Hands==0) return;
            var prior=Prior();
            for(int rank=0;rank<3;rank++) for(int node=0;node<4;node++)
            {
                string h=Kuhn.Histories[node];
                double target=Learner.Response(this,prior,rank,h.Length%2,h);
                int i=rank*4+node;
                Rehearsed[i]=PracticeBatches==0?target:.9*Rehearsed[i]+.1*target;
            }
            PracticeBatches++;
        }
        public double[] Population = { 12, 2, 2, 2, 2 };
        public double[] Prior() { return Learner.Normalize((double[])Population.Clone()); }
    }

    public static class Learner
    {
        public static readonly string[] Types = { "Balanced", "Cautious", "Call-heavy", "Aggressive", "Selective" };
        public static readonly string[] Responses = { "Balanced mix", "Applying pressure", "Value betting", "Catching bluffs", "Picking spots" };
        public static double[] Normalize(double[] values)
        {
            double sum = 0;
            foreach (double x in values) sum += x;
            for (int i = 0; i < values.Length; i++) values[i] /= sum;
            return values;
        }
        // Likelihood hypotheses about opponents. The AI's own baseline is the trained blueprint.
        public static double Opponent(Blueprint bp, int type, int rank, string history)
        {
            if (type == 0) return .015 + .97 * bp.Probability(rank, history);
            bool call = Kuhn.FacingBet(history);
            if (type == 1) return call ? (rank == 2 ? .78 : .04) : (rank == 2 ? .40 : .04);
            if (type == 2) return call ? .94 : (rank == 2 ? .55 : .12);
            if (type == 3) return call ? (rank == 0 ? .15 : .90) : .83;
            return call ? (rank == 2 ? .98 : .06) : (rank == 2 ? .96 : .025);
        }
        static double Evidence(Blueprint bp, int type, int otherRank, int aiSeat, string history)
        {
            double likelihood = 1;
            for (int i = 0; i < history.Length; i++)
                if (i % 2 != aiSeat)
                {
                    double p = Opponent(bp, type, otherRank, history.Substring(0, i));
                    likelihood *= history[i] == 'b' ? p : 1-p;
                }
            return likelihood;
        }
        public static double[] Likelihoods(Blueprint bp, int aiRank, int aiSeat, string history, int? shownRank)
        {
            double[] likelihood = new double[Types.Length];
            for (int t = 0; t < Types.Length; t++)
                for (int r = 0; r < 3; r++)
                    if (r != aiRank && (!shownRank.HasValue || shownRank == r))
                        likelihood[t] += .5 * Evidence(bp, t, r, aiSeat, history);
            return likelihood;
        }
        public static void Remember(Memory m, double[] likelihood, bool chance, bool bluff)
        {
            double[] share = m.Prior();
            for (int i = 0; i < share.Length; i++) share[i] *= likelihood[i];
            Normalize(share);
            // A small permanent prior lets a new player differ from earlier opponents.
            for (int i = 0; i < share.Length; i++)
                m.Population[i] = .998 * m.Population[i] + share[i] + .002 * (i == 0 ? 12 : 2);
            m.Hands++;
            if (chance) m.BluffChances++;
            if (bluff) m.Bluffs++;
            m.Base.Train(24);
        }
        public static double[] UpdateMatch(double[] old, double[] prior, double[] likelihood)
        {
            double[] next = new double[Types.Length];
            for (int i = 0; i < next.Length; i++) next[i] = (.9 * old[i] + .1 * prior[i]) * likelihood[i];
            return Normalize(next);
        }
        public static double MoveProbability(Memory m, double[] weights, int completed, int rank, int seat, string h)
        {
            double baseP=m.Base.Probability(rank,h);
            if(m.PracticeBatches>0)
            {
                double priorShare=.18*Math.Min(1,m.Hands/20.0)*Math.Exp(-completed/6.0);
                baseP+=(m.Rehearsed[rank*4+Kuhn.Index(h)]-baseP)*priorShare;
            }
            if(m.CommunityRevision>0 && m.CommunityOpening!=null && m.CommunityOpening.Length==12)
            {
                double community=m.CommunityOpening[rank*4+Kuhn.Index(h)];
                baseP+=(community-baseP)*Math.Exp(-completed/4.0)*Math.Exp(-m.Hands/40.0);
            }
            double blend = .73 * (1 - Math.Exp(-(completed + Math.Min(m.Hands, 12) * .15) / 6.0));
            return (1-blend)*baseP+blend*Response(m,weights,rank,seat,h);
        }
        internal static double Response(Memory m,double[] weights,int rank,int seat,string h)
        {
            double[] joint = new double[3 * Types.Length];
            for (int i = 0; i < joint.Length; i++)
                if (i % 3 != rank) joint[i] = weights[i / 3] * .5 * Evidence(m.Base, i / 3, i % 3, seat, h);
            Normalize(joint);
            double left = Value(m.Base, rank, seat, h+"p", joint), right = Value(m.Base, rank, seat, h+"b", joint);
            // Smooth the best response when the estimated edge is small.
            return 1 / (1 + Math.Exp(-6 * (right - left)));
        }
        static double Value(Blueprint bp, int ai, int seat, string h, double[] joint)
        {
            if (Kuhn.Index(h) < 0)
            {
                double ev = 0;
                for (int i = 0; i < joint.Length; i++)
                    ev += joint[i] * (seat == 0 ? Kuhn.Payoff(h, ai, i%3) : -Kuhn.Payoff(h, i%3, ai));
                return ev;
            }
            if (h.Length % 2 == seat)
                return Math.Max(Value(bp, ai, seat, h+"p", joint), Value(bp, ai, seat, h+"b", joint));
            double[] left = new double[joint.Length], right = new double[joint.Length];
            for (int i = 0; i < joint.Length; i++)
            {
                double p = Opponent(bp, i/3, i%3, h);
                left[i] = joint[i] * (1-p);
                right[i] = joint[i] * p;
            }
            return Value(bp, ai, seat, h+"p", left) + Value(bp, ai, seat, h+"b", right);
        }
    }

    public sealed class Store
    {
        readonly string path;
        public string DirectoryPath { get { return Path.GetDirectoryName(path); } }
        bool recovered;
        readonly XmlSerializer serializer = new XmlSerializer(typeof(Memory));
        public Store(string directory) { Directory.CreateDirectory(directory); path = Path.Combine(directory, "model-v1.xml"); }
        Memory Read(string file)
        {
            using (FileStream s = File.OpenRead(file))
            {
                Memory m = (Memory)serializer.Deserialize(s);
                if (m.Version != 1 || m.Base == null || m.Base.Iterations < 1 || m.Hands < 0 ||
                    m.Bluffs < 0 || m.Bluffs > m.BluffChances || m.BluffChances > m.Hands ||
                    m.Population.Length != 5 || m.Base.Regret.Length != 24 || m.Base.Sum.Length != 24)
                    throw new InvalidDataException("Invalid model data.");
                foreach (double[] values in new double[][] { m.Population, m.Base.Sum, m.Base.Regret })
                    foreach (double x in values)
                        if (Double.IsNaN(x) || Double.IsInfinity(x) || (values == m.Population && x <= 0) || (values == m.Base.Sum && x < 0))
                            throw new InvalidDataException("Invalid model weights.");
                return m;
            }
        }
        public Memory Load()
        {
            if (File.Exists(path))
            {
                try { return Read(path); }
                catch (Exception)
                {
                    if (!File.Exists(path+".bak")) throw;
                    Memory backup = Read(path+".bak"); recovered = true; return backup;
                }
            }
            if (File.Exists(path+".bak")) return Read(path+".bak");
            string shipped=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Tellbook.model.xml");
            Memory fresh;
            if(File.Exists(shipped)) fresh=Read(shipped);
            else { fresh=new Memory(); fresh.Base.Train(5000); fresh.Group.Train(1500); }
            Save(fresh);
            return fresh;
        }
        public void Save(Memory m)
        {
            string temp = path + ".tmp";
            using (FileStream s = File.Create(temp)) { serializer.Serialize(s, m); s.Flush(true); }
            if (File.Exists(path)) File.Replace(temp, path, recovered ? null : path+".bak");
            else File.Move(temp, path);
            recovered = false;
        }
    }
}
