namespace SanalMezat.Core.Announcing;

/// <summary>
/// Voice output for the announcer. The game ships with an OS text-to-speech implementation
/// (free, no API key). A cloud voice such as ElevenLabs can be added later by implementing
/// this interface; its API key must come from an environment variable or user-secrets.
/// </summary>
public interface ISpeechService
{
    bool IsAvailable { get; }
    bool IsSpeaking { get; }
    void Speak(string text);
    void StopAll();
}

/// <summary>Used when no voice is available; the on-screen captions still work.</summary>
public sealed class SilentSpeechService : ISpeechService
{
    public bool IsAvailable => false;
    public bool IsSpeaking => false;
    public void Speak(string text) { }
    public void StopAll() { }
}
