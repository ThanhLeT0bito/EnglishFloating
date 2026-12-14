namespace PteFloatingSentence.Core.Tests;

[TestClass]
public sealed class LiveTranscriptTests
{
    private static TranscriptWord W(string t, double s, int spk = 0) => new(t, s, s + 0.3, spk);

    private static TranscriptResult Words(int count, Func<int, string> text) =>
        new(TranscriptSource.Meeting, true, Enumerable.Range(0, count).Select(i => W(text(i), i * 0.3)).ToList());

    private static TranscriptResult Say(TranscriptSource src, bool final, double at, string text) =>
        new(src, final, text.Split(' ').Select((t, i) => W(t, at + i * 0.3)).ToList());

    [TestMethod]
    public void MicEcho_OfMeetingAudio_IsDropped()
    {
        var b = new TranscriptBuilder();
        b.Apply(Say(TranscriptSource.Meeting, true, 10, "You're sweeping the floor. You're making your bed."));
        b.Apply(Say(TranscriptSource.Microphone, false, 10.4, "You're sweeping the floor."));
        b.Apply(Say(TranscriptSource.Microphone, true, 10.4, "you're sweeping the floor you're making your bed"));
        Assert.AreEqual(1, b.Lines.Count);
        Assert.AreEqual(TranscriptSource.Meeting, b.Lines[0].Source);
    }

    [TestMethod]
    public void MicSpeech_DifferentFromMeeting_IsKept()
    {
        var b = new TranscriptBuilder();
        b.Apply(Say(TranscriptSource.Meeting, true, 10, "Let's review the sprint backlog today."));
        b.Apply(Say(TranscriptSource.Microphone, true, 13, "Sure I finished the login ticket yesterday."));
        Assert.AreEqual(2, b.Lines.Count);
        Assert.AreEqual(TranscriptSource.Microphone, b.Lines[1].Source);
    }

    [TestMethod]
    public void LongMonologue_BreaksAfterSentenceEnd()
    {
        var b = new TranscriptBuilder();
        // 25 words, sentence ends at word 21 (index 20) → line 1 = 21 words, line 2 = 4 words.
        b.Apply(Words(25, i => i == 20 ? "end." : "word"));
        Assert.AreEqual(2, b.Lines.Count);
        Assert.IsTrue(b.Lines[0].Text.EndsWith("end."));
        Assert.AreEqual(4, b.Lines[1].Text.Split(' ').Length);
    }

    [TestMethod]
    public void ShortSentences_StayOnOneLine_AndNoPunctuation_BreaksAt40Words()
    {
        var b = new TranscriptBuilder();
        b.Apply(Words(15, i => i % 5 == 4 ? "stop." : "word"));
        Assert.AreEqual(1, b.Lines.Count);

        var c = new TranscriptBuilder();
        c.Apply(Words(50, _ => "word"));
        Assert.AreEqual(2, c.Lines.Count);
        Assert.AreEqual(40, c.Lines[0].Text.Split(' ').Length);
    }

    [TestMethod]
    public void SameSpeaker_StaysOnOneLine()
    {
        var b = new TranscriptBuilder();
        b.Apply(new(TranscriptSource.Meeting, true, [W("Hello", 0), W("team.", 0.4)]));
        b.Apply(new(TranscriptSource.Meeting, true, [W("Let's", 1.0), W("start.", 1.3)]));

        Assert.AreEqual(1, b.Lines.Count);
        Assert.AreEqual("Hello team. Let's start.", b.Lines[0].Text);
        Assert.AreEqual("Speaker 1", b.Lines[0].Label);
    }

    [TestMethod]
    public void SpeakerChange_StartsNewLine()
    {
        var b = new TranscriptBuilder();
        b.Apply(new(TranscriptSource.Meeting, true, [W("Hi", 0, 0), W("there", 0.3, 1)]));

        Assert.AreEqual(2, b.Lines.Count);
        Assert.AreEqual("Speaker 2", b.Lines[1].Label);
    }

    [TestMethod]
    public void LongPause_StartsNewLine_WhenNoDiarization()
    {
        var b = new TranscriptBuilder(pauseBreakSeconds: 1.2);
        b.Apply(new(TranscriptSource.Meeting, true, [W("One", 0, -1), W("two", 3.0, -1)]));

        Assert.AreEqual(2, b.Lines.Count);
        Assert.AreEqual("Meeting", b.Lines[0].Label);
    }

    [TestMethod]
    public void Partial_IsReplacedByFinal()
    {
        var b = new TranscriptBuilder();
        b.Apply(new(TranscriptSource.Meeting, false, [W("Hel", 0)]));
        Assert.IsFalse(b.Lines.Single().IsFinal);

        b.Apply(new(TranscriptSource.Meeting, false, [W("Hello", 0), W("wor", 0.4)]));
        Assert.AreEqual("Hello wor", b.Lines.Single().Text);

        b.Apply(new(TranscriptSource.Meeting, true, [W("Hello", 0), W("world.", 0.4)]));
        var line = b.Lines.Single();
        Assert.IsTrue(line.IsFinal);
        Assert.AreEqual("Hello world.", line.Text);
    }

    [TestMethod]
    public void Sources_AreSeparateLines_AndMicIsLabelled()
    {
        var b = new TranscriptBuilder();
        b.Apply(new(TranscriptSource.Meeting, true, [W("Remote", 0)]));
        b.Apply(new(TranscriptSource.Microphone, true, [W("Local", 0.2)]));
        b.Apply(new(TranscriptSource.Meeting, true, [W("again", 0.5)]));

        CollectionAssert.AreEqual(
            new[] { "Remote", "Local", "again" },
            b.Lines.Select(l => l.Text).ToArray());
        Assert.AreEqual("Room/Me", b.Lines[1].Label);
    }

    [TestMethod]
    public void ToPlainText_HasTimestampsAndLabels()
    {
        var b = new TranscriptBuilder();
        b.Apply(new(TranscriptSource.Meeting, true, [W("Hi.", 65)]));
        Assert.AreEqual("[00:01:05] Speaker 1: Hi." + Environment.NewLine, b.ToPlainText(true));
    }

    [TestMethod]
    public void Deepgram_ParsesWordsSpeakerAndChannel()
    {
        const string json = """
            {"type":"Results","channel_index":[1,2],"is_final":true,
             "channel":{"alternatives":[{"transcript":"hello world","words":[
               {"word":"hello","punctuated_word":"Hello","start":0.1,"end":0.4,"speaker":0},
               {"word":"world","start":0.5,"end":0.9,"speaker":1}]}]}}
            """;
        var r = DeepgramResponseParser.Parse(json)!;

        Assert.AreEqual(TranscriptSource.Microphone, r.Source);
        Assert.IsTrue(r.IsFinal);
        Assert.AreEqual("Hello", r.Words[0].Text);
        Assert.AreEqual("world", r.Words[1].Text);
        Assert.AreEqual(1, r.Words[1].Speaker);
    }

    [TestMethod]
    public void Deepgram_IgnoresNonResultsAndBadJson()
    {
        Assert.IsNull(DeepgramResponseParser.Parse("""{"type":"Metadata"}"""));
        Assert.IsNull(DeepgramResponseParser.Parse("not json"));
    }
}

[TestClass]
public sealed class TranscriptRecordingRulesTests
{
    [TestMethod]
    public void NormalizeName_TrimsCollapsesAndFallsBack()
    {
        Assert.AreEqual("Daily sync", TranscriptRecordingRules.NormalizeName("  Daily \t  sync ", "x"));
        Assert.AreEqual("x", TranscriptRecordingRules.NormalizeName("   ", "x"));
        Assert.AreEqual(TranscriptRecordingRules.MaxNameLength,
            TranscriptRecordingRules.NormalizeName(new string('a', 200), "x").Length);
    }

    [TestMethod]
    public void ToFileName_ReplacesInvalidChars()
    {
        Assert.AreEqual("a_b_c.txt", TranscriptRecordingRules.ToFileName("a/b:c"));
        Assert.AreEqual("transcript.txt", TranscriptRecordingRules.ToFileName(" . "));
    }

    [TestMethod]
    public void Options_DefaultIsSystemAudioOnly_AndNormalizeClampsFont()
    {
        Assert.IsFalse(LiveTranscriptOptions.Default.IncludeMicrophone);
        Assert.AreEqual(40, new LiveTranscriptOptions(FontSize: 99).Normalize().FontSize);
        Assert.IsNull(new LiveTranscriptOptions(MeetingDeviceId: " ").Normalize().MeetingDeviceId);
    }

    [TestMethod]
    public void ToPlainText_IncludesNameAndLines()
    {
        var rec = new TranscriptRecording(Guid.NewGuid(), "Standup", DateTimeOffset.Now, 90,
            [new TranscriptLine(TranscriptSource.Meeting, 0, "Hello all.", 5, 6, true)]);
        var text = TranscriptRecordingRules.ToPlainText(rec);
        StringAssert.StartsWith(text, "Standup");
        StringAssert.Contains(text, "[00:00:05] Speaker 1: Hello all.");
    }
}

[TestClass]
public sealed class ConversationRulesTests
{
    [TestMethod]
    public void CleanUtterance_DropsNoise()
    {
        Assert.IsNull(ConversationRules.CleanUtterance("  . "));
        Assert.AreEqual("I think so", ConversationRules.CleanUtterance(" I  think\tso "));
    }

    [TestMethod]
    public void SelectHistory_KeepsOpeningAndRecentDialogueWithoutCoaching()
    {
        var turns = Enumerable.Range(0, 60)
            .Select(i => new ConversationTurn(i % 2 == 0 ? ConversationRole.Assistant : ConversationRole.User, $"t{i}", "hint", "note"))
            .ToList();
        var selected = ConversationRules.SelectHistory(turns);
        CollectionAssert.AreEqual(turns.Take(2).Concat(turns.TakeLast(ConversationRules.HistoryTurns - 2))
            .Select(t => t.Text).ToArray(), selected.Select(t => t.Text).ToArray());
        Assert.IsTrue(selected.All(t => t.BetterWay is null && t.Note is null));
        Assert.AreEqual(0, ConversationRules.SelectHistory([]).Count);
        Assert.AreEqual(1, ConversationRules.SelectHistory(turns.Take(1).ToArray()).Count);
    }

    [TestMethod]
    public void SelectHistory_BoundsLongDialogueAndKeepsLatestQuestion()
    {
        var longTurn = new ConversationTurn(ConversationRole.Assistant, new string('a', 15000) + " Ready?");
        var selected = ConversationRules.SelectHistory([longTurn, longTurn, longTurn]);
        Assert.IsTrue(selected.Sum(t => t.Text.Length) <= ConversationRules.HistoryCharacters);
        StringAssert.EndsWith(selected.Last().Text, "Ready?");
    }

    [TestMethod]
    public void NormalizeLevel_DefaultsToB2() =>
        Assert.AreEqual("B2", ConversationRules.NormalizeLevel("zz"));

    [TestMethod]
    public void Record_ToPlainText_IncludesFeedback()
    {
        var rec = new ConversationRecord(Guid.NewGuid(), "Interview", "Job interview", "B2", DateTimeOffset.Now,
            [new(ConversationRole.Assistant, "Tell me about you."), new(ConversationRole.User, "I am dev", "I'm a developer.", "Use 'a'.")]);
        var text = rec.ToPlainText();
        StringAssert.Contains(text, "AI: Tell me about you.");
        StringAssert.Contains(text, "Better: I'm a developer.");
    }
}
