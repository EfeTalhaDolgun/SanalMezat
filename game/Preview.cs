using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Godot;
using SanalMezat.Core.Game;
using SanalMezat.Core.Items;

namespace SanalMezat.Game;

/// <summary>
/// Screen texts shared by the live game and the preview, and the preview itself:
/// "-- --onizleme [anahtar] [--teklif]" shows the stream screen with a catalog item and sample data,
/// without touching the database (for design checks and screenshots).
/// </summary>
public static class Preview
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    /// <summary>What the tape at the top says: "sıradaki mezat" before bidding, "mezat açık · 40 sn" style never.</summary>
    public static string TapeText(AuctionMode mode, bool upcoming, TimeSpan duration)
    {
        var name = AuctionModes.DisplayName(mode).ToLower(Turkish);
        return upcoming ? $"sıradaki {name}, {duration.TotalSeconds:0} sn" : $"{name} açık";
    }

    /// <summary>The collection notebook's lines: rank, name, how many items (and legendaries).</summary>
    public static string Notebook(IEnumerable<(string Name, int Items, int Legendaries)> top)
    {
        var lines = top.Select((r, i) =>
        {
            var name = r.Name.Length > 12 ? r.Name[..11] + "…" : r.Name;
            return $"{i + 1}. @{name}  {r.Items}";
        }).ToList();
        return lines.Count == 0 ? "henüz boş.\nilk sayfa senin olsun." : string.Join("\n", lines);
    }

    public static Control Build(string[] args)
    {
        var key = args.SkipWhile(a => a != "--onizleme").Skip(1).FirstOrDefault(a => !a.StartsWith("--"))
                  ?? "telli-cay-bardagi";
        var entry = ItemCatalog.All.FirstOrDefault(i => i.Key == key) ?? ItemCatalog.All[0];
        var item = new AuctionItem("onizleme", entry.Name, entry.Rarity, entry.Story, entry.Key,
            RarityTable.StartingPrice(entry.Rarity), RarityTable.Duration(entry.Rarity));

        var screen = new StreamScreen();
        var bids = args.Contains("--teklif") || args.Contains("--satildi");
        screen.Ready += () =>
        {
            screen.ModeTape.Text = TapeText(AuctionMode.Normal, upcoming: !bids, item.Duration);
            screen.ItemName.Text = item.Name;
            screen.Story.Text = item.Story;
            screen.Card.ShowItem(item, item.StartingPrice);
            screen.Leaderboard.Text = Notebook(new[] { ("duman_kedi", 7, 1), ("eskici_ali", 5, 0), ("mavi.kus", 4, 0), ("nergis", 2, 0) });
            if (args.Contains("--notlar"))
            {
                screen.HostMessage.Text = "Yayıncıdan not: on dakika sonra efsanevi bir eşya geliyor.";
                screen.HostBox.Visible = true;
                screen.Paused.Visible = true;
            }
            if (!bids)
            {
                screen.Timer.Text = "teklifler 4 sn sonra";
                return;
            }
            screen.Timer.Text = "kalan 27 sn";
            screen.Hint.Text = $"Teklif için chat’e yaz: !{item.StartingPrice + 150}\nAltının: !bakiye   Eşyaların: !envanter";
            screen.Log.Text = "@eskici_ali teklif verdi\n@duman_kedi teklif verdi";
            // Two bids a moment apart, so the tag shows a struck price and the swing.
            var tree = (SceneTree)Engine.GetMainLoop();
            tree.CreateTimer(0.8).Timeout += () => screen.Card.SetBid(item.StartingPrice + 50, "eskici_ali");
            tree.CreateTimer(1.6).Timeout += () => screen.Card.SetBid(item.StartingPrice + 100, "duman_kedi");
            if (args.Contains("--satildi"))
                tree.CreateTimer(2.4).Timeout += () =>
                {
                    screen.Card.ShowSold("duman_kedi", item.StartingPrice + 100);
                    screen.Timer.Text = "";
                    screen.Hint.Text = "";
                    screen.ModeTape.Visible = false;
                };
        };
        return screen;
    }

    /// <summary>"-- --kartlar": one card per rarity, side by side, to compare stages and entrances.</summary>
    public static Control RarityCards()
    {
        var stall = new ColorRect { Color = Look.Ceviz };
        stall.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var grid = new GridContainer { Columns = 2 };
        grid.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        stall.AddChild(grid);
        var keys = new[] { "telli-cay-bardagi", "bakir-pusula", "gumus-cep-saati", "son-vapurun-cani" };
        foreach (var entry in keys.Select(k => ItemCatalog.All.First(i => i.Key == k)))
        {
            var card = new ItemCard { CustomMinimumSize = new Vector2(530, 470) };
            grid.AddChild(card);
            card.ShowItem(new AuctionItem(entry.Key, entry.Name, entry.Rarity, entry.Story, entry.Key,
                RarityTable.StartingPrice(entry.Rarity), RarityTable.Duration(entry.Rarity)));
        }
        return stall;
    }
}
