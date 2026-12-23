namespace PteFloatingSentence.Core.Pte;

public record Finding(string IdeaId, string Status, string Evidence, string HintVi);
public record Review(Finding[] Ideas, string[] Grammar, string[] Vocabulary, string Rewrite);
