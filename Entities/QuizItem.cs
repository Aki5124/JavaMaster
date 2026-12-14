namespace JavaMaster.Api.Entities;

public class QuizItem
{
    public int Id { get; set; }

    public int QuizId { get; set; }
    public Quiz? Quiz { get; set; }

    public int Position { get; set; }
    public string Type { get; set; } = "";
    public string Question { get; set; } = "";
    public int TimerSeconds { get; set; } = 30;
    public string Data { get; set; } = "{}";          // options, answers, pairs, code (JSON)
}