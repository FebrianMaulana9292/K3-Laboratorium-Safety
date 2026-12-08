using UnityEngine;

namespace ImmersiveK3
{
    public enum K3FireClass
    {
        A,
        B,
        C,
        D,
        K
    }

    // One-to-one training mapping used by this prototype. This is a game rule,
    // not a substitute for local fire-safety procedures or extinguisher labels.
    public enum K3ExtinguishingAgent
    {
        Water,
        Foam,
        CarbonDioxide,
        SpecialDryPowder,
        WetChemical
    }

    public static class K3SafetyRules
    {
        public static bool IsCorrectAgent(K3FireClass fireClass, K3ExtinguishingAgent agent)
        {
            switch (fireClass)
            {
                case K3FireClass.A: return agent == K3ExtinguishingAgent.Water;
                case K3FireClass.B: return agent == K3ExtinguishingAgent.Foam;
                case K3FireClass.C: return agent == K3ExtinguishingAgent.CarbonDioxide;
                case K3FireClass.D: return agent == K3ExtinguishingAgent.SpecialDryPowder;
                case K3FireClass.K: return agent == K3ExtinguishingAgent.WetChemical;
                default: return false;
            }
        }

        public static string FireDescription(K3FireClass fireClass)
        {
            switch (fireClass)
            {
                case K3FireClass.A: return "Benda padat mudah terbakar";
                case K3FireClass.B: return "Cairan mudah terbakar";
                case K3FireClass.C: return "Peralatan listrik bertegangan";
                case K3FireClass.D: return "Logam mudah terbakar";
                case K3FireClass.K: return "Minyak dan lemak untuk memasak";
                default: return "Skenario kebakaran";
            }
        }

        public static string AgentName(K3ExtinguishingAgent agent)
        {
            switch (agent)
            {
                case K3ExtinguishingAgent.Water: return "AIR";
                case K3ExtinguishingAgent.Foam: return "FOAM";
                case K3ExtinguishingAgent.CarbonDioxide: return "CO₂";
                case K3ExtinguishingAgent.SpecialDryPowder: return "POWDER D";
                case K3ExtinguishingAgent.WetChemical: return "WET CHEMICAL";
                default: return agent.ToString();
            }
        }
    }
}
