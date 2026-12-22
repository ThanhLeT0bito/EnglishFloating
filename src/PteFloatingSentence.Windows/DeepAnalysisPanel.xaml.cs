using System.Windows;
using PteFloatingSentence.Core;
using PteFloatingSentence.Windows.Infrastructure;

namespace PteFloatingSentence.Windows;

public partial class DeepAnalysisPanel : System.Windows.Controls.UserControl
{
    private AiWritingCoach? _coach;
    private Func<WritingExplanationLanguage>? _language;
    private WritingSession? _session;
    private WritingFeedback? _feedback;
    private CancellationTokenSource? _cancellation;

    public DeepAnalysisPanel()
    {
        InitializeComponent();
        Visibility = Visibility.Collapsed;
    }

    internal void SetCoach(IWritingCoach? coach, Func<WritingExplanationLanguage> language)
    {
        Update(null);
        _coach = coach as AiWritingCoach;
        _language = language;
    }

    internal void Update(WritingSession? session)
    {
        _session = session;
        var feedback = session?.State == WritingSessionState.Reviewed ? session.Feedback : null;
        if (!ReferenceEquals(feedback, _feedback))
        {
            _cancellation?.Cancel();
            _cancellation = null;
            Analyze.IsEnabled = true;
            AnalysisText.Text = "";
            _feedback = feedback;
        }
        Visibility = _coach != null && feedback != null ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (_coach == null || _language == null || _feedback == null || _session?.Prompt == null || _cancellation != null)
            return;
        using var source = new CancellationTokenSource();
        _cancellation = source;
        Analyze.IsEnabled = false;
        AnalysisText.Text = "Analyzing…";
        try
        {
            var text = await _coach.AnalyzeAsync(_session.Prompt, _session.LastAnswer ?? "", _feedback, _language(), source.Token);
            if (!source.IsCancellationRequested) AnalysisText.Text = text;
        }
        catch (OperationCanceledException) { }
        catch (InvalidOperationException ex)
        {
            if (!source.IsCancellationRequested) AnalysisText.Text = ex.Message;
        }
        finally
        {
            if (_cancellation == source)
            {
                _cancellation = null;
                Analyze.IsEnabled = true;
            }
        }
    }
}
