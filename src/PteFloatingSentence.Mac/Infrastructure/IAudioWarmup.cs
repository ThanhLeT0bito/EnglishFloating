namespace PteFloatingSentence.Windows.Infrastructure;

/// <summary>A player that can open its audio device ahead of the first sound (the Windows copy lives next to NAudio).</summary>
public interface IAudioWarmup
{
    /// <summary>Starts opening the audio device in the background. Safe to call often; never throws.</summary>
    void Warm();
}
