using JavaMaster.Api.Services;

namespace JavaMaster.Api.Entities;

// One play-through of a deck by one player
public class DeckRun
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int DeckId { get; set; }
    public int CardCount { get; set; }          // cards in the deck when the run started
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAt { get; set; }
    public int Hp { get; set; } = GameRules.DeckMaxHp;   // half hearts left. 0 = out of hearts
}

// What happened on one card during a run. The server fills this. The browser cannot.
public class DeckRunCard
{
    public int RunId { get; set; }
    public int Position { get; set; }           // card position in the deck, starts at 0
    public bool? FirstTryCorrect { get; set; }  // null = not tried yet. Reveal sets false.
    public bool Solved { get; set; }            // answered correctly at least once
    public int HintsUsed { get; set; }
}