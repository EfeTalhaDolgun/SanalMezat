using System;
using Godot;
using SanalMezat.Core.Game;

namespace SanalMezat.Game;

/// <summary>
/// The streamer's control window. It is a separate OS window (embed_subwindows=false),
/// so OBS / LIVE Studio captures only the game window and viewers never see this panel.
/// </summary>
public partial class HostPanel : Window
{
    /// <summary>Text, and whether the announcer should also read it aloud.</summary>
    public event Action<string, bool>? MessageSubmitted;
    public event Action<bool>? AnnouncerMuteToggled;
    public event Action? AnnouncerSkipRequested;
    public event Action? PauseToggled;
    public event Action? CancelRequested;
    public event Action<AuctionMode>? NextModeChosen;
    public event Action<long>? BonusRequested;
    public event Action? PollRequested;

    /// <summary>Any click or key press in the panel: proof that the host is at the computer.</summary>
    public event Action? HostActivity;
    public event Action<string>? DeletePlayerRequested;

    // Test tools (stand in for TikTok until an integration exists)
    public event Action<string>? TestChatSubmitted;
    public event Action? TestGiftRequested;
    public event Action<bool>? CrowdToggled;

    private Label _statusLabel = null!;
    private Label _noticeLabel = null!;
    private LineEdit _deleteInput = null!;
    private Button _pauseButton = null!;
    private LineEdit _messageInput = null!;
    private LineEdit _chatInput = null!;
    private CheckBox _speakMessage = null!;
    private bool _crowdOn;
    private bool _announcerMuted;

    public override void _Ready()
    {
        Title = "Sanal Mezat — Sunucu Paneli";
        Size = new Vector2I(560, 760); // Main fits it to the screen
        CloseRequested += Hide; // F1 in the game window brings it back

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        AddChild(margin);

        // Scrollable, so every control stays reachable on small / scaled screens (e.g. 1366×768 laptops).
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        margin.AddChild(scroll);

        var column = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(column);

        _statusLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(_statusLabel);

        _noticeLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _noticeLabel.AddThemeColorOverride("font_color", new Color("ffcc33"));
        column.AddChild(_noticeLabel);
        Button(column, "✋ Buradayım (otomatik duraklatmayı ertele)", () => ShowNotice(""));

        Section(column, "📢 Ekrana mesaj");
        var messageRow = Row(column);
        _messageInput = new LineEdit { PlaceholderText = "Mesajını yaz + Enter", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _messageInput.TextSubmitted += SubmitMessage;
        messageRow.AddChild(_messageInput);
        Button(messageRow, "Göster", () => SubmitMessage(_messageInput.Text));
        _speakMessage = new CheckBox { Text = "Spikere okut", ButtonPressed = true };
        column.AddChild(_speakMessage);

        Section(column, "🎙 AI spiker");
        var announcerRow = Row(column);
        Button muteButton = null!;
        muteButton = Button(announcerRow, "🔇 Sustur", () =>
        {
            _announcerMuted = !_announcerMuted;
            muteButton.Text = _announcerMuted ? "🔊 Sesi aç" : "🔇 Sustur";
            AnnouncerMuteToggled?.Invoke(_announcerMuted);
        });
        Button(announcerRow, "⏭ Bu cümleyi atla", () => AnnouncerSkipRequested?.Invoke());

        Section(column, "Oyun akışı");
        var flowRow = Row(column);
        _pauseButton = Button(flowRow, "⏸ Duraklat", () => PauseToggled?.Invoke());
        Button(flowRow, "✖ Turu iptal et", () => CancelRequested?.Invoke());

        Section(column, "Sıradaki tur (önce eşya gösterilir, sonra başlar)");
        var modeRow = Row(column);
        foreach (var mode in Enum.GetValues<AuctionMode>())
            Button(modeRow, AuctionModes.DisplayName(mode), () => NextModeChosen?.Invoke(mode));
        Button(column, "🗳 Anket aç: sıradaki eşyayı izleyiciler seçsin (3 seçenek, 20 sn)", () => PollRequested?.Invoke());

        Section(column, "Herkese açık bonus (bu yayında teklif veren herkese)");
        var bonusRow = Row(column);
        foreach (var amount in new long[] { 100, 200, 500 })
            Button(bonusRow, $"+{amount} Altın", () => BonusRequested?.Invoke(amount));

        Section(column, "🗑 Oyuncu verisini sil (ekranda görünen adıyla)");
        var deleteRow = Row(column);
        _deleteInput = new LineEdit { PlaceholderText = "örn. kartal34", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        deleteRow.AddChild(_deleteInput);
        Button(deleteRow, "Sil", () =>
        {
            if (string.IsNullOrWhiteSpace(_deleteInput.Text))
                return;
            DeletePlayerRequested?.Invoke(_deleteInput.Text.Trim().TrimStart('@'));
            _deleteInput.Clear();
        });

        Section(column, "🧪 Test araçları (TikTok bağlantısı yerine)");
        var chatRow = Row(column);
        _chatInput = new LineEdit { PlaceholderText = "\"sen\" olarak chat'e yaz (örn. !500)", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _chatInput.TextSubmitted += SubmitChat;
        chatRow.AddChild(_chatInput);
        Button(chatRow, "Gönder", () => SubmitChat(_chatInput.Text));

        var testRow = Row(column);
        Button(testRow, "Test hediyesi", () => TestGiftRequested?.Invoke());
        Button crowd = null!;
        crowd = Button(testRow, "Kalabalık: Kapalı", () =>
        {
            _crowdOn = !_crowdOn;
            crowd.Text = _crowdOn ? "Kalabalık: Açık" : "Kalabalık: Kapalı";
            CrowdToggled?.Invoke(_crowdOn);
        });
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true } or InputEventKey { Pressed: true })
            HostActivity?.Invoke();
    }

    /// <summary>Short message for the host only (never shown on stream).</summary>
    public void ShowNotice(string text) => _noticeLabel.Text = text;

    public void SetStatus(string text, bool paused)
    {
        _statusLabel.Text = text;
        _pauseButton.Text = paused ? "▶ Devam et" : "⏸ Duraklat";
    }

    private void SubmitMessage(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        MessageSubmitted?.Invoke(text, _speakMessage.ButtonPressed);
        _messageInput.Clear();
    }

    private void SubmitChat(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        TestChatSubmitted?.Invoke(text);
        _chatInput.Clear();
        _chatInput.GrabFocus();
    }

    private static void Section(Container parent, string title)
    {
        var label = new Label { Text = title };
        label.AddThemeColorOverride("font_color", new Color("9aa4b2"));
        parent.AddChild(new HSeparator());
        parent.AddChild(label);
    }

    private static HBoxContainer Row(Container parent)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        parent.AddChild(row);
        return row;
    }

    private static Button Button(Container parent, string text, Action onPressed)
    {
        var button = new Button { Text = text };
        button.Pressed += onPressed;
        parent.AddChild(button);
        return button;
    }
}
