using System;
using System.Collections.Generic;

namespace Tellbook
{
    public sealed class HandRecord
    {
        public int Number, HumanNet;
        public string Detail, History;
        public int Seat, Card;
    }

    public sealed class Match
    {
        public const int Length = 20;
        readonly Random random;
        public readonly Memory Model;
        public readonly List<HandRecord> Log = new List<HandRecord>();
        public double[] Weights { get; private set; }
        public int AiSeat { get; private set; }
        public int AiCard { get; private set; }
        public int HumanCard { get; private set; }
        public int Score { get; private set; }
        public string History { get; private set; }
        public bool Ended { get { return Kuhn.Index(History) < 0; } }
        public bool AiTurn { get { return !Ended && History.Length % 2 == AiSeat; } }
        public int Number { get { return Log.Count + (Ended ? 0 : 1); } }
        public int ReadType { get { return Array.IndexOf(Weights, Max(Weights)); } }
        static double Max(double[] a) { double best = 0; foreach(double x in a) best = Math.Max(best,x); return best; }
        bool bluffChance, bluffed;
        public event Action Completed;
        public Match(Memory memory, Random rng)
        {
            Model = memory; random = rng; Weights = memory.Prior(); Deal();
        }
        public void Deal()
        {
            if (History != null && (!Ended || Log.Count >= Length)) return;
            AiSeat = Log.Count % 2 == 0 ? 1 : 0;
            HumanCard = random.Next(3);
            AiCard = random.Next(2); if (AiCard >= HumanCard) AiCard++;
            History = ""; bluffChance = false; bluffed = false;
        }
        public void Computer()
        {
            if (!AiTurn) return;
            double p = Learner.MoveProbability(Model, Weights, Log.Count, AiCard, AiSeat, History);
            int move = random.NextDouble() < p ? 1 : 0;
            if (AiCard == 0 && !Kuhn.FacingBet(History)) { bluffChance = true; bluffed = move == 1; }
            Act(move);
        }
        public void Human(int move)
        {
            if (Ended || AiTurn || (move != 0 && move != 1)) return;
            Act(move);
        }
        void Act(int move)
        {
            History = Kuhn.Next(History, move);
            if (!Ended) return;
            int net = AiSeat == 1 ? Kuhn.Payoff(History, HumanCard, AiCard) : -Kuhn.Payoff(History, AiCard, HumanCard);
            Score += net;
            bool show = Kuhn.Showdown(History);
            string detail;
            if (!show) detail = net > 0 ? "AI folded" : "You folded";
            else if (bluffed) detail = "AI bluff called";
            else detail = Kuhn.Ranks[HumanCard] + " vs " + Kuhn.Ranks[AiCard] + " at showdown";
            Log.Add(new HandRecord { Number = Log.Count + 1, HumanNet = net, Detail = detail, History=History, Seat=1-AiSeat, Card=HumanCard });
            double[] likelihood = Learner.Likelihoods(Model.Base, AiCard, AiSeat, History, show ? (int?)HumanCard : null);
            Weights = Learner.UpdateMatch(Weights, Model.Prior(), likelihood);
            Learner.Remember(Model, likelihood, bluffChance, bluffed);
            if (Completed != null) Completed();
        }
    }
}
