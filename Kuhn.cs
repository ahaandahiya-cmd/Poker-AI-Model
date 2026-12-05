using System;

namespace Tellbook
{
    public static class Kuhn
    {
        public static readonly string[] Histories = { "", "p", "b", "pb" };
        public static readonly string[] Ranks = { "J", "Q", "K" };
        public static int Index(string history) { return Array.IndexOf(Histories, history); }
        public static bool FacingBet(string history) { return history.EndsWith("b", StringComparison.Ordinal); }
        public static string Action(string history, int choice)
        {
            return FacingBet(history) ? (choice == 0 ? "Fold" : "Call") : (choice == 0 ? "Check" : "Bet");
        }
        public static string Next(string history, int choice) { return history + (choice == 0 ? "p" : "b"); }
        public static bool Showdown(string history) { return history == "pp" || history.EndsWith("bb", StringComparison.Ordinal); }
        public static int Payoff(string history, int first, int second)
        {
            if (history == "bp") return 1;
            if (history == "pbp") return -1;
            if (!Showdown(history)) throw new ArgumentException("Hand is still in play.");
            return (first > second ? 1 : -1) * (history == "pp" ? 1 : 2);
        }
        public static int Pot(string history)
        {
            int pot = 2;
            foreach (char move in history) if (move == 'b') pot++;
            return pot;
        }
    }

    // Two actions at each information set. Per-iteration deltas keep the policy
    // fixed throughout all six deals, including information sets shared by deals.
    public sealed class Blueprint
    {
        public double[] Regret = new double[24];
        public double[] Sum = new double[24];
        public int Iterations;
        public double Probability(int rank, string history)
        {
            int i = 2 * (rank * 4 + Kuhn.Index(history));
            double total = Sum[i] + Sum[i + 1];
            return total == 0 ? .5 : Sum[i + 1] / total;
        }
        public void Train(int rounds)
        {
            double[] delta = new double[24], policy = new double[12];
            for (int round = 0; round < rounds; round++)
            {
                Array.Clear(delta, 0, delta.Length);
                for (int i = 0; i < 12; i++)
                {
                    double a = Math.Max(0, Regret[2 * i]), b = Math.Max(0, Regret[2 * i + 1]);
                    policy[i] = a + b == 0 ? .5 : b / (a + b);
                }
                for (int a = 0; a < 3; a++)
                    for (int b = 0; b < 3; b++)
                        if (a != b) Walk(a, b, "", 1, 1, policy, delta);
                for (int i = 0; i < 24; i++) Regret[i] += delta[i];
                Iterations++;
            }
        }
        private double Walk(int a, int b, string h, double r0, double r1, double[] policy, double[] delta)
        {
            int node = Kuhn.Index(h);
            if (node < 0) return Kuhn.Payoff(h, a, b);
            bool first = h.Length % 2 == 0;
            int index = (first ? a : b) * 4 + node;
            double p = policy[index], own = first ? r0 : r1, other = first ? r1 : r0;
            double left = Walk(a, b, h + "p", first ? r0 * (1-p) : r0, first ? r1 : r1 * (1-p), policy, delta);
            double right = Walk(a, b, h + "b", first ? r0 * p : r0, first ? r1 : r1 * p, policy, delta);
            double ev = left * (1-p) + right * p, sign = first ? 1 : -1;
            delta[2*index] += other * sign * (left - ev);
            delta[2*index+1] += other * sign * (right - ev);
            Sum[2*index] += own * (1-p);
            Sum[2*index+1] += own * p;
            return ev;
        }
    }
}
