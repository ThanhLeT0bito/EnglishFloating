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
        var work = history.Where(a => a.Mode is not ("read" or "retell-listen")).ToArray();
        var foundation = work.Where(a => FoundationSession.Modes.Contains(a.Mode)).ToArray();
        if (foundation.Length > 0 && foundation.Length == work.Length)
        {
            int count = foundation.GroupBy(a => a.Mode).Count(g => g.MaxBy(a => a.StartedUtc)!.SubmittedUtc != null);
            return $"Foundation {count}/{FoundationSession.Modes.Count}";
        }
        if (work.Any(a => a.SubmittedUtc == null)) return "In progress";
        if (work.Length > 0) return "Submitted";
        return history.Any() ? "Seen" : "New";
    }
}
