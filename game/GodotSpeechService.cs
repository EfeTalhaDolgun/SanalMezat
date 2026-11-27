using System.Linq;
using Godot;
using SanalMezat.Core.Announcing;

namespace SanalMezat.Game;

/// <summary>
/// Free announcer voice using the operating system's text-to-speech (on Windows: the
/// Turkish "Microsoft Tolga" voice). Needs audio/general/text_to_speech=true in project settings.
/// </summary>
public sealed class GodotSpeechService : ISpeechService
{
    // TtsIsSpeaking can report false for a moment right after TtsSpeak, so a line counts as
    // "speaking" until the OS confirms it started and then finished (or a short grace period passes).
    private const ulong StartGraceMs = 800;

    private readonly string? _voiceId;
    private bool _awaitingStart;
    private ulong _spokeAtMs;

    public GodotSpeechService(float rate = 1.05f, int volume = 85)
    {
        Rate = rate;
        Volume = volume;
        _voiceId = DisplayServer.TtsGetVoicesForLanguage("tr").FirstOrDefault();
        if (_voiceId is null)
            GD.PushWarning("Türkçe TTS sesi bulunamadı; spiker sessiz, altyazılar çalışmaya devam eder. " +
                           "Windows: Ayarlar > Saat ve dil > Konuşma > Ses ekle > Türkçe.");
    }

    public float Rate { get; set; }
    public int Volume { get; set; }

    public bool IsAvailable => _voiceId is not null;

    public bool IsSpeaking
    {
        get
        {
            if (_voiceId is null)
                return false;
            var osSpeaking = DisplayServer.TtsIsSpeaking();
            if (_awaitingStart)
            {
                if (osSpeaking)
                    _awaitingStart = false;
                else if (Time.GetTicksMsec() - _spokeAtMs < StartGraceMs)
                    return true;
                else
                    _awaitingStart = false;
            }
            return osSpeaking;
        }
    }

    public void Speak(string text)
    {
        if (_voiceId is null || string.IsNullOrWhiteSpace(text))
            return;
        DisplayServer.TtsSpeak(text, _voiceId, Volume, pitch: 1.0f, rate: Rate);
        _awaitingStart = true;
        _spokeAtMs = Time.GetTicksMsec();
    }

    public void StopAll()
    {
        if (_voiceId is not null)
            DisplayServer.TtsStop();
        _awaitingStart = false;
    }
}
