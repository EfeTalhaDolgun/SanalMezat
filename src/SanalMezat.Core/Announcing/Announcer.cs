using System.Text.RegularExpressions;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;

namespace SanalMezat.Core.Announcing;

/// <summary>
/// Turns game notifications into short spoken lines for the game's announcer voice.
/// Chat text is never spoken: only game events (with already-filtered names) and text the
/// host typed. Bid lines collapse to the latest, gift thanks have a cooldown (no gift-begging
/// loops), and the queue is bounded so speech never lags far behind the game.
/// </summary>
public sealed partial class Announcer
{
    private sealed record Line(string Text, bool IsBid);

    private readonly LinkedList<Line> _pending = new();
    private readonly TimeSpan _giftThanksCooldown;
    private readonly int _maxPending;
    private DateTimeOffset _lastGiftThanks = DateTimeOffset.MinValue;
    private bool _muted;

    public Announcer(TimeSpan? giftThanksCooldown = null, int maxPending = 6)
    {
        _giftThanksCooldown = giftThanksCooldown ?? TimeSpan.FromSeconds(15);
        _maxPending = maxPending;
    }

    /// <summary>Host's kill switch: muting drops everything pending and ignores new lines.</summary>
    public bool Muted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (value)
                _pending.Clear();
        }
    }

    public int PendingCount => _pending.Count;

    public void Enqueue(GameNotification notification, DateTimeOffset now)
    {
        var text = notification switch
        {
            AuctionStarted s => StartLine(s),
            BidAccepted b => b.Extended
                ? $"{Speakable(b.DisplayName)} son saniyede {b.Amount} dedi! Süre uzadı."
                : $"{Speakable(b.DisplayName)}, {b.Amount} Altın!",
            AuctionEnded { Winner: { } w } e => $"{Speakable(e.Item.Name)}, {w.Amount} Altın ile {Speakable(w.DisplayName)} kazandı! Tebrikler!",
            AuctionEnded e => $"{Speakable(e.Item.Name)} için teklif gelmedi.",
            AuctionCancelled => "Bu tur iptal edildi. Kimseden Altın kesilmedi.",
            AuctionVoided => "Teknik bir sorun nedeniyle bu tur geçersiz sayıldı. Kimseden Altın kesilmedi.",
            GamePaused => "Kısa bir ara veriyoruz.",
            GameResumed => "Devam ediyoruz!",
            BonusGranted { PlayerCount: > 0 } bonus => $"Bonus zamanı! Teklif veren {bonus.PlayerCount} oyuncuya {bonus.Amount} Altın!",
            QuestCompleted q => $"{Speakable(q.DisplayName)} günlük görevi tamamladı: {q.QuestTitle}!",
            AchievementUnlocked a => $"{Speakable(a.DisplayName)} yeni bir başarım kazandı: {a.Title}!",
            GiftReceived g => GiftLine(g, now),
            TeamBattleEnded { WinningTeam: { } team, RewardedPlayers: > 0 } t =>
                $"Takım savaşını {TeamNames.Of(team)} kazandı! Teklif veren {t.RewardedPlayers} takım üyesine {t.BonusPerPlayer} Altın bonus!",
            TeamBattleEnded { WinningTeam: { } team } => $"Takım savaşını {TeamNames.Of(team)} kazandı!",
            PollOpened => "Oylama başladı! Sıradaki eşyayı siz seçin. Ünlem oy ve numarasını yazın.",
            PollClosed p => $"Oylama bitti. Sıradaki eşya: {Speakable(p.Winner.Name)}.",
            _ => null, // rejected bids, balances, inventories, host text (spoken via SayHost only)
        };

        if (text is not null)
            Add(new Line(text, IsBid: notification is BidAccepted));
    }

    /// <summary>Speaks text the host typed in the panel, as written.</summary>
    public void SayHost(string text)
    {
        if (!string.IsNullOrWhiteSpace(text))
            Add(new Line(text.Trim(), IsBid: false));
    }

    public bool TryDequeue(out string text)
    {
        if (_pending.First is { } first)
        {
            _pending.RemoveFirst();
            text = first.Value.Text;
            return true;
        }
        text = "";
        return false;
    }

    private void Add(Line line)
    {
        if (_muted)
            return;
        if (line.IsBid)
        {
            for (var node = _pending.First; node is not null;)
            {
                var next = node.Next;
                if (node.Value.IsBid)
                    _pending.Remove(node);
                node = next;
            }
        }
        _pending.AddLast(line);
        while (_pending.Count > _maxPending)
            _pending.RemoveFirst();
    }

    private string? GiftLine(GiftReceived gift, DateTimeOffset now)
    {
        if (now - _lastGiftThanks < _giftThanksCooldown)
            return null;
        _lastGiftThanks = now;
        return $"{Speakable(gift.DisplayName)}, teşekkürler!";
    }

    private static string StartLine(AuctionStarted s)
    {
        var (price, _) = AuctionModes.Shape(s.Mode, s.Item.StartingPrice, s.Item.Duration);
        return $"{AuctionModes.DisplayName(s.Mode)} başladı! {RarityTable.DisplayName(s.Item.Rarity)} bir eşya: " +
               $"{Speakable(s.Item.Name)}. {s.Item.Story} Başlangıç fiyatı {price} Altın.";
    }

    /// <summary>"kartal_34" → "kartal 34", "Taç «Buz Tacı»" → "Taç, Buz Tacı".</summary>
    internal static string Speakable(string text)
    {
        var cleaned = text.Replace(" «", ", ").Replace("«", "").Replace("»", "").TrimStart('@');
        return Separators().Replace(cleaned, " ").Trim();
    }

    [GeneratedRegex(@"[_\.\-]+")]
    private static partial Regex Separators();
}
