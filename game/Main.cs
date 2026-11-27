using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;
using SanalMezat.Core.Auctions;
using SanalMezat.Core.Economy;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;
using SanalMezat.Core.Live;
using SanalMezat.Simulation;

namespace SanalMezat.Game;

/// <summary>
/// Mechanics-first auction screen. Visual design comes later; this wires
/// live events -> GameSession -> on-screen text, fully testable without TikTok.
/// </summary>
public partial class Main : Control
{
    private const string LocalUser = "sen";
    private const int MaxLogLines = 14;
    private static readonly TimeSpan Intermission = TimeSpan.FromSeconds(5);

    // StartingPrice and Duration are overridden per item by its rarity.
    private static readonly AuctionRules Rules = new(
        StartingPrice: 100,
        MinIncrement: 50,
        Duration: TimeSpan.FromSeconds(30),
        AntiSnipeWindow: TimeSpan.FromSeconds(5),
        AntiSnipeExtension: TimeSpan.FromSeconds(10),
        BidCooldown: TimeSpan.FromSeconds(3));

    private readonly ConcurrentQueue<LiveEvent> _incoming = new();
    private readonly Queue<string> _log = new();

    private GoldLedger _ledger = null!;
    private GameSession _session = null!;
    private SimulatedLiveEventSource _source = null!;
    private ItemGenerator _items = null!;
    private AuctionItem? _nextItem;
    private DateTimeOffset? _nextAuctionAt;

    private Label _rarityLabel = null!;
    private Label _itemLabel = null!;
    private Label _storyLabel = null!;
    private Label _bidLabel = null!;
    private Label _timerLabel = null!;
    private Label _minimumLabel = null!;
    private Label _balanceLabel = null!;
    private Label _logLabel = null!;
    private LineEdit _chatInput = null!;
    private Button _crowdButton = null!;

    public override void _Ready()
    {
        BuildUi();

        _ledger = new GoldLedger(startingBalance: 1000);
        _session = new GameSession(new AuctionHouse(_ledger), Rules);
        _items = new ItemGenerator(seed: System.Environment.TickCount); // persisted names come in step 4

        _source = new SimulatedLiveEventSource(seed: System.Environment.TickCount, interval: TimeSpan.FromMilliseconds(1500));
        _source.CrowdEnabled = false; // start quiet so the local tester can bid
        _source.EventReceived += e => _incoming.Enqueue(e); // may be raised off the main thread
        _ = _source.StartAsync();

        PreviewNextItem(DateTimeOffset.UtcNow);
    }

    /// <summary>Every item is shown in full before its bidding opens.</summary>
    private void PreviewNextItem(DateTimeOffset now)
    {
        _nextItem = _items.Next();
        ShowItem(_nextItem, prefix: "SIRADAKİ · ");
        _bidLabel.Text = "Teklifler birazdan açılıyor";
        _minimumLabel.Text = "";
        _nextAuctionAt = now + Intermission;
    }

    public override void _ExitTree()
    {
        _source.StopAsync().GetAwaiter().GetResult();
    }

    public override void _Process(double delta)
    {
        var now = DateTimeOffset.UtcNow;

        while (_incoming.TryDequeue(out var liveEvent))
            Present(_session.Handle(liveEvent, now));

        Present(_session.Tick(now));

        if (_nextAuctionAt is { } startAt && now >= startAt)
            StartNextAuction(now);

        RefreshStatus(now);
    }

    private void StartNextAuction(DateTimeOffset now)
    {
        _nextAuctionAt = null;
        var item = _nextItem!;
        _nextItem = null;
        Present(_session.StartAuction(item, now));
    }

    /// <summary>Shows every property of an item (before bidding opens, and while it runs).</summary>
    private void ShowItem(AuctionItem item, string prefix = "")
    {
        _rarityLabel.Text = $"{prefix}{RarityTable.DisplayName(item.Rarity).ToUpperInvariant()} · başlangıç {item.StartingPrice} Altın · {item.Duration.TotalSeconds:0} sn";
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

    private void Present(IReadOnlyList<GameNotification> notifications)
    {
        foreach (var note in notifications)
        {
            switch (note)
            {
                case AuctionStarted s:
                    ShowItem(s.Item);
                    AddLog($"🔨 Teklifler açıldı: {s.Item.Name} ({RarityTable.DisplayName(s.Item.Rarity)}) — başlangıç {s.Item.StartingPrice} Altın");
                    break;
                case BidAccepted b:
                    AddLog(b.Extended
                        ? $"⏱ @{b.DisplayName} son saniyede {b.Amount} verdi! Süre uzadı."
                        : $"💰 @{b.DisplayName}: {b.Amount} Altın");
                    break;
                case BidRejected r when r.UserId == LocalUser:
                    AddLog($"✖ Teklifin geçersiz: {Describe(r.Reason)}");
                    break;
                case GiftReceived g:
                    AddLog($"🎁 @{g.DisplayName} {g.Count}x {g.GiftName} gönderdi, teşekkürler!");
                    break;
                case AuctionEnded e:
                    AddLog(e.Winner is { } w
                        ? $"🏆 {e.Item.Name} → @{w.DisplayName} ({w.Amount} Altın)"
                        : $"— {e.Item.Name} için teklif gelmedi.");
                    PreviewNextItem(DateTimeOffset.UtcNow);
                    break;
            }
        }
    }

    private static string Describe(BidRejection reason) => reason switch
    {
        BidRejection.BelowMinimum => "minimum teklifin altında",
        BidRejection.InsufficientGold => "yeterli Altın yok",
        BidRejection.Cooldown => "çok hızlı, biraz bekle",
        BidRejection.AlreadyLeading => "zaten öndesin",
        BidRejection.NotRunning => "şu an açık mezat yok",
        _ => reason.ToString(),
    };

    private void RefreshStatus(DateTimeOffset now)
    {
        var auction = _session.Auctions.Current;
        _balanceLabel.Text = $"Senin bakiyen: {_ledger.GetBalance(LocalUser)} Altın";

        if (auction is null || auction.Status != AuctionStatus.Running)
        {
            _timerLabel.Text = _nextAuctionAt is { } next
                ? $"Sıradaki mezat {Math.Max(0, (next - now).TotalSeconds):0} sn içinde"
                : "";
            return;
        }

        _source.SetMinimumNextBid(auction.MinimumNextBid);
        _bidLabel.Text = auction.HighestBid is { } bid
            ? $"En yüksek: {bid.Amount} Altın — @{_session.DisplayNameOf(bid.UserId)}"
            : "Henüz teklif yok";
        _timerLabel.Text = $"Kalan süre: {Math.Max(0, (auction.EndsAt - now).TotalSeconds):0.0} sn";
        _minimumLabel.Text = $"Minimum teklif: !{auction.MinimumNextBid}";
    }

    private void AddLog(string line)
    {
        GD.Print(line);
        _log.Enqueue(line);
        while (_log.Count > MaxLogLines)
            _log.Dequeue();
        _logLabel.Text = string.Join("\n", _log);
    }

    private void OnChatSubmitted(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        AddLog($"💬 @{LocalUser}: {text}");
        if (!text.TrimStart().StartsWith('!'))
            AddLog("ℹ Teklif vermek için başına ! koy, örn. !" + (_session.Auctions.Current?.MinimumNextBid ?? 100));
        _source.InjectChat(LocalUser, text);
        _chatInput.Clear();
        _chatInput.GrabFocus();
    }

    private void BuildUi()
    {
        var root = new VBoxContainer();
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 24);
        AddChild(root);

        var margin = new MarginContainer();
        margin.SizeFlagsVertical = SizeFlags.ExpandFill;
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 48);
        root.AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 20);
        margin.AddChild(column);

        _rarityLabel = MakeLabel(column, 30);
        _itemLabel = MakeLabel(column, 64);
        _storyLabel = MakeLabel(column, 30);
        _bidLabel = MakeLabel(column, 44);
        _timerLabel = MakeLabel(column, 44);
        _minimumLabel = MakeLabel(column, 36);
        _balanceLabel = MakeLabel(column, 32);

        _logLabel = MakeLabel(column, 30);
        _logLabel.SizeFlagsVertical = SizeFlags.ExpandFill;
        _logLabel.VerticalAlignment = VerticalAlignment.Bottom;

        // Dev controls: stand in for TikTok chat until an integration exists.
        var controls = new HBoxContainer();
        controls.AddThemeConstantOverride("separation", 12);
        column.AddChild(controls);

        _chatInput = new LineEdit { PlaceholderText = "Chat'e yaz (örn. !500) + Enter", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _chatInput.AddThemeFontSizeOverride("font_size", 32);
        _chatInput.TextSubmitted += OnChatSubmitted;
        controls.AddChild(_chatInput);

        var sendButton = MakeButton(controls, "Gönder");
        sendButton.Pressed += () => OnChatSubmitted(_chatInput.Text);

        var giftButton = MakeButton(controls, "Test hediyesi");
        giftButton.Pressed += () => _source.InjectGift(LocalUser, "Rose", 1);

        _crowdButton = MakeButton(controls, "Kalabalık: Kapalı");
        _crowdButton.Pressed += () =>
        {
            _source.CrowdEnabled = !_source.CrowdEnabled;
            _crowdButton.Text = _source.CrowdEnabled ? "Kalabalık: Açık" : "Kalabalık: Kapalı";
        };

        var footer = MakeLabel(column, 22);
        footer.Text = "Bu tamamen ücretsiz bir sanal koleksiyon oyunudur. Oyun içi Altın ve eşyaların parasal değeri yoktur. " +
                      "TikTok hediyeleri oyun sonucunu etkilemez. Yayın gerçek bir yayıncı tarafından yönetilir ve AI oyun spikeri kullanılır.";
    }

    private static Label MakeLabel(Container parent, int fontSize)
    {
        var label = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        parent.AddChild(label);
        return label;
    }

    private static Button MakeButton(Container parent, string text)
    {
        var button = new Button { Text = text };
        button.AddThemeFontSizeOverride("font_size", 28);
        parent.AddChild(button);
        return button;
    }
}
