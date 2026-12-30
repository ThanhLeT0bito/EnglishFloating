using Avalonia.Controls;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows;
using PteFloatingSentence.Windows.Infrastructure;
using static PteFloatingSentence.Mac.SettingsUi;

namespace PteFloatingSentence.Mac;

/// <summary>Optional longer explanation of a reviewed Writing answer. Sends nothing until the learner asks.</summary>
internal sealed class DeepAnalysisPanel : UserControl
{
    private readonly AiWritingCoach? _coach;
    private readonly Func<WritingExplanationLanguage> _language;
    private readonly Button _analyze;
    private readonly TextBlock _text = Copy("", 13);
    private WritingSession? _session;
    private WritingFeedback? _feedback;
    private CancellationTokenSource? _request;

    public DeepAnalysisPanel(IWritingCoach coach, Func<WritingExplanationLanguage> language)
    {
        _coach = coach as AiWritingCoach;
        _language = language;
        _analyze = Command("Deep Analysis", () => _ = AnalyzeAsync());
        ToolTip.SetTip(_analyze, "Send this answer for additional AI analysis. Uses the selected model and may incur charges.");
        HideWhenEmpty(_text);
        _text.LineHeight = 21;
        Content = Column(Left(_analyze), new ScrollViewer { MaxHeight = 260, Content = _text });
        IsVisible = false;
    }

    /// <summary>Follows the session. An analysis belongs to one review and is dropped when that review is replaced.</summary>
    public void Update(WritingSession? session)
    {
        _session = session;
        var feedback = session?.State == WritingSessionState.Reviewed ? session.Feedback : null;
        if (!ReferenceEquals(feedback, _feedback))
        {
            _request?.Cancel();
            _request = null;
            _analyze.IsEnabled = true;
            _text.Text = "";
            _feedback = feedback;
        }
        IsVisible = _coach != null && feedback != null;
    }

    private async Task AnalyzeAsync()
    {
        if (_coach == null || _feedback == null || _session?.Prompt is not { } prompt || _request != null) return;
        using var request = new CancellationTokenSource();
        _request = request;
        _analyze.IsEnabled = false;
        _text.Text = "Analyzing…";
        try
        {
            var text = await _coach.AnalyzeAsync(prompt, _session.LastAnswer ?? "", _feedback, _language(), request.Token);
            if (_request == request) _text.Text = text;
        }
        catch (Exception error)
        {
            if (_request == request)
                _text.Text = error is InvalidOperationException ? error.Message : "Analysis unavailable. Please try again.";
        }
        finally
        {
            if (_request == request)
            {
                _request = null;
                _analyze.IsEnabled = true;
            }
        }
    }
}
