namespace Together.Love
{
    /// <summary>
    /// Why socks. Every word the game says about the custom is here, in one place, so it can be changed in one place:
    /// the officiant's lines, what the minds are told as plain fact, and the Help page.
    /// (2026-12-24: she said yes to this lore on a card. Two sentences were then fitted to her other answer, that you
    /// ask with one sock and wear one while engaged: the one in Story about the wedding, and the one in ForMinds.)
    /// </summary>
    public static class Lore
    {
        /// <summary>The custom, as the Help page tells it.</summary>
        public const string Story =
            "Nobody here has ever traded rings. A ring slips off and sits in a pocket; a promise ought to be warmer than that. " +
            "The old saying goes: \"Anyone can hold your hand. Marry the one who keeps your feet warm.\" " +
            "So for as long as anyone remembers, the wedding band has been a pair of socks. You ask with one sock held out; after a yes, each wears one sock in the other's color. " +
            "At the wedding each puts the second sock on the other, and a matched pair means married. " +
            "A sock lost in the wash is the oldest joke there is; a dryer that eats one is said to be jealous.";

        /// <summary>What a mind knows of it (one of the street's people, a companion): plain fact, never explained as odd.</summary>
        public const string ForMinds =
            "The custom here, which everyone has always known: nobody wears or trades wedding rings. The wedding band is a pair of socks. You ask someone to marry you holding out one sock " +
            "of your own color; engaged, each wears one sock in the other's color; at the wedding each puts the second sock on the other, " +
            "and a matched pair of wedding socks means married (\"marry the one who keeps your feet warm\"). It is ordinary to you; you would be puzzled by a wedding ring.";

        // the officiant's words about it, in the middle of the ceremony
        public const string Rite1 = "Nobody here has ever traded rings. A ring slips off and sits in a pocket, and a promise ought to be warmer than that.";
        public const string Rite2 = "So we do as it has always been done. Anyone can hold your hand: you marry the one who keeps your feet warm.";
        public const string RiteSocks = "Then put the second sock on each other.";
        public const string RiteEnd = "A matched pair. By the oldest custom there is, you are married. Go well, and go warm.";

        /// <summary>What the street's people call out afterwards.</summary>
        public static readonly string[] Cheers = { "Congratulations, {a} and {b}!", "Warm feet to you both!", "A matched pair! Well done, you two." };

        /// <summary>What one of the street's people says to the one they married, coming across them again.</summary>
        public static readonly string[] Hello = { "There you are, {name}.", "Hello, love.", "I was just thinking about you, {name}.", "{name}! I missed you today.", "Come here, you." };
    }
}
