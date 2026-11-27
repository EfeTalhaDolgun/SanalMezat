using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SanalMezat.Core.Announcing;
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
    private static readonly string LocalUserId = TestPlayers.IdFor(LocalUser);
    private const string BlocklistPath = "res://moderation/blocklist.txt";
    private const int MaxLogLines = 6; // the item card takes most of the screen
    private static readonly TimeSpan PreviewLength = TimeSpan.FromSeconds(5);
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
    private const int BackupsKept = 10;

    private DatabaseLock? _databaseLock;
    private SqliteGameStore _store = null!;
    private GoldLedger _ledger = null!;
    private GameSession _session = null!;
    private SimulatedLiveEventSource _source = null!;
    private ItemGenerator _items = null!;
    private HostPanel _panel = null!;
    private readonly Announcer _announcer = new();
    private ISpeechService _speech = new SilentSpeechService();
    private DateTimeOffset _captionUntil;

    private AuctionItem? _nextItem;
    private AuctionMode _nextMode = AuctionMode.Normal;
    private AuctionMode _currentMode = AuctionMode.Normal;
    private readonly Intermission _intermission = new(PreviewLength);
    private DateTimeOffset? _pausedAt;
    private DateTimeOffset _hostMessageUntil;

    private Label _modeLabel = null!;
    private ItemCard _card = null!;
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
    private Label _captionLabel = null!;
    private Label _pollLabel = null!;
    private PollOpened? _openPoll;
    private static readonly TimeSpan HostAwayTimeout = TimeSpan.FromMinutes(15);
    private HostPresence _presence = null!;
    private bool _autoPaused;
    private static readonly TimeSpan ErrorNoticeInterval = TimeSpan.FromSeconds(10);
    private DateTimeOffset _lastErrorShownAt = DateTimeOffset.MinValue;
    private static readonly TimeSpan PollDuration = TimeSpan.FromSeconds(20);

    public override void _Ready()
    {
        // Artwork checks only (no database, no rounds): "-- --galeri" icons, "-- --kartlar" rarity cards.
        if (OS.GetCmdlineUserArgs().Contains("--galeri"))
        {
            AddChild(new IconGallery());
            return;
        }
        if (OS.GetCmdlineUserArgs().Contains("--kartlar"))
        {
            AddChild(IconGallery.RarityCards());
            return;
        }

        // Errors on background threads (live event source) are logged too, never lost.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception e)
                LogError(e);
        };
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogError(args.Exception);
            args.SetObserved();
        };

        // user:// = %APPDATA%\Godot\app_userdata\Sanal Mezat on Windows
        var databasePath = System.IO.Path.Combine(OS.GetUserDataDir(), "sanalmezat.db");

        // A second copy would run its own rounds on the same players: it must not touch anything.
        _databaseLock = DatabaseLock.TryAcquire(databasePath);
        if (_databaseLock is null)
        {
            GD.PushWarning("Sanal Mezat zaten açık; ikinci kopya kapatılıyor.");
            OS.Alert("Sanal Mezat zaten açık.\n\nAçık olan pencereyi kullan (görev çubuğuna bak). " +
                     "Aynı anda iki kopya çalışırsa aynı oyuncular üzerinde iki ayrı mezat döner.", "Sanal Mezat");
            GetTree().Quit();
            return;
        }

        BuildUi();
        _speech = new GodotSpeechService();

        var backupWarning = BackUpDatabase(databasePath);
        _store = new SqliteGameStore(databasePath);
        GD.Print($"Veritabanı: {databasePath}");

        _ledger = new GoldLedger(startingBalance: 1000, _store);
        _session = new GameSession(new AuctionHouse(_ledger), Rules, LoadFilter(), new EconomyOptions(DailyBonus: 200));
        // Test players never survive a restart, so a stream always starts with real viewers only.
        _session.DeleteTestData();
        _items = new ItemGenerator(seed: System.Environment.TickCount, existingNames: _store.GetUsedItemNames());

        _source = new SimulatedLiveEventSource(seed: System.Environment.TickCount, interval: TimeSpan.FromMilliseconds(1500));
        _source.CrowdEnabled = false; // start quiet so the local tester can bid
        _source.EventReceived += e => _incoming.Enqueue(e); // may be raised off the main thread
        _ = _source.StartAsync();

        _presence = new HostPresence(HostAwayTimeout, DateTimeOffset.UtcNow);
        CreateHostPanel();
        if (backupWarning is not null)
            _panel.ShowNotice(backupWarning);
        RefreshLeaderboard();
        PreviewNextItem(DateTimeOffset.UtcNow);
    }

    /// <summary>A copy per start (newest 10 kept), so a broken or wrongly edited database can be restored.</summary>
    private static string? BackUpDatabase(string databasePath)
    {
        var directory = System.IO.Path.Combine(OS.GetUserDataDir(), "yedekler");
        try
        {
            var backup = DatabaseBackup.Create(databasePath, directory, DateTimeOffset.Now, keep: BackupsKept);
            if (backup is not null)
                GD.Print($"Yedek: {backup}");
            return null;
        }
        catch (Exception e)
        {
            GD.PushWarning($"Veritabanı yedeği alınamadı: {e}");
            return $"⚠ Veritabanı yedeği alınamadı ({e.Message}). Oyun çalışır ama yedek klasörünü kontrol et: {directory}";
        }
    }

    public override void _ExitTree()
    {
        if (!IsStarted)
            return; // second copy that quit before starting
        _speech.StopAll();
        _source.StopAsync().GetAwaiter().GetResult();
        _store.Dispose();
        _databaseLock!.Dispose(); // last: the database is closed now
    }

    /// <summary>False only in a second copy that is quitting (see <see cref="DatabaseLock"/>).</summary>
    private bool IsStarted => _databaseLock is not null;

    public override void _UnhandledInput(InputEvent @event)
    {
        if (IsStarted && @event is InputEventKey { Pressed: true, Keycode: Key.F1 })
            _panel.Show();
    }

    public override void _Process(double delta)
    {
        if (!IsStarted)
            return;
        try
        {
            ProcessFrame(DateTimeOffset.UtcNow);
        }
        catch (Exception e)
        {
            OnUnexpectedError(e);
        }
    }

    private void ProcessFrame(DateTimeOffset now)
    {

        while (_incoming.TryDequeue(out var liveEvent))
            Present(_session.Handle(liveEvent, now));

        Present(_session.Tick(now));

        // The next round waits while viewers are still voting for its item.
        if (!_session.IsPollOpen && _intermission.IsDue(now))
            StartNextAuction(now);

        // Self-heal: if an error cut a round change short, there is neither a round nor a preview.
        if (!InIntermission && _session.Auctions.Current is not { Status: AuctionStatus.Running })
            PreviewNextItem(now);

        _hostBox.Visible = now < _hostMessageUntil;
        CheckHostPresence(now);
        SpeakNext(now);
        RefreshStatus(now);
    }

    /// <summary>
    /// Sizes both windows to the screen they open on: the 9:16 game window on the left, the host
    /// panel next to it. The game still renders at 1080×1920 and scales, so OBS output is unchanged.
    /// </summary>
    private void FitWindowsToScreen()
    {
        var screen = DisplayServer.WindowGetCurrentScreen();
        var usable = DisplayServer.ScreenGetUsableRect(screen);
        if (usable.Size.Y < 300)
            return; // headless or unknown screen

        const int margin = 24;
        const int titleBar = 40;
        var gameHeight = Math.Min(960, usable.Size.Y - 2 * margin - titleBar);
        var gameWindow = GetWindow();
        gameWindow.Size = new Vector2I(gameHeight * 9 / 16, gameHeight);
        gameWindow.Position = usable.Position + new Vector2I(margin, margin + titleBar);

        var panelWidth = Math.Min(560, usable.Size.X - gameWindow.Size.X - 3 * margin);
        _panel.Size = new Vector2I(panelWidth, gameHeight);
        _panel.Position = gameWindow.Position + new Vector2I(gameWindow.Size.X + margin, 0);
    }

    /// <summary>
    /// The stream must not die on one bad frame: the error goes to hatalar.log, the game pauses
    /// (so no round runs out unseen) and the host is told. Resuming stays manual.
    /// </summary>
    private void OnUnexpectedError(Exception e)
    {
        var now = DateTimeOffset.UtcNow;
        LogError(e);
        if (now - _lastErrorShownAt < ErrorNoticeInterval)
            return; // a repeating error must not flood the panel
        _lastErrorShownAt = now;
        try
        {
            if (!_session.IsPaused)
                TogglePause();
            _panel.ShowNotice($"⚠ Beklenmeyen hata, oyun duraklatıldı: {e.Message}\n" +
                              $"Ayrıntılar: {ErrorLogPath}. Sorun geçtiyse \"Devam et\"e bas.");
        }
        catch (Exception inner)
        {
            LogError(inner);
        }
    }

    private static string ErrorLogPath => System.IO.Path.Combine(OS.GetUserDataDir(), "hatalar.log");

    private static void LogError(Exception e)
    {
        GD.PushError(e.ToString());
        try
        {
            System.IO.File.AppendAllText(ErrorLogPath,
                $"[{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}] {e}{System.Environment.NewLine}{System.Environment.NewLine}");
        }
        catch
        {
            // Logging must never throw; Godot's own log still has the error.
        }
    }

    /// <summary>The stream never runs unattended: no host activity for 15 minutes pauses the game.</summary>
    private void CheckHostPresence(DateTimeOffset now)
    {
        if (_session.IsPaused)
            return;
        if (_presence.IsAway(now))
        {
            _autoPaused = true;
            TogglePause();
            _panel.ShowNotice("⏸ 15 dakikadır işlem yapılmadığı için oyun otomatik duraklatıldı. Dönünce \"Devam et\"e bas.");
        }
        else if (_presence.ShouldWarn(now))
        {
            _panel.ShowNotice("⚠ Birazdan otomatik duraklatılacak. Buradaysan \"Buradayım\"a bas.");
        }
    }

    /// <summary>One line at a time, so the announcer's queue rules (collapse, bound) stay effective.</summary>
    private void SpeakNext(DateTimeOffset now)
    {
        if (!_speech.IsSpeaking && _announcer.TryDequeue(out var line))
        {
            _speech.Speak(line);
            _captionLabel.Text = $"🎙 {line}";
            // Captions also cover the no-voice case; roughly reading speed.
            _captionUntil = now + TimeSpan.FromSeconds(Math.Clamp(line.Length / 14.0, 2.5, 9));
        }
        _captionLabel.Visible = now < _captionUntil || _speech.IsSpeaking;
    }

    // ---- Round flow -------------------------------------------------------------

    /// <summary>Every item is shown in full before its bidding opens.</summary>
    private void PreviewNextItem(DateTimeOffset now)
    {
        _nextItem ??= _items.Next();
        ShowItem(_nextItem, _nextMode, upcoming: true);
        _bidLabel.Text = "Teklifler birazdan açılıyor";
        _minimumLabel.Text = "";
        _intermission.Begin(now);
    }

    private void StartNextAuction(DateTimeOffset now)
    {
        var item = _nextItem!;
        _nextItem = null;
        _intermission.End();
        _currentMode = _nextMode;
        _nextMode = AuctionMode.Normal;
        Present(_session.StartAuction(item, now, _currentMode));
    }

    private bool InIntermission => _intermission.IsWaiting;

    // ---- Host actions -----------------------------------------------------------

    private void CreateHostPanel()
    {
        _panel = new HostPanel();
        AddChild(_panel);
        FitWindowsToScreen();
        _panel.MessageSubmitted += (text, speak) =>
        {
            Present(_session.HostMessage(text));
            if (speak)
                _announcer.SayHost(text); // host-typed text only; chat is never read aloud
        };
        _panel.AnnouncerMuteToggled += muted =>
        {
            _announcer.Muted = muted;
            if (muted)
                _speech.StopAll();
        };
        _panel.AnnouncerSkipRequested += () => _speech.StopAll();
        _panel.HostActivity += () => _presence.Touch(DateTimeOffset.UtcNow);
        _panel.PauseToggled += () =>
        {
            if (_autoPaused && _session.IsPaused)
                _panel.ShowNotice("");
            _autoPaused = false;
            TogglePause();
        };
        _panel.CancelRequested += () => Present(_session.CancelAuction());
        _panel.NextModeChosen += ChooseNextMode;
        _panel.BonusRequested += amount => Present(_session.GrantBonus(amount));
        _panel.PollRequested += () =>
        {
            if (_session.IsPollOpen)
            {
                _panel.ShowNotice("Zaten açık bir anket var.");
                return;
            }
            var options = new[] { _items.Next(), _items.Next(), _items.Next() };
            Present(_session.OpenPoll(options, DateTimeOffset.UtcNow, PollDuration));
        };
        _panel.DeletePlayerRequested += name => Present(_session.DeletePlayerData(name));
        _panel.DeleteTestDataRequested += () => Present(_session.DeleteTestData());
        _panel.TestChatSubmitted += text =>
        {
            AddLog($"💬 @{LocalUser}: {text}");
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
            _intermission.Resume(now); // the preview countdown is frozen too
            _pausedAt = null;
            Present(_session.Resume(now));
        }
        else
        {
            _pausedAt = now;
            _intermission.Pause(now);
            Present(_session.Pause(now));
        }
    }

    private void ChooseNextMode(AuctionMode mode)
    {
        _nextMode = mode;
        if (mode != AuctionMode.Normal)
            AddLog($"📢 Yayıncı sıradaki tur için {AuctionModes.DisplayName(mode)} seçti!");
        if (InIntermission && _nextItem is not null)
            ShowItem(_nextItem, _nextMode, upcoming: true);
    }

    // ---- Presentation -----------------------------------------------------------

    private void Present(IReadOnlyList<GameNotification> notifications)
    {
        var now = DateTimeOffset.UtcNow;
        foreach (var note in notifications)
        {
            _announcer.Enqueue(note, now);
            switch (note)
            {
                case AuctionStarted s:
                    ShowItem(s.Item, s.Mode, upcoming: false);
                    AddLog($"🔨 {AuctionModes.DisplayName(s.Mode)} açıldı: {s.Item.Name} ({RarityTable.DisplayName(s.Item.Rarity)})");
                    break;
                case BidAccepted b:
                    AddLog(b.Extended
                        ? $"⏱ @{b.DisplayName} son saniyede {b.Amount} verdi! Süre uzadı."
                        : $"💰 @{b.DisplayName}: {b.Amount} Altın");
                    break;
                case BidRejected r when r.UserId == LocalUserId:
                    AddLog($"✖ Teklifin geçersiz: {Describe(r.Reason)}");
                    break;
                case GiftReceived g:
                    AddLog($"🎁 @{g.DisplayName} {g.Count}x {g.GiftName} gönderdi, teşekkürler!");
                    break;
                case AuctionEnded e:
                    AddLog(e.Winner is { } w
                        ? $"🏆 {e.Item.Name} → @{w.DisplayName} ({w.Amount} Altın) koleksiyonuna ekledi!"
                        : $"— {e.Item.Name} için teklif gelmedi.");
                    RefreshLeaderboard();
                    PreviewNextItem(DateTimeOffset.UtcNow);
                    break;
                case DailyBonusGranted d:
                    AddLog($"☀ @{d.DisplayName} günün ilk teklifi için +{d.Amount} Altın aldı!");
                    break;
                case QuestCompleted q:
                    AddLog($"✅ @{q.DisplayName} günlük görevi tamamladı: {q.QuestTitle} (+{q.Reward} Altın)");
                    break;
                case AchievementUnlocked a:
                    AddLog($"🏅 @{a.DisplayName} başarım kazandı: {a.Title} (+{a.Reward} Altın)");
                    break;
                case QuestStatusShown qs:
                    AddLog($"📋 @{qs.DisplayName} görevleri: " + string.Join(" · ",
                        qs.Quests.Select(x => $"{x.Title} {x.Progress}/{x.Target}{(x.Progress >= x.Target ? " ✓" : "")}")));
                    break;
                case TeamJoined tj:
                    AddLog($"{(tj.Team == Team.Red ? "🔴" : "🔵")} @{tj.DisplayName} {TeamNames.Of(tj.Team)}'a katıldı!");
                    break;
                case TeamBattleEnded tb:
                    AddLog(tb.WinningTeam is { } team
                        ? $"⚔ Takım savaşını {TeamNames.Of(team)} kazandı! Teklif veren {tb.RewardedPlayers} üyeye +{tb.BonusPerPlayer} Altın."
                        : "⚔ Takım savaşında kazanan takım yok (kazanan bir takıma katılmamıştı).");
                    break;
                case PollOpened po:
                    _openPoll = po;
                    AddLog("🗳 Oylama başladı! Sıradaki eşyayı seçin: " +
                           string.Join("  ", po.Options.Select((o, i) => $"!oy {i + 1} = {o.Name}")));
                    break;
                case PollClosed pc:
                    _openPoll = null;
                    _pollLabel.Visible = false;
                    AddLog($"🗳 Oylama bitti ({string.Join(" / ", pc.Votes)} oy). Sıradaki eşya: {pc.Winner.Name}");
                    _nextItem = pc.Winner;
                    if (InIntermission)
                    {
                        // The winner replaces the previewed item, so it gets its full preview too.
                        ShowItem(_nextItem, _nextMode, upcoming: true);
                        _intermission.ShowAgain(now);
                    }
                    break;
                case BalanceShown bal:
                    AddLog($"💼 @{bal.DisplayName}: {bal.Balance} Altın");
                    break;
                case InventoryShown inv:
                    AddLog(inv.ItemCount == 0
                        ? $"🎒 @{inv.DisplayName} henüz eşya kazanmadı."
                        : $"🎒 @{inv.DisplayName}: {inv.ItemCount} eşya ({inv.LegendaryCount} Efsanevi) · son: {string.Join(", ", inv.RecentItems)}");
                    break;
                case PlayerDataDeleted del:
                    AddLog($"🗑 {del.DisplayName} oyuncusunun verileri silindi.");
                    RefreshLeaderboard();
                    break;
                case TestDataDeleted test:
                    _panel.ShowNotice($"🧹 {test.PlayerCount} test oyuncusu silindi.");
                    RefreshLeaderboard();
                    break;
                case PlayerDeletionBlocked blocked:
                    _panel.ShowNotice($"{blocked.DisplayName} şu an mezatta önde. Tur bitince tekrar dene.");
                    break;
                case PlayerNotFound missing:
                    _panel.ShowNotice($"\"{missing.DisplayName}\" adında/ID'sinde kayıtlı oyuncu yok.");
                    break;
                case PlayerNameAmbiguous many:
                    _panel.ShowNotice($"\"{many.DisplayName}\" adını {many.UserIds.Count} oyuncu kullanıyor. " +
                                      $"Silmek için şunlardan birini yaz: {string.Join(", ", many.UserIds.Select(id => GameSession.UserIdPrefix + id))}");
                    break;
                case AuctionVoided v:
                    AddLog($"⚠ Teknik bir sorun nedeniyle {v.Item.Name} turu geçersiz sayıldı. Kimseden Altın kesilmedi.");
                    LogError(new InvalidOperationException($"Tur sonucu kaydedilemedi ({v.Item.Name}): {v.Reason}"));
                    _panel.ShowNotice($"⚠ Tur sonucu kaydedilemedi, tur geçersiz sayıldı: {v.Reason}");
                    PreviewNextItem(DateTimeOffset.UtcNow);
                    break;
                case AuctionCancelled c:
                    AddLog($"✖ Yayıncı {c.Item.Name} turunu iptal etti. Kimseden Altın kesilmedi.");
                    PreviewNextItem(DateTimeOffset.UtcNow);
                    break;
                case HostAnnouncement h:
                    _hostLabel.Text = $"📢 Sunucu: {h.Text}";
                    _hostMessageUntil = DateTimeOffset.UtcNow + HostMessageDuration;
                    AddLog($"📢 Sunucu: {h.Text}");
                    break;
                case GamePaused:
                    AddLog("⏸ Yayıncı oyunu duraklattı.");
                    break;
                case GameResumed:
                    AddLog("▶ Yayıncı oyunu devam ettirdi.");
                    break;
                case BonusGranted bonus:
                    AddLog(bonus.PlayerCount > 0
                        ? $"🎉 Yayıncı bonus verdi: teklif veren {bonus.PlayerCount} oyuncuya +{bonus.Amount} Altın!"
                        : "🎉 Bonus için henüz teklif veren oyuncu yok.");
                    break;
            }
        }
    }

    /// <summary>Shows every property of an item (before bidding opens, and while it runs).</summary>
    private void ShowItem(AuctionItem item, AuctionMode mode, bool upcoming)
    {
        var (price, duration) = AuctionModes.Shape(mode, item.StartingPrice, item.Duration);
        _modeLabel.Text = (upcoming ? "SIRADAKİ · " : "") + AuctionModes.DisplayName(mode).ToUpperInvariant();
        _rarityLabel.Text = $"{RarityTable.DisplayName(item.Rarity).ToUpperInvariant()} · başlangıç {price} Altın · {duration.TotalSeconds:0} sn";
        _rarityLabel.AddThemeColorOverride("font_color", RarityColor(item.Rarity));
        _itemLabel.Text = item.Name;
        _card.ShowItem(item);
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
        BidRejection.BelowMinimum => "minimum teklifin altında",
        BidRejection.InsufficientGold => "yeterli Altın yok",
        BidRejection.Cooldown => "çok hızlı, biraz bekle",
        BidRejection.AlreadyLeading => "zaten öndesin",
        BidRejection.NotRunning => "şu an açık mezat yok",
        BidRejection.Paused => "oyun duraklatıldı",
        _ => reason.ToString(),
    };

    private void RefreshStatus(DateTimeOffset now)
    {
        var paused = _session.IsPaused;
        _pausedLabel.Visible = paused;
        if (_openPoll is { } poll)
        {
            _pollLabel.Visible = true;
            _pollLabel.Text = "🗳 Sıradaki eşyayı seç — chat'e yaz:\n" +
                              string.Join("\n", poll.Options.Select((o, i) =>
                                  $"!oy {i + 1} → {o.Name} ({RarityTable.DisplayName(o.Rarity)})")) +
                              (paused ? "" : $"\n{Math.Max(0, (poll.EndsAt - now).TotalSeconds):0} sn");
        }
        var auction = _session.Auctions.Current;
        var running = auction is { Status: AuctionStatus.Running };

        _panel.SetStatus(
            $"Durum: {(paused ? "⏸ DURAKLATILDI" : running ? "Mezat açık" : "Ara")} · " +
            $"Sıradaki tur: {AuctionModes.DisplayName(_nextMode)} · Senin bakiyen: {_ledger.GetBalance(LocalUserId)} Altın",
            paused);

        if (!running)
        {
            _timerLabel.Text = _intermission.IsWaiting
                ? $"Teklifler {Math.Ceiling(_intermission.Remaining(now).TotalSeconds):0} sn içinde açılıyor"
                : "";
            return;
        }

        _source.SetMinimumNextBid(auction!.MinimumNextBid);
        _bidLabel.Text = auction.HighestBid is { } bid
            ? $"En yüksek: {bid.Amount} Altın — @{_session.DisplayNameOf(bid.UserId)}"
            : "Henüz teklif yok";
        var remaining = (paused ? auction.EndsAt - _pausedAt!.Value : auction.EndsAt - now).TotalSeconds;
        _timerLabel.Text = $"Kalan süre: {Math.Max(0, remaining):0.0} sn";
        _minimumLabel.Text = _session.CurrentMode == AuctionMode.Team
            ? $"Takımına katıl: !kirmizi / !mavi  ·  Teklif: !{auction.MinimumNextBid}  ·  " +
              $"🔴 {_session.TeamSizes.Red} – {_session.TeamSizes.Blue} 🔵"
            : $"Teklif vermek için chat'e yaz: !{auction.MinimumNextBid}  ·  !bakiye  ·  !envanter  ·  !gorevler";
    }

    /// <summary>Queries the store, so it runs only when the collection changes, not every frame.</summary>
    private void RefreshLeaderboard()
    {
        var top = _session.TopCollectors(LeaderboardSize);
        // One compact paragraph: the item card needs the screen space.
        var ranks = top.Select((r, i) => $"{i + 1}. @{r.DisplayName} {r.ItemCount}" +
                                         (r.LegendaryCount > 0 ? $" (★{r.LegendaryCount})" : ""));
        _leaderboardLabel.Text = "🏅 Koleksiyon liderleri: " +
                                 (top.Count == 0 ? "henüz kimse eşya kazanmadı." : string.Join("  ·  ", ranks));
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
            GD.PushWarning($"{BlocklistPath} bulunamadı; sadece link filtresi aktif.");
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
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        _pausedLabel = MakeLabel(column, 48);
        _pausedLabel.Text = "⏸ Oyun kısa bir süreliğine duraklatıldı";
        _pausedLabel.AddThemeColorOverride("font_color", new Color("ffcc33"));
        _pausedLabel.Visible = false;

        _modeLabel = MakeLabel(column, 30);
        _card = new ItemCard { CustomMinimumSize = new Vector2(0, 480) };
        column.AddChild(_card);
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

        _pollLabel = MakeLabel(column, 32);
        _pollLabel.AddThemeColorOverride("font_color", new Color("ffd166"));
        _pollLabel.Visible = false;

        _captionLabel = MakeLabel(column, 32);
        _captionLabel.AddThemeColorOverride("font_color", new Color("a8e6ff"));
        _captionLabel.Visible = false;

        // The log takes whatever space is left and loses its oldest lines first, so the
        // disclosure text below is never pushed off screen (leaderboard, poll, captions grow).
        var logArea = new Control { ClipContents = true, SizeFlagsVertical = SizeFlags.ExpandFill };
        column.AddChild(logArea);
        _logLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, VerticalAlignment = VerticalAlignment.Bottom };
        _logLabel.AddThemeFontSizeOverride("font_size", 30);
        logArea.AddChild(_logLabel);
        _logLabel.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _logLabel.GrowVertical = GrowDirection.Begin;

        var footer = MakeLabel(column, 22);
        footer.Text = "Bu tamamen ücretsiz bir sanal koleksiyon oyunudur. Oyun içi Altın ve eşyaların parasal değeri yoktur. " +
                      "TikTok hediyeleri oyun sonucunu etkilemez. Yayın gerçek bir yayıncı tarafından yönetilir ve AI oyun spikeri kullanılır.";

        var aiLabel = MakeLabel(column, 24);
        aiLabel.Text = "🎙 AI Destekli Oyun Spikeri — Canlı Yayıncı Yönetiminde";
        aiLabel.AddThemeColorOverride("font_color", new Color("9aa4b2"));
    }

    private static Label MakeLabel(Container parent, int fontSize)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        parent.AddChild(label);
        return label;
    }
}
