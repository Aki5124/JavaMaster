namespace JavaMaster.Api.Entities;

public class Quiz
{
    public int Id { get; set; }

    public int OwnerUserId { get; set; }
    public User? Owner { get; set; }

    public string Name { get; set; } = "";
    public int CoverNumber { get; set; }              // 1 to 6
    public string Share { get; set; } = "public";     // "public" or "private"

    public string Status { get; set; } = "dr";        // dr, sch, live, fin
    public string Code { get; set; } = "";            // 6 digits, students enter this
    public DateTime? ScheduledAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public bool IsArchived { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<QuizItem> Items { get; set; } = new();
}