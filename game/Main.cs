using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Core.Moderation;
using SanalMezat.Persistence;
using SanalMezat.Simulation;

namespace SanalMezat.Game;

/// <summary>
/// The stream screen (what viewers see). Mechanics-first; visual design comes later.
/// Host controls live in <see cref="HostPanel"/>, a separate window that is not captured.
/// </summary>
public partial class Main : Control
{
    private const string LocalUser = "sen";
    private const string BlocklistPath = "res://moderation/blocklist.txt";
    private const int MaxLogLines = 12;
    private static readonly TimeSpan Intermission = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan HostMessageDuration = TimeSpan.FromSeconds(12);

    // StartingPrice and Duration are overridden per item by its rarity and the round mode.
    private static readonly AuctionRules Rules = new(
        StartingPrice: 100,
        MinIncrement: 50,
        Duration: TimeSpan.FromSeconds(30),
        AntiSnipeWindow: TimeSpan.FromSeconds(5),
        AntiSnipeExtension: TimeSpan.FromSeconds(10),
        BidCooldown: TimeSpan.FromSeconds(3));

    private readonly ConcurrentQueue<LiveEvent> _incoming = new();
    private readonly Queue<string> _log = new();

    private const int LeaderboardSize = 5;

    private SqliteGameStore _store = null!;
    private GoldLedger _ledger = null!;
    private GameSession _session = null!;
    private SimulatedLiveEventSource _source = null!;
    private ItemGenerator _items = null!;
    private HostPanel _panel = null!;

    private AuctionItem? _nextItem;
    private AuctionMode _nextMode = AuctionMode.Normal;
    private AuctionMode _currentMode = AuctionMode.Normal;
    private DateTimeOffset? _nextAuctionAt;
    private DateTimeOffset? _pausedAt;
    private DateTimeOffset _hostMessageUntil;

    private Label _modeLabel = null!;
    private Label _rarityLabel = null!;
    private Label _itemLabel = null!;
    private Label _storyLabel = null!;
    private Label _bidLabel = null!;
    private Label _timerLabel = null!;
    private Label _minimumLabel = null!;
    private Label _logLabel = null!;
    private Label _leaderboardLabel = null!;
    private PanelContainer _hostBox = null!;
    private Label _hostLabel = null!;
    private Label _pausedLabel = null!;

    public override void _Ready()
    {
        BuildUi();

        // user:// = %APPDATA%\Godot\app_userdata\Sanal Mezat on Windows
        var databasePath = System.IO.Path.Combine(OS.GetUserDataDir(), "sanalmezat.db");
        _store = new SqliteGameStore(databasePath);
        GD.Print($"VeritabanÄ±: {databasePath}");

        _ledger = new GoldLedger(startingBalance: 1000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, LoadFilter(), new EconomyOptions(DailyBonus: 200));
        _items = new ItemGenerator(seed: System.Environment.TickCount, existingNames: _store.GetUsedItemNames());

        _source = new SimulatedLiveEventSource(seed: System.Environment.TickCount, interval: TimeSpan.FromMilliseconds(1500));
        _source.CrowdEnabled = false; // start quiet so the local tester can bid
        _source.EventReceived += e => _incoming.Enqueue(e); // may be raised off the main thread
        _ = _source.StartAsync();

        CreateHostPanel();
        RefreshLeaderboard();
        PreviewNextItem(DateTimeOffset.UtcNow);
    }

    public override void _ExitTree()
    {
        _source.StopAsync().GetAwaiter().GetResult();
        _store.Dispose();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Keycode: Key.F1 })
            _panel.Show();
    }

    public override void _Process(double delta)
    {
        var now = DateTimeOffset.UtcNow;

        while (_incoming.TryDequeue(out var liveEvent))
            Present(_session.Handle(liveEvent, now));

        Present(_session.Tick(now));

        if (_pausedAt is null && _nextAuctionAt is { } startAt && now >= startAt)
            StartNextAuction(now);

        _hostBox.Visible = now < _hostMessageUntil;
        RefreshStatus(now);
    }

    // ---- Round flow -------------------------------------------------------------

    /// <summary>Every item is shown in full before its bidding opens.</summary>
    private void PreviewNextItem(DateTimeOffset now)
    {
        _nextItem ??= _items.Next();
        ShowItem(_nextItem, _nextMode, upcoming: true);
        _bidLabel.Text = "Teklifler birazdan aÃ§Ä±lÄ±yor";
        _minimumLabel.Text = "";
        _nextAuctionAt = now + Intermission;
    }

    private void StartNextAuction(DateTimeOffset now)
    {
        var item = _nextItem!;
        _nextItem = null;
        _nextAuctionAt = null;
        _currentMode = _nextMode;
        _nextMode = AuctionMode.Normal;
        Present(_session.StartAuction(item, now, _currentMode));
    }

    private bool InIntermission => _nextAuctionAt is not null;

    // ---- Host actions -----------------------------------------------------------

    private void CreateHostPanel()
    {
        _panel = new HostPanel();
        AddChild(_panel);
        _panel.MessageSubmitted += text => Present(_session.HostMessage(text));
        _panel.PauseToggled += TogglePause;
        _panel.CancelRequested += () => Present(_session.CancelAuction());
        _panel.NextModeChosen += ChooseNextMode;
        _panel.BonusRequested += amount => Present(_session.GrantBonus(amount));
        _panel.DeletePlayerRequested += name => Present(_session.DeletePlayerData(name));
        _panel.TestChatSubmitted += text =>
        {
            AddLog($"ğŸ’¬ @{LocalUser}: {text}");
            _source.InjectChat(LocalUser, text);
        };
        _panel.TestGiftRequested += () => _source.InjectGift(LocalUser, "Rose", 1);
        _panel.CrowdToggled += on => _source.CrowdEnabled = on;
    }

    private void TogglePause()
    {
        var now = DateTimeOffset.UtcNow;
        if (_session.IsPaused)
        {
            // Intermission countdown is frozen too.
            if (_pausedAt is { } pausedAt && _nextAuctionAt is { } startAt)
                _nextAuctionAt = startAt + (now - pausedAt);
            _pausedAt = null;
            Present(_session.Resume(now));
        }
        else
        {
            _pausedAt = now;
            Present(_session.Pause(now));
        }
    }

    private void ChooseNextMode(AuctionMode mode)
    {
        _nextMode = mode;
        if (mode != AuctionMode.Normal)
            AddLog($"ğŸ“¢ YayÄ±ncÄ± sÄ±radaki tur iÃ§in {AuctionModes.DisplayName(mode)} seÃ§ti!");
        if (InIntermission && _nextItem is not null)
            ShowItem(_nextItem, _nextMode, upcoming: true);
    }

    // ---- Presentation -----------------------------------------------------------

    private void Present(IReadOnlyList<GameNotification> notifications)
    {
        foreach (var note in notifications)
        {
            switch (note)
            {
                case AuctionStarted s:
                    ShowItem(s.Item, s.Mode, upcoming: false);
                    AddLog($"ğŸ”¨ {AuctionModes.DisplayName(s.Mode)} aÃ§Ä±ldÄ±: {s.Item.Name} ({RarityTable.DisplayName(s.Item.Rarity)})");
                    break;
                case BidAccepted b:
                    AddLog(b.Extended
                        ? $"â± @{b.DisplayName} son saniyede {b.Amount} verdi! SÃ¼re uzadÄ±."
                        : $"ğŸ’° @{b.DisplayName}: {b.Amount} AltÄ±n");
                    break;
                case BidRejected r when r.UserId == LocalUser:
                    AddLog($"âœ– Teklifin geÃ§ersiz: {Describe(r.Reason)}");
                    break;
                case GiftReceived g:
                    AddLog($"ğŸ @{g.DisplayName} {g.Count}x {g.GiftName} gÃ¶nderdi, teÅŸekkÃ¼rler!");
                    break;
                case AuctionEnded e:
                    AddLog(e.Winner is { } w
                        ? $"ğŸ† {e.Item.Name} â†’ @{w.DisplayName} ({w.Amount} AltÄ±n) koleksiyonuna ekledi!"
                        : $"â€” {e.Item.Name} iÃ§in teklif gelmedi.");
                    RefreshLeaderboard();
                    PreviewNextItem(DateTimeOffset.UtcNow);
                    break;
                case DailyBonusGranted d:
                    AddLog($"â˜€ @{d.DisplayName} gÃ¼nÃ¼n ilk teklifi iÃ§in +{d.Amount} AltÄ±n aldÄ±!");
                    break;
                case BalanceShown bal:
                    AddLog($"ğŸ’¼ @{bal.DisplayName}: {bal.Balance} AltÄ±n");
                    break;
                case InventoryShown inv:
                    AddLog(inv.ItemCount == 0
                        ? $"ğŸ’ @{inv.DisplayName} henÃ¼z eÅŸya kazanmadÄ±."
                        : $"ğŸ’ @{inv.DisplayName}: {inv.ItemCount} eÅŸya ({inv.LegendaryCount} Efsanevi) Â· son: {string.Join(", ", inv.RecentItems)}");
                    break;
                case PlayerDataDeleted del:
                    AddLog($"ğŸ—‘ {del.DisplayName} oyuncusunun verileri silindi.");
                    RefreshLeaderboard();
                    break;
                case PlayerDeletionBlocked blocked:
                    _panel.ShowNotice($"{blocked.DisplayName} ÅŸu an mezatta Ã¶nde. Tur bitince tekrar dene.");
                    break;
                case PlayerNotFound missing:
                    _panel.ShowNotice($"\"{missing.DisplayName}\" adÄ±nda/ID'sinde kayÄ±tlÄ± oyuncu yok.");
                    break;
                case PlayerNameAmbiguous many:
                    _panel.ShowNotice($"\"{many.DisplayName}\" adÄ±nÄ± {many.UserIds.Count} oyuncu kullanÄ±yor. " +
                                      $"Silmek iÃ§in ÅŸunlardan birini yaz: {string.Join(", ", many.UserIds.Select(id => GameSession.UserIdPrefix + id))}");
                    break;
                case AuctionCancelled c:
                    AddLog($"âœ– YayÄ±ncÄ± {c.Item.Name} turunu iptal etti. Kimseden AltÄ±n kesilmedi.");
                    PreviewNextItem(DateTimeOffset.UtcNow);
                    break;
                case HostAnnouncement h:
                    _hostLabel.Text = $"ğŸ“¢ Sunucu: {h.Text}";
                    _hostMessageUntil = DateTimeOffset.UtcNow + HostMessageDuration;
                    AddLog($"ğŸ“¢ Sunucu: {h.Text}");
                    break;
                case GamePaused:
                    AddLog("â¸ YayÄ±ncÄ± oyunu duraklattÄ±.");
                    break;
                case GameResumed:
                    AddLog("â–¶ YayÄ±ncÄ± oyunu devam ettirdi.");
                    break;
                case BonusGranted bonus:
                    AddLog(bonus.PlayerCount > 0
                        ? $"ğŸ‰ YayÄ±ncÄ± bonus verdi: teklif veren {bonus.PlayerCount} oyuncuya +{bonus.Amount} AltÄ±n!"
                        : "ğŸ‰ Bonus iÃ§in henÃ¼z teklif veren oyuncu yok.");
                    break;
            }
        }
    }

    /// <summary>Shows every property of an item (before bidding opens, and while it runs).</summary>
    private void ShowItem(AuctionItem item, AuctionMode mode, bool upcoming)
    {
        var (price, duration) = AuctionModes.Shape(mode, item.StartingPrice, item.Duration);
        _modeLabel.Text = (upcoming ? "SIRADAKÄ° Â· " : "") + AuctionModes.DisplayName(mode).ToUpperInvariant();
        _rarityLabel.Text = $"{RarityTable.DisplayName(item.Rarity).ToUpperInvariant()} Â· baÅŸlangÄ±Ã§ {price} AltÄ±n Â· {duration.TotalSeconds:0} sn";
        _rarityLabel.AddThemeColorOverride("font_color", RarityColor(item.Rarity));
        _itemLabel.Text = item.Name;
        _storyLabel.Text = item.Story;
    }

    private static Color RarityColor(Rarity rarity) => rarity switch
    {
        Rarity.Rare => new Color("4da3ff"),
        Rarity.Epic => new Color("b46bff"),
        Rarity.Legendary => new Color("ffb020"),
        _ => new Color("c8c8c8"),
    };

    private static string Describe(BidRejection reason) => reason switch
    {
        BidRejection.BelowMinimum => "minimum teklifin altÄ±nda",
        BidRejection.InsufficientGold => "yeterli AltÄ±n yok",
        BidRejection.Cooldown => "Ã§ok hÄ±zlÄ±, biraz bekle",
        BidRejection.AlreadyLeading => "zaten Ã¶ndesin",
        BidRejection.NotRunning => "ÅŸu an aÃ§Ä±k mezat yok",
        BidRejection.Paused => "oyun duraklatÄ±ldÄ±",
        _ => reason.ToString(),
    };

    private void RefreshStatus(DateTimeOffset now)
    {
        var paused = _session.IsPaused;
        _pausedLabel.Visible = paused;
        var auction = _session.Auctions.Current;
        var running = auction is { Status: AuctionStatus.Running };

        _panel.SetStatus(
            $"Durum: {(paused ? "â¸ DURAKLATILDI" : running ? "Mezat aÃ§Ä±k" : "Ara")} Â· " +
            $"SÄ±radaki tur: {AuctionModes.DisplayName(_nextMode)} Â· Senin bakiyen: {_ledger.GetBalance(LocalUser)} AltÄ±n",
            paused);

        if (!running)
        {
            var effectiveNow = _pausedAt ?? now;
            _timerLabel.Text = _nextAuctionAt is { } next
                ? $"Teklifler {Math.Max(0, (next - effectiveNow).TotalSeconds):0} sn iÃ§inde aÃ§Ä±lÄ±yor"
                : "";
            return;
        }

        _source.SetMinimumNextBid(auction!.MinimumNextBid);
        _bidLabel.Text = auction.HighestBid is { } bid
            ? $"En yÃ¼ksek: {bid.Amount} AltÄ±n â€” @{_session.DisplayNameOf(bid.UserId)}"
            : "HenÃ¼z teklif yok";
        var remaining = (paused ? auction.EndsAt - _pausedAt!.Value : auction.EndsAt - now).TotalSeconds;
        _timerLabel.Text = $"Kalan sÃ¼re: {Math.Max(0, remaining):0.0} sn";
        _minimumLabel.Text = $"Teklif vermek iÃ§in chat'e yaz: !{auction.MinimumNextBid}  Â·  !bakiye  Â·  !envanter";
    }

    /// <summary>Queries the store, so it runs only when the collection changes, not every frame.</summary>
    private void RefreshLeaderboard()
    {
        var top = _session.TopCollectors(LeaderboardSize);
        var lines = new List<string> { "ğŸ… Koleksiyon liderleri" };
        for (var i = 0; i < top.Count; i++)
            lines.Add($"{i + 1}. @{top[i].DisplayName} â€” {top[i].ItemCount} eÅŸya" +
                      (top[i].LegendaryCount > 0 ? $" ({top[i].LegendaryCount} Efsanevi)" : ""));
        if (top.Count == 0)
            lines.Add("HenÃ¼z kimse eÅŸya kazanmadÄ±.");
        _leaderboardLabel.Text = string.Join("\n", lines);
    }

    private void AddLog(string line)
    {
        GD.Print(line);
        _log.Enqueue(line);
        while (_log.Count > MaxLogLines)
            _log.Dequeue();
        _logLabel.Text = string.Join("\n", _log);
    }

    private static ContentFilter LoadFilter()
    {
        if (!FileAccess.FileExists(BlocklistPath))
        {
            GD.PushWarning($"{BlocklistPath} bulunamadÄ±; sadece link filtresi aktif.");
            return ContentFilter.Empty;
        }
        var text = FileAccess.GetFileAsString(BlocklistPath);
        return ContentFilter.FromLines(text.Split('\n'));
    }

    private void BuildUi()
    {
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 48);
        AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 20);
        margin.AddChild(column);

        _pausedLabel = MakeLabel(column, 48);
        _pausedLabel.Text = "â¸ Oyun kÄ±sa bir sÃ¼reliÄŸine duraklatÄ±ldÄ±";
        _pausedLabel.AddThemeColorOverride("font_color", new Color("ffcc33"));
        _pausedLabel.Visible = false;

        _modeLabel = MakeLabel(column, 30);
        _rarityLabel = MakeLabel(column, 30);
        _itemLabel = MakeLabel(column, 64);
        _storyLabel = MakeLabel(column, 30);
        _bidLabel = MakeLabel(column, 44);
        _timerLabel = MakeLabel(column, 44);
        _minimumLabel = MakeLabel(column, 36);

        _leaderboardLabel = MakeLabel(column, 28);

        _hostBox = new PanelContainer { Visible = false };
        column.AddChild(_hostBox);
        _hostLabel = MakeLabel(_hostBox, 38);

        _logLabel = MakeLabel(column, 30);
        _logLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        _logLabel.VerticalAlignment = VerticalAlignment.Bottom;

        var footer = MakeLabel(column, 22);
        footer.Text = "Bu tamamen Ã¼cretsiz bir sanal koleksiyon oyunudur. Oyun iÃ§i AltÄ±n ve eÅŸyalarÄ±n parasal deÄŸeri yoktur. " +
                      "TikTok hediyeleri oyun sonucunu etkilemez. YayÄ±n gerÃ§ek bir yayÄ±ncÄ± tarafÄ±ndan yÃ¶netilir ve AI oyun spikeri kullanÄ±lÄ±r.";
    }

    private static Label MakeLabel(Container parent, int fontSize)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        parent.AddChild(label);
        return label;
    }
}
