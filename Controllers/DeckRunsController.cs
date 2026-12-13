using System.Security.Cryptography;
using System.Text.Json;
using JavaMaster.Api.Data;
using JavaMaster.Api.Entities;
using JavaMaster.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JavaMaster.Api.Controllers;

// Playing a deck. The server hands out cards WITHOUT answers, grades every answer,
// counts the hearts, and spends heal potions and hint keys from the player's inventory.
[ApiController]
[Route("api/decks")]
public class DeckRunsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _me;

    public DeckRunsController(AppDbContext db, ICurrentUserService me)
    {
        _db = db;
        _me = me;
    }

    public record CheckRequest(int Position, JsonElement Answer);
    public record HintRequest(int Position, int[]? Exclude);
    public record RevealRequest(int Position);

    // ---------- Start ----------

    [HttpPost("{id:int}/runs")]
    public async Task<IActionResult> Start(int id)
    {
        var user = await _me.GetAsync();
        var deck = await _db.Decks.Include(d => d.Cards).FirstOrDefaultAsync(d => d.Id == id);
        if (deck == null || (deck.OwnerUserId != user.Id && deck.Share != "public"))
            return NotFound(new { error = "Deck not found." });

        var cards = deck.Cards.OrderBy(c => c.Position).ToList();
        var run = new DeckRun { UserId = user.Id, DeckId = id, CardCount = cards.Count };
        _db.DeckRuns.Add(run);
        await _db.SaveChangesAsync();   // run.Id is set now

        _db.DeckRunCards.AddRange(cards.Select(c => new DeckRunCard { RunId = run.Id, Position = c.Position }));
        await _db.SaveChangesAsync();

        var stock = await StockOf(user.Id);
        return Ok(new
        {
            runId = run.Id,
            hp = run.Hp,
            potions = stock.GetValueOrDefault("HEAL_POTION"),
            hints = stock.GetValueOrDefault("HINT"),
            cards = cards.Select(Playable).ToList()
        });
    }

    // ---------- Check ----------

    [HttpPost("{id:int}/runs/{runId:int}/check")]
    public async Task<IActionResult> Check(int id, int runId, [FromBody] CheckRequest req)
    {
        var user = await _me.GetAsync();
        var (run, card, rc) = await Load(id, runId, req.Position, user);
        if (run == null) return NotFound(new { error = "Run not found." });
        if (card == null || rc == null) return BadRequest(new { error = "Invalid card." });
        if (run.Hp <= 0) return BadRequest(new { error = "You are out of hearts." });

        var (correct, wrongItems, wrongBlanks) = Grade(card, req.Answer);
        if (rc.FirstTryCorrect == null) rc.FirstTryCorrect = correct;   // only the first check counts for accuracy
        if (correct) rc.Solved = true;
        else run.Hp = Math.Max(0, run.Hp - GameRules.DeckDamage);
        await _db.SaveChangesAsync();

        return Ok(new { correct, wrongItems, wrongBlanks, hp = run.Hp });
    }

    // ---------- Hint (multiple choice only). Spends one key. ----------

    [HttpPost("{id:int}/runs/{runId:int}/hint")]
    public async Task<IActionResult> Hint(int id, int runId, [FromBody] HintRequest req)
    {
        var user = await _me.GetAsync();
        var (run, card, rc) = await Load(id, runId, req.Position, user);
        if (run == null) return NotFound(new { error = "Run not found." });
        if (card == null || rc == null || card.Type != "multiple-choice")
            return BadRequest(new { error = "No hint for this card." });
        if (rc.HintsUsed >= GameRules.DeckMaxHintsPerCard)
            return BadRequest(new { error = "No more hints for this card." });

        var d = Read(card);
        var count = d["options"].GetArrayLength();
        var correct = d["correct"].GetInt32();
        var exclude = (req.Exclude ?? Array.Empty<int>()).Where(i => i >= 0 && i < count).ToHashSet();
        if (count - exclude.Count <= 2)
            return BadRequest(new { error = "Only two options left." });

        var pool = Enumerable.Range(0, count).Where(i => i != correct && !exclude.Contains(i)).ToList();
        if (pool.Count == 0) return BadRequest(new { error = "No hint available." });

        var keys = await Stock(user.Id, "HINT");
        if (keys == null || keys.Quantity < 1)
            return BadRequest(new { error = "You have no hints left. Buy more in the Shop." });

        keys.Quantity--;
        rc.HintsUsed++;
        await _db.SaveChangesAsync();
        return Ok(new { index = pool[RandomNumberGenerator.GetInt32(pool.Count)], hintsLeft = keys.Quantity });
    }

    // ---------- Heal potion: +1 heart ----------

    [HttpPost("{id:int}/runs/{runId:int}/heal")]
    public async Task<IActionResult> Heal(int id, int runId)
    {
        var user = await _me.GetAsync();
        var run = await OpenRun(id, runId, user);
        if (run == null) return NotFound(new { error = "Run not found." });
        if (run.Hp <= 0) return BadRequest(new { error = "Use Refill hearts when you run out." });
        if (run.Hp >= GameRules.DeckMaxHp) return BadRequest(new { error = "Your hearts are full." });

        var potions = await Stock(user.Id, "HEAL_POTION");
        if (potions == null || potions.Quantity < 1)
            return BadRequest(new { error = "You have no heal potions left. Buy more in the Shop." });

        potions.Quantity--;
        run.Hp = Math.Min(GameRules.DeckMaxHp, run.Hp + GameRules.DeckHealHp);
        await _db.SaveChangesAsync();
        return Ok(new { hp = run.Hp, potions = potions.Quantity });
    }

    // ---------- Refill after running out: all hearts back ----------

    [HttpPost("{id:int}/runs/{runId:int}/refill")]
    public async Task<IActionResult> Refill(int id, int runId)
    {
        var user = await _me.GetAsync();
        var run = await OpenRun(id, runId, user);
        if (run == null) return NotFound(new { error = "Run not found." });
        if (run.Hp > 0) return BadRequest(new { error = "Your hearts are not empty." });

        var potions = await Stock(user.Id, "HEAL_POTION");
        if (potions == null || potions.Quantity < GameRules.DeckRefillCost)
            return BadRequest(new { error = "You need " + GameRules.DeckRefillCost + " heal potions to refill." });

        potions.Quantity -= GameRules.DeckRefillCost;
        run.Hp = GameRules.DeckMaxHp;
        await _db.SaveChangesAsync();
        return Ok(new { hp = run.Hp, potions = potions.Quantity });
    }

    // ---------- Reveal ----------

    [HttpPost("{id:int}/runs/{runId:int}/reveal")]
    public async Task<IActionResult> Reveal(int id, int runId, [FromBody] RevealRequest req)
    {
        var user = await _me.GetAsync();
        var (run, card, rc) = await Load(id, runId, req.Position, user);
        if (run == null) return NotFound(new { error = "Run not found." });
        if (card == null || rc == null) return BadRequest(new { error = "Invalid card." });

        if (rc.FirstTryCorrect == null) rc.FirstTryCorrect = false;   // revealing counts as a miss
        await _db.SaveChangesAsync();

        var d = Read(card);
        if (card.Type == "multiple-choice") return Ok(new { index = d["correct"].GetInt32() });
        if (card.Type == "true-false") return Ok(new { value = d["answer"].GetBoolean() });
        if (card.Type == "matching") return Ok(new { pairs = d["pairs"] });
        return Ok(new { answers = d["answers"] });
    }

    // ---------- Helpers ----------

    private Task<DeckRun?> OpenRun(int deckId, int runId, JavaMaster.Api.Entities.User user)
        => _db.DeckRuns.FirstOrDefaultAsync(r =>
            r.Id == runId && r.DeckId == deckId && r.UserId == user.Id && r.CompletedAt == null);

    private Task<UserInventory?> Stock(int userId, string code)
        => _db.UserInventory.Include(i => i.ShopItem)
            .FirstOrDefaultAsync(i => i.UserId == userId && i.ShopItem!.Code == code);

    private async Task<Dictionary<string, int>> StockOf(int userId)
        => await _db.UserInventory.Where(i => i.UserId == userId)
            .Select(i => new { i.ShopItem!.Code, i.Quantity })
            .ToDictionaryAsync(x => x.Code, x => x.Quantity);

    private static Dictionary<string, JsonElement> Read(DeckCard c)
        => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(c.Data) ?? new();

    // The run must be yours, for this deck, and not finished
    private async Task<(DeckRun? run, DeckCard? card, DeckRunCard? rc)> Load(
        int deckId, int runId, int position, JavaMaster.Api.Entities.User user)
    {
        var run = await OpenRun(deckId, runId, user);
        if (run == null) return (null, null, null);

        var card = await _db.DeckCards.FirstOrDefaultAsync(c => c.DeckId == deckId && c.Position == position);
        var rc = await _db.DeckRunCards.FindAsync(runId, position);
        return (run, card, rc);
    }

    private static List<string> Shuffle(List<string> list)
    {
        var a = list.ToList();
        for (var i = a.Count - 1; i > 0; i--)
        {
            var j = RandomNumberGenerator.GetInt32(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }

    // A card as the player may see it: no answers
    private static Dictionary<string, object> Playable(DeckCard c)
    {
        var d = Read(c);
        var card = new Dictionary<string, object>
        {
            ["position"] = c.Position,
            ["type"] = c.Type,
            ["question"] = c.Question
        };

        switch (c.Type)
        {
            case "multiple-choice":
                card["options"] = d["options"];
                break;

            case "matching":
                var pairs = d["pairs"].EnumerateArray().ToList();
                // two separate shuffles: the order does not show which item goes with which match
                card["items"] = Shuffle(pairs.Select(p => p.GetProperty("item").GetString() ?? "").ToList());
                card["matches"] = Shuffle(pairs.Select(p => p.GetProperty("answer").GetString() ?? "").ToList());
                break;

            case "fill-blank-code":
                card["parts"] = d["parts"];
                card["blanks"] = d["answers"].GetArrayLength();
                break;

            case "drag-drop-code":
                card["parts"] = d["parts"];
                card["blanks"] = d["answers"].GetArrayLength();
                var chips = d["answers"].EnumerateArray().Select(x => x.GetString() ?? "").ToList();
                if (d.TryGetValue("decoys", out var decoys) && decoys.ValueKind == JsonValueKind.Array)
                    chips.AddRange(decoys.EnumerateArray().Select(x => x.GetString() ?? ""));
                card["chips"] = Shuffle(chips);
                break;
        }
        return card;
    }

    private static string Norm(string s) => new string((s ?? "").Where(ch => !char.IsWhiteSpace(ch)).ToArray());

    // Answer shapes:
    //   multiple-choice   { "index": 1 }
    //   true-false        { "value": true }
    //   matching          { "pairs": [ { "item": "int", "answer": "67" }, ... ] }
    //   fill / drag       { "answers": [ "for", "<=" ] }
    private static (bool correct, string[] wrongItems, int[] wrongBlanks) Grade(DeckCard c, JsonElement a)
    {
        var none1 = Array.Empty<string>();
        var none2 = Array.Empty<int>();
        try
        {
            var d = Read(c);
            switch (c.Type)
            {
                case "multiple-choice":
                    return (a.GetProperty("index").GetInt32() == d["correct"].GetInt32(), none1, none2);

                case "true-false":
                    return (a.GetProperty("value").GetBoolean() == d["answer"].GetBoolean(), none1, none2);

                case "matching":
                {
                    var truth = d["pairs"].EnumerateArray().ToDictionary(
                        p => p.GetProperty("item").GetString() ?? "",
                        p => p.GetProperty("answer").GetString() ?? "");
                    var wrong = new List<string>();
                    var seen = new HashSet<string>();
                    foreach (var g in a.GetProperty("pairs").EnumerateArray())
                    {
                        var item = g.GetProperty("item").GetString() ?? "";
                        var ans = g.GetProperty("answer").GetString() ?? "";
                        seen.Add(item);
                        if (!truth.TryGetValue(item, out var t) || t != ans) wrong.Add(item);
                    }
                    foreach (var item in truth.Keys)
                        if (!seen.Contains(item)) wrong.Add(item);   // an unpaired item counts as wrong
                    return (wrong.Count == 0, wrong.ToArray(), none2);
                }

                case "fill-blank-code":
                case "drag-drop-code":
                {
                    var truth = d["answers"].EnumerateArray().Select(x => x.GetString() ?? "").ToList();
                    var given = a.GetProperty("answers").EnumerateArray().Select(x => x.GetString() ?? "").ToList();
                    var wrong = new List<int>();
                    for (var i = 0; i < truth.Count; i++)
                        if (i >= given.Count || Norm(given[i]) != Norm(truth[i])) wrong.Add(i);
                    return (wrong.Count == 0, none1, wrong.ToArray());
                }
            }
        }
        catch (Exception ex) when (ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException)
        {
            // a broken answer from the browser counts as wrong
        }
        return (false, none1, none2);
    }
}