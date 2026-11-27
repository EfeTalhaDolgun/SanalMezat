using SanalMezat.Core.Announcing;
using SanalMezat.Core.Auctions;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;

namespace SanalMezat.Core.Tests;

public class AnnouncerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 27, 20, 0, 0, TimeSpan.Zero);

    private static readonly AuctionItem Item = new("item-1", "Kadim Taç «Buz Tacı»", Rarity.Legendary,
        "Eski bir kalenin bodrumunda bulundu. Geceleri hafifçe parladığı söylenir.", "crown", 600, TimeSpan.FromSeconds(60));

    private readonly Announcer _announcer = new(giftThanksCooldown: TimeSpan.FromSeconds(10), maxPending: 4);

    private List<string> Drain()
    {
        var lines = new List<string>();
        while (_announcer.TryDequeue(out var line))
            lines.Add(line);
        return lines;
    }

    [Fact]
    public void Auction_start_introduces_item_story_and_price()
    {
        _announcer.Enqueue(new AuctionStarted(Item, T0.AddSeconds(60), AuctionMode.Boss), T0);

        var line = Assert.Single(Drain());
        Assert.Contains("Boss Mezatı", line);
        Assert.Contains("Efsanevi", line);
        Assert.Contains("Kadim Taç", line);
        Assert.Contains("Geceleri hafifçe parladığı söylenir.", line);
        Assert.Contains("1200", line); // boss doubles the starting price
    }

    [Fact]
    public void Winner_is_announced_with_a_speakable_name()
    {
        _announcer.Enqueue(new AuctionEnded(Item, new Winner("u1", "kartal_34", 900)), T0);

        var line = Assert.Single(Drain());
        Assert.Contains("kartal 34", line);
        Assert.Contains("900", line);
        Assert.DoesNotContain("_", line);
    }

    [Fact]
    public void Pending_bid_announcements_collapse_to_the_latest()
    {
        _announcer.Enqueue(new BidAccepted("a", "ali", 100, T0, false), T0);
        _announcer.Enqueue(new BidAccepted("b", "ayse", 150, T0, false), T0);
        _announcer.Enqueue(new BidAccepted("c", "mert", 200, T0, false), T0);

        var line = Assert.Single(Drain());
        Assert.Contains("mert", line);
        Assert.Contains("200", line);
    }

    [Fact]
    public void Lines_keep_their_order()
    {
        _announcer.Enqueue(new AuctionStarted(Item, T0, AuctionMode.Normal), T0);
        _announcer.Enqueue(new BidAccepted("a", "ali", 600, T0, false), T0);
        _announcer.Enqueue(new AuctionEnded(Item, new Winner("a", "ali", 600)), T0);

        var lines = Drain();
        Assert.Equal(3, lines.Count);
        Assert.Contains("Kadim Taç", lines[0]);
        Assert.Contains("600", lines[1]);
        Assert.Contains("kazandı", lines[2]);
    }

    [Fact]
    public void Gift_thanks_respect_cooldown()
    {
        _announcer.Enqueue(new GiftReceived("a", "ali", "Rose", 1), T0);
        _announcer.Enqueue(new GiftReceived("b", "ayse", "Rose", 1), T0.AddSeconds(5));
        _announcer.Enqueue(new GiftReceived("c", "mert", "Rose", 1), T0.AddSeconds(11));

        var lines = Drain();
        Assert.Equal(2, lines.Count);
        Assert.Contains("ali", lines[0]);
        Assert.Contains("mert", lines[1]);
    }

    [Fact]
    public void Gift_thanks_never_ask_for_more_gifts()
    {
        _announcer.Enqueue(new GiftReceived("a", "ali", "Rose", 3), T0);

        var line = Assert.Single(Drain());
        Assert.Contains("teşekkür", line, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("gönderin", line, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("atın", line, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Team_and_poll_results_are_announced()
    {
        _announcer.Enqueue(new TeamBattleEnded(Team.Red, 50, 3), T0);
        _announcer.Enqueue(new PollClosed(Item, [0, 2]), T0);

        var lines = Drain();
        Assert.Contains("Kırmızı Takım", lines[0]);
        Assert.Contains("Kadim Taç", lines[1]);
    }

    [Fact]
    public void Host_text_is_spoken_as_written()
    {
        _announcer.SayHost("  Hoş geldiniz arkadaşlar!  ");
        Assert.Equal(["Hoş geldiniz arkadaşlar!"], Drain());
    }

    [Fact]
    public void Silent_notifications_produce_no_speech()
    {
        _announcer.Enqueue(new BidRejected("a", "ali", 1, BidRejection.BelowMinimum), T0);
        _announcer.Enqueue(new BalanceShown("a", "ali", 1000), T0);
        _announcer.Enqueue(new HostAnnouncement("ekranda gösterilir, okunması isteğe bağlı"), T0);

        Assert.Empty(Drain());
    }

    [Fact]
    public void Muting_clears_the_queue_and_ignores_new_lines()
    {
        _announcer.Enqueue(new AuctionStarted(Item, T0, AuctionMode.Normal), T0);
        _announcer.Muted = true;
        _announcer.Enqueue(new AuctionEnded(Item, null), T0);
        _announcer.SayHost("merhaba");

        Assert.Empty(Drain());
    }

    [Fact]
    public void Queue_is_bounded_dropping_the_oldest_lines()
    {
        for (var i = 0; i < 6; i++)
            _announcer.SayHost($"mesaj {i}");

        Assert.Equal(["mesaj 2", "mesaj 3", "mesaj 4", "mesaj 5"], Drain());
    }

    [Fact]
    public void Voided_round_is_announced_without_technical_details()
    {
        _announcer.Enqueue(new AuctionVoided(Item, "SQLite Error 13: database or disk is full"), T0);

        var line = Assert.Single(Drain());
        Assert.Contains("Kimseden Altın kesilmedi", line);
        Assert.DoesNotContain("SQLite", line);
    }
}
