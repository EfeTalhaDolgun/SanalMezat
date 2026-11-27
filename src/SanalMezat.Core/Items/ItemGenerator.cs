namespace SanalMezat.Core.Items;

/// <summary>
/// Builds original items from word combinations. Deterministic for a given seed and
/// never repeats a name (including names passed in from earlier sessions).
/// </summary>
public sealed class ItemGenerator
{
    private const int PlainNameAttempts = 40;

    private static readonly string[] Adjectives =
    [
        "Kadim", "Paslı", "Parıltılı", "Unutulmuş", "Gümüş", "Bakır", "Kristal", "Gölgeli",
        "Buzdan", "Alevli", "Kayıp", "Gizemli", "Yorgun", "Neşeli", "Yıldızlı", "Ay Işıklı",
        "Fırtınalı", "Sessiz", "Çatlak", "Sihirli", "Rüzgârlı", "Zümrüt", "Yakut", "Obsidyen",
        "Bilge", "Şakacı", "Uykucu", "Dev", "Minik", "Efsunlu", "Yaldızlı", "Tozlu",
        "Sisli", "Şimşekli", "Kızıl", "Mavi", "Mor", "Kadife", "Demir", "Tahta",
    ];

    private static readonly (string Noun, string Icon)[] Nouns =
    [
        ("Kılıç", "sword"), ("Kalkan", "shield"), ("İksir", "potion"), ("Yüzük", "ring"),
        ("Muska", "amulet"), ("Pusula", "compass"), ("Fener", "lantern"), ("Parşömen", "scroll"),
        ("Taç", "crown"), ("Miğfer", "helmet"), ("Çizme", "boots"), ("Yay", "bow"),
        ("Asa", "staff"), ("Mücevher", "gem"), ("Harita", "map"), ("Anahtar", "key"),
        ("Tüy", "feather"), ("Pul", "scale"), ("Maske", "mask"), ("Kitap", "book"),
        ("Kadeh", "chalice"), ("Hançer", "dagger"), ("Çekiç", "hammer"), ("Pelerin", "cloak"),
        ("Küre", "orb"), ("Boru", "horn"), ("Çan", "bell"), ("Ayna", "mirror"),
        ("Eldiven", "gloves"), ("Kemer", "belt"), ("Mızrak", "spear"), ("Balta", "axe"),
        ("Kolye", "necklace"), ("Bilezik", "bracelet"), ("Kum Saati", "hourglass"), ("Teleskop", "telescope"),
        ("Fincan", "cup"), ("Saz", "instrument"), ("Tohum", "seed"),
    ];

    private static readonly string[] Epithets =
    [
        "Ay Kırığı", "Son Nefes", "Gece Bekçisi", "Fırtına Kalbi", "Sabah Yıldızı",
        "Kuzey Rüzgârı", "Sessiz Yemin", "Kızıl Şafak", "Derin Uyku", "Yıldız Avcısı",
        "Eski Dost", "Kayıp Şarkı", "Gök Gürültüsü", "Ebedi Alev", "Buz Tacı",
        "Rüya Kapısı", "Zaman Bekçisi", "Gölge Dansı", "Işık Tohumu", "İlk Bahar",
    ];

    private static readonly string[] Origins =
    [
        "Kuzey dağlarında", "Batık bir şehrin enkazında", "Unutulmuş bir kütüphanede",
        "Gezgin bir tüccarın sandığında", "Yıldızların düştüğü bir tarlada", "Eski bir kalenin bodrumunda",
        "Çöl kervanlarının izinde", "Sisli bir bataklıkta", "Bir demircinin örsünün altında",
        "Terk edilmiş bir fenerde", "Dev bir ağacın kovuğunda", "Bir masalcının cebinde",
    ];

    private static readonly string[] Deeds =
    [
        "Yüzyıllardır yeni sahibini bekliyor.", "Bir zamanlar bir kahramana eşlik etmiş.",
        "Geceleri hafifçe parladığı söylenir.", "Dokunanı gülümsettiği anlatılır.",
        "Hikâyesinin geri kalanını yeni sahibi yazacak.", "Kimse onu nasıl yapıldığını hatırlamıyor.",
        "Üzerinde okunamayan küçük işaretler var.", "Rüzgâr estiğinde hafifçe mırıldanır.",
        "Bir koleksiyoncunun en sevdiği parçasıymış.", "Sahibine cesaret verdiğine inanılır.",
    ];

    private readonly Random _random;
    private readonly HashSet<string> _usedNames;

    public ItemGenerator(int seed, IEnumerable<string>? existingNames = null)
    {
        _random = new Random(seed);
        _usedNames = new HashSet<string>(existingNames ?? [], StringComparer.OrdinalIgnoreCase);
    }

    public AuctionItem Next()
    {
        var rarity = RollRarity();
        var (name, icon) = UniqueName(rarity);
        var story = $"{Pick(Origins)} bulundu. {Pick(Deeds)}";

        return new AuctionItem(NewId(), name, rarity, story, icon,
            RarityTable.StartingPrice(rarity), RarityTable.Duration(rarity));
    }

    private Rarity RollRarity()
    {
        var rarities = Enum.GetValues<Rarity>();
        var roll = _random.Next(rarities.Sum(RarityTable.Weight));
        foreach (var rarity in rarities)
        {
            roll -= RarityTable.Weight(rarity);
            if (roll < 0)
                return rarity;
        }
        return Rarity.Common;
    }

    private (string Name, string Icon) UniqueName(Rarity rarity)
    {
        // Epic and Legendary items always carry an epithet; others only when plain names run out.
        var withEpithet = rarity >= Rarity.Epic;
        for (var attempt = 0; ; attempt++)
        {
            var (noun, icon) = Nouns[_random.Next(Nouns.Length)];
            var name = $"{Pick(Adjectives)} {noun}";
            if (withEpithet || attempt >= PlainNameAttempts)
                name += $" «{Pick(Epithets)}»";
            if (attempt >= PlainNameAttempts * 2)
                name += $" {attempt}"; // guaranteed termination once combinations run low

            if (_usedNames.Add(name))
                return (name, icon);
        }
    }

    private string NewId()
    {
        Span<byte> bytes = stackalloc byte[16];
        _random.NextBytes(bytes);
        return new Guid(bytes).ToString("N");
    }

    private string Pick(string[] options) => options[_random.Next(options.Length)];
}
