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
    public event Action<string>? MessageSubmitted;
    public event Action? PauseToggled;
    public event Action? CancelRequested;
    public event Action<AuctionMode>? NextModeChosen;
    public event Action<long>? BonusRequested;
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
    private bool _crowdOn;

    public override void _Ready()
    {
        Title = "Sanal Mezat â€” Sunucu Paneli";
        Size = new Vector2I(520, 860);
        CloseRequested += Hide; // F1 in the game window brings it back

        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach (var side in new[] { "left", "right", "top", "bottom" })
            margin.AddThemeConstantOverride($"margin_{side}", 16);
        AddChild(margin);

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 10);
        margin.AddChild(column);

        _statusLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        column.AddChild(_statusLabel);

        _noticeLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _noticeLabel.AddThemeColorOverride("font_color", new Color("ffcc33"));
        column.AddChild(_noticeLabel);

        Section(column, "ğŸ“¢ Ekrana mesaj");
        var messageRow = Row(column);
        _messageInput = new LineEdit { PlaceholderText = "MesajÄ±nÄ± yaz + Enter", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _messageInput.TextSubmitted += SubmitMessage;
        messageRow.AddChild(_messageInput);
        Button(messageRow, "GÃ¶ster", () => SubmitMessage(_messageInput.Text));

        Section(column, "Oyun akÄ±ÅŸÄ±");
        var flowRow = Row(column);
        _pauseButton = Button(flowRow, "â¸ Duraklat", () => PauseToggled?.Invoke());
        Button(flowRow, "âœ– Turu iptal et", () => CancelRequested?.Invoke());

        Section(column, "SÄ±radaki tur (Ã¶nce eÅŸya gÃ¶sterilir, sonra baÅŸlar)");
        var modeRow = Row(column);
        foreach (var mode in Enum.GetValues<AuctionMode>())
            Button(modeRow, AuctionModes.DisplayName(mode), () => NextModeChosen?.Invoke(mode));

        Section(column, "Herkese aÃ§Ä±k bonus (bu yayÄ±nda teklif veren herkese)");
        var bonusRow = Row(column);
        foreach (var amount in new long[] { 100, 200, 500 })
            Button(bonusRow, $"+{amount} AltÄ±n", () => BonusRequested?.Invoke(amount));

        Section(column, "ğŸ—‘ Oyuncu verisini sil (ekranda gÃ¶rÃ¼nen adÄ±yla)");
        var deleteRow = Row(column);
        _deleteInput = new LineEdit { PlaceholderText = "Ã¶rn. kartal34", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        deleteRow.AddChild(_deleteInput);
        Button(deleteRow, "Sil", () =>
        {
            if (string.IsNullOrWhiteSpace(_deleteInput.Text))
                return;
            DeletePlayerRequested?.Invoke(_deleteInput.Text.Trim().TrimStart('@'));
            _deleteInput.Clear();
        });

        Section(column, "ğŸ§ª Test araÃ§larÄ± (TikTok baÄŸlantÄ±sÄ± yerine)");
        var chatRow = Row(column);
        _chatInput = new LineEdit { PlaceholderText = "\"sen\" olarak chat'e yaz (Ã¶rn. !500)", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _chatInput.TextSubmitted += SubmitChat;
        chatRow.AddChild(_chatInput);
        Button(chatRow, "GÃ¶nder", () => SubmitChat(_chatInput.Text));

        var testRow = Row(column);
        Button(testRow, "Test hediyesi", () => TestGiftRequested?.Invoke());
        Button crowd = null!;
        crowd = Button(testRow, "KalabalÄ±k: KapalÄ±", () =>
        {
            _crowdOn = !_crowdOn;
            crowd.Text = _crowdOn ? "KalabalÄ±k: AÃ§Ä±k" : "KalabalÄ±k: KapalÄ±";
            CrowdToggled?.Invoke(_crowdOn);
        });
    }

    /// <summary>Short message for the host only (never shown on stream).</summary>
    public void ShowNotice(string text) => _noticeLabel.Text = text;

    public void SetStatus(string text, bool paused)
    {
        _statusLabel.Text = text;
        _pauseButton.Text = paused ? "â–¶ Devam et" : "â¸ Duraklat";
    }

    private void SubmitMessage(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return;
        MessageSubmitted?.Invoke(text);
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
