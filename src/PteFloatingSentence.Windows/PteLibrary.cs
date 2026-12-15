using PteFloatingSentence.Core.Pte;

namespace PteFloatingSentence.Windows;

public static class PteLibrary
{
    public static Passage[] Filter(IEnumerable<Passage> items, string? topic, string? level) =>
        items.GroupBy(p => p.Id).Select(g => g.MaxBy(p => p.Revision)!)
            .Where(p => (topic is null || topic == p.Topic) && (level is null || level == p.Level))
            .OrderBy(p => p.Topic).ThenBy(p => p.Title).ToArray();

    public static string Status(IEnumerable<Attempt> history)
    {
        var work = history.Where(a => a.Mode != "read").ToArray();
        if (work.Any(a => a.SubmittedUtc == null)) return "In progress";
        if (work.Length > 0) return "Submitted";
        return history.Any() ? "Seen" : "New";
    }
}
