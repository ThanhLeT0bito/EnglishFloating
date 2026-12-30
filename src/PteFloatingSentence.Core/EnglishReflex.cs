namespace PteFloatingSentence.Core;

public sealed record ReflexPrompt(string Topic, string Cue, string Vietnamese, string Goal, string Short, IReadOnlyList<string> Phrases)
{
    public string Polite => string.Join(" ", Phrases);
}

public static class EnglishReflex
{
    private static readonly ReflexPrompt[] Prompts =
    [
        new("Clarify a request", "Could you handle this today?",
            "Hỏi lại phần nào cần làm trước.", "Ask which part to do first.",
            "What should I do first?", ["Could you clarify", "which part", "I should tackle first?"]),
        new("Move a meeting", "Can we meet at two?",
            "Bạn bận lúc hai giờ. Đề xuất ba giờ.", "Say you are busy at two and suggest three.",
            "I'm busy at two. How about three?", ["I'm afraid", "I have a conflict at two.", "Would three work for you?"]),
        new("Give an update", "How is the release going?",
            "Đã thử xong. Báo là chiều nay sẽ phát hành.", "Confirm testing is done and give this afternoon's release time.",
            "Testing is done. We'll release at four.", ["We've finished testing", "and plan to release", "at four this afternoon."]),
        new("Ask for help", "Is anything blocking you?",
            "Bạn chưa có quyền xem báo cáo. Nhờ cấp quyền.", "Explain that you cannot open the report and ask for access.",
            "I can't open the report. Can you give me access?", ["I can't open", "the report yet.", "Could you grant me access?"]),
        new("Disagree politely", "Let's skip the final check.",
            "Nêu rủi ro và đề nghị kiểm tra nhanh.", "Mention a risk and suggest a quick check.",
            "We might miss a bug. Let's do a quick check.", ["I'm concerned", "we might miss a bug.", "Could we run a quick check first?"]),
        new("Confirm a deadline", "Can you send me the draft by Friday?",
            "Xác nhận hạn thứ Sáu và hỏi giờ cụ thể.", "Accept Friday and ask what time the draft is needed.",
            "Friday works. What time do you need it?", ["Friday works for me.", "Could you let me know", "what time you need the draft?"])
    ];

    public static IReadOnlyList<ReflexPrompt> Round(DateOnly day, int round)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(round);
        int start = day.DayNumber % Prompts.Length + round % 2 * 3;
        return Enumerable.Range(0, 3).Select(i => Prompts[(start + i) % Prompts.Length]).ToArray();
    }
}
