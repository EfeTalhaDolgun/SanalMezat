# Sanal Mezat

[![Tests](https://github.com/EfeTalhaDolgun/SanalMezat/actions/workflows/tests.yml/badge.svg)](https://github.com/EfeTalhaDolgun/SanalMezat/actions/workflows/tests.yml)
![.NET 8](https://img.shields.io/badge/.NET-8-512BD4)
![Godot 4.7](https://img.shields.io/badge/Godot-4.7-478CBF)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

TikTok LIVE için interaktif sanal koleksiyon oyunu. Ekrana tamamen orijinal, sanal bir eşya gelir;
izleyiciler ücretsiz oyun içi **Altın** ile chat'ten teklif verir, en yüksek geçerli teklifi veren eşyayı
koleksiyonuna alır. Godot 4.7 (C#) ile Windows EXE olarak çalışır.

![Nadirlik kartları: Sıradan, Nadir, Destansı, Efsanevi](docs/nadirlik-kartlari.jpg)

> **Durum:** Oyun sahte izleyici simülatörüyle uçtan uca çalışıyor ve testli; henüz gerçek bir canlı yayında kullanılmadı.
> TikTok bağlantısı resmi API izni bekliyor (bkz. [TikTok bağlantısı](#tiktok-bağlantısı-beklemede)).

<details>
<summary><b>English summary</b></summary>

**Sanal Mezat** ("Virtual Auction") is an interactive collectible game for TikTok LIVE. A hand-drawn, fully original
virtual item appears on screen and viewers bid in chat with free in-game gold; the highest valid bid wins the item.
There is no gambling, no loot boxes and no real-money value — gifts never affect the outcome.

- **Stack:** Godot 4.7 (C#) for the stream screen and host panel, a platform-independent .NET 8 core, SQLite persistence
- **Game logic:** auctions with anti-snipe, flash/boss/team-battle rounds, viewer polls, daily quests and achievements
- **Safety:** content filter with leetspeak/homoglyph normalisation, host-presence auto-pause, per-player data deletion
- **Reliability:** database backup on start, single-instance lock, a failed round is voided instead of corrupting data
- **Tests:** xUnit suite covering the core rules; in-memory and SQLite stores pass the same contract tests
- **Status:** runs end-to-end against a simulated crowd; not yet used on a real live stream. The TikTok adapter waits for
  official API access, and the event interface for it is documented below.

</details>

> Bu tamamen ücretsiz bir sanal koleksiyon oyunudur. Oyun içi Altın ve eşyaların parasal değeri yoktur.
> TikTok hediyeleri oyun sonucunu etkilemez. Yayın gerçek bir yayıncı tarafından yönetilir ve AI oyun spikeri kullanılır.

## Hızlı başlangıç

| Ne                          | Nasıl                                                                       |
| --------------------------- | --------------------------------------------------------------------------- |
| Oyunu çalıştır (geliştirme) | Godot 4.7 **.NET** sürümünü aç → `game/project.godot` → **F5**              |
| EXE üret                    | Aşağıdaki [EXE üretme](#exe-üretme) adımı → `builds/windows/SanalMezat.exe` |
| Testler                     | Repo kökünde `dotnet test`                                                  |

İki pencere açılır:

- **Oyun penceresi** (1080×1920 dikey, yarı boyutta gösterilir): izleyicilerin göreceği ekran.
- **Sunucu Paneli**: sadece yayıncı içindir. Kapanırsa oyun penceresinde **F1** ile geri gelir.

Oyun aynı anda yalnızca bir kez açılabilir; ikinci kopya "zaten açık" uyarısı verip hiçbir veriye dokunmadan kapanır.

## Yayın kurulumu (OBS / TikTok LIVE Studio)

1. Kaynak olarak **Pencere Yakalama → "Sanal Mezat"** oyun penceresini ekleyin. Sunucu panelini **eklemeyin**.
2. Tuval 1080×1920 (dikey). Pencere boyutu ne olursa olsun oyun ölçeklenir.
3. Spiker sesi Windows'un varsayılan ses çıkışından gelir; OBS'te **Masaüstü Sesi** açık olmalı.
4. Yayına başlamadan önce güncel TikTok LIVE, para kazanma ve topluluk kurallarını kontrol edin.

## Sunucu paneli

| Bölüm            | Ne yapar                                                                                                                                                                                                                              |
| ---------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| ✋ Buradayım     | Panelde 15 dk işlem olmazsa oyun **otomatik duraklar** (2 dk önce uyarı). Yayın asla gözetimsiz akmaz.                                                                                                                                |
| 📢 Ekrana mesaj  | Mesaj yayında keten bir kâğıt üstünde "Yayıncıdan not:" diye görünür; "Spikere okut" işaretliyse spiker de okur.                                                                                                                      |
| 🎙 AI spiker      | Sustur / bu cümleyi atla.                                                                                                                                                                                                             |
| Oyun akışı       | Duraklat/Devam (süreler donar), turu iptal et (kimseden Altın kesilmez).                                                                                                                                                              |
| Sıradaki tur     | Mezat, Flash (15 sn), Boss (2× fiyat, 90 sn), Sürpriz, Takım Savaşı. Eşya her zaman önce gösterilir.                                                                                                                                  |
| 🗳 Anket          | 3 aday eşya; izleyiciler `!oy 1/2/3` ile seçer (20 sn). Eşitlikte önceki seçenek kazanır.                                                                                                                                             |
| Bonus            | Bu yayında teklif veren herkese aynı miktar ücretsiz Altın.                                                                                                                                                                           |
| 🗑 Veri sil       | Ekrandaki adla ya da `id:KULLANICI_ID` ile oyuncunun tüm verisini siler (onay ister). Aynı adı kullanan birden fazla kişi varsa ID'leri listeler.                                                                                     |
| 🧪 Test araçları | "sen" olarak chat'e yazma, test hediyesi, sahte izleyici kalabalığı (TikTok bağlantısı yerine). Test oyuncuları `test:` ID'siyle tutulur, her açılışta ve **🧹 Test verilerini temizle** ile silinir; gerçek izleyicilere dokunulmaz. |

## İzleyici komutları

| Komut                | Açıklama                                                                                                           |
| -------------------- | ------------------------------------------------------------------------------------------------------------------ |
| `!500`               | 500 Altın teklif ver (minimum artış ve kişi başı bekleme süresi var). `!1.000`, `!1,000`, `!1000 altın` da geçerli |
| `!bakiye`            | Altın bakiyesi                                                                                                     |
| `!envanter`          | Koleksiyon özeti                                                                                                   |
| `!gorevler`          | Günlük görev ilerlemesi                                                                                            |
| `!kirmizi` / `!mavi` | Takım savaşında takıma katıl (tur başına bir kez)                                                                  |
| `!oy 2`              | Ankette 2. seçeneğe oy ver                                                                                         |

## Eşya görselleri

Eşyalar elle yazılmış sabit bir listeden gelir (`src/SanalMezat.Core/Items/ItemCatalog.cs`, 60 eşya). Her eşyanın
kendi hikâyesi ve guaj görünümlü çizimi vardır; çizimler bu projede SVG olarak çizilir (`art/items/<id>.svg`, hazır
resim yok, telif riski yok) ve `python art/build.py` ile `game/art/items/<id>.png` olarak üretilir. Görsel kuralların
tamamı [DESIGN.md](DESIGN.md) içinde.

Nadirlik eşyanın sergilendiği yeri, giriş anını ve sesini belirler: Sıradan çıplak tezgâhta, Nadir mühürlü keten
kartta, Destansı kadife tepside, Efsanevi camlı vitrinde.

Önizleme (veritabanına dokunmaz):

```powershell
& "builds\windows\SanalMezat.exe" -- --kartlar
& "builds\windows\SanalMezat.exe" -- --onizleme bakir-pusula --satildi
```

`--kartlar` dört nadirliğin kartını, `--onizleme <id>` yayın ekranının tamamını gösterir (`--teklif` teklif
gelişini, `--satildi` satış anını da oynatır; `--notlar` yayıncı notunu ve "duraklatıldı" kâğıdını gösterir).

## Oyun kuralları ve ekonomi

- Kazananı her zaman **en yüksek geçerli teklif** belirler. Şans, çark, loot box, bahis veya rastgele ödül yoktur.
- Son 5 saniyede gelen teklif süreyi uzatır. Sadece kazanandan Altın kesilir.
- Nadirlik (Sıradan / Nadir / Destansı / Efsanevi) sadece başlangıç fiyatını ve süreyi belirler.
- Takım savaşında kazanan takımın teklif veren üyeleri +50 Altın alır; kaybeden takımdan hiçbir şey kesilmez.
- **Altın sadece ücretsiz yollarla** kazanılır: başlangıç bakiyesi (1000), günlük oyun bonusu (+200, günün ilk kabul
  edilen teklifi), günlük görevler, koleksiyon başarımları, yayıncının herkese açık bonusları.
- Like, takip, paylaşım, normal chat mesajı veya **TikTok hediyesi Altın vermez** ve hiçbir avantaj sağlamaz.
  Hediyeler sadece teşekkür yazısı/sesi üretir (spiker teşekkürleri bekleme süreli, asla hediye istemez).
- Altın ve eşyalar paraya çevrilemez, satılamaz, takas edilemez, transfer edilemez.

## AI spiker

Varsayılan ses **Windows'un yerleşik Türkçe sesidir (Microsoft Tolga)**: ücretsiz, API anahtarı gerekmez.
Ses yoksa spiker sessize geçer, altyazılar çalışmaya devam eder
(Windows: Ayarlar → Saat ve dil → Konuşma → Ses ekle → Türkçe).

- Chat mesajları **asla** seslendirilmez; sadece oyun olayları (filtrelenmiş isimlerle) ve yayıncının yazdıkları okunur.
- Ekranın altındaki yasal metinde sürekli "AI destekli oyun spikeri, canlı yayıncı yönetiminde." cümlesi vardır.
- **ElevenLabs eklemek için:** `ISpeechService` (`src/SanalMezat.Core/Announcing/ISpeechService.cs`) arayüzünü uygulayan
  bir sınıf yazıp `Main.cs`'te `GodotSpeechService` yerine verin. API anahtarı **koda yazılmaz**;
  `ELEVENLABS_API_KEY` ortam değişkeninden okunmalıdır. Ticari kullanıma izin veren lisans gerekir.

## Veri ve gizlilik

- Veritabanı: `%APPDATA%\Godot\app_userdata\Sanal Mezat\sanalmezat.db` (SQLite, yerel).
- Sadece **en az bir kabul edilmiş teklifi olan** oyuncular saklanır: görünen ad, Altın, günlük bonus tarihi,
  kazanılan eşyalar, görev/başarım ilerlemesi. Sadece sohbet eden izleyiciler kaydedilmez; anket oyları saklanmaz.
- Panelden oyuncu bazında tam silme yapılabilir (oyuncu o an mezatta öndeyse tur bitene kadar bekletilir).
- **Yedek:** her açılışta veritabanının bir kopyası `...\Sanal Mezat\yedekler\` klasörüne alınır (son 10 tutulur).
  Geri yüklemek için oyunu kapatın ve istediğiniz yedeği `sanalmezat.db` adıyla üst klasöre kopyalayın.

## Hata durumunda

Beklenmeyen bir hata yayını düşürmez: ayrıntı `...\Sanal Mezat\hatalar.log` dosyasına yazılır, oyun duraklar ve
panelde sebebi görünür; sorun geçince **Devam et**. Bir turun sonucu kaydedilemezse (ör. disk dolu) tur geçersiz
sayılır, kimseden Altın kesilmez ve oyun sıradaki eşyayla devam eder.

## Moderasyon

`game/moderation/blocklist.txt` — her satıra bir kelime. Büyük/küçük harf, Türkçe karakter, leetspeak, araya konan
nokta/boşluk, uzatılmış harfler ve Kiril/Yunan benzeri harfler normalize edilerek eşleşir. Uygunsuz kullanıcı adları
"izleyici-xxxx" olarak maskelenir; linkler ve kontrol edilemeyen alfabelerdeki adlar gösterilmez.
Listeye masum kelimelerin içinde geçen kısa kökler eklemeyin; `ShippedBlocklistTests` yanlış pozitifleri yakalar.

## TikTok bağlantısı (beklemede)

Oyun şu an **sahte izleyici simülatörüyle** çalışır. TikTok LIVE verilerine yalnızca platformun izin verdiği
yöntemlerle erişilecek (TikTok LIVE Interactive Games başvurusu: https://cp-game.tiktok.com/interactive-game-registration).
Resmi olmayan chat/hediye kütüphaneleri TikTok Kullanım Koşulları'na aykırıdır ve kullanılmaz.

### Adapter nasıl yazılır

İzin alındığında oyun mantığına (`GameSession`, mezat, ekonomi) dokunmak gerekmez. Yapılacak iş, TikTok'tan gelen
veriyi oyunun platformdan bağımsız olaylarına çevirmektir.

1. Yeni bir proje açın (ör. `src/SanalMezat.TikTok`). Bu proje `SanalMezat.Core`'a referans verir, `game/SanalMezat.Game.csproj`
   de bu projeye referans verir.
2. `ILiveEventSource` arayüzünü (`src/SanalMezat.Core/Live/LiveEvents.cs`) uygulayın. TikTok'tan gelen her chat mesajı
   `ChatMessageEvent`, her hediye `GiftEvent` olarak `EventReceived` ile gönderilir. Teklifler ve komutlar (`!500`, `!bakiye`…)
   chat metninden oyun tarafından çözülür; adapter sadece metni olduğu gibi iletir.
3. `Main.cs`'te (`_Ready` içinde `_source` kurulan yer) adapter'ı da başlatın ve olaylarını **aynı kuyruğa** verin:
   `tiktok.EventReceived += e => _incoming.Enqueue(e);`. Kapanışta (`_ExitTree`) `StopAsync()` çağırın.

`SimulatedLiveEventSource`'u **silmeyin, değiştirmeyin de**: Sunucu Paneli'ndeki test araçları ("sen" olarak yazma,
test hediyesi, kalabalık) ona özel metotları kullanır (`InjectChat`, `InjectGift`, `CrowdEnabled`, `SetMinimumNextBid`).
İkisi yan yana çalışır; kalabalık kapalıyken simülatör sadece paneldeki test mesajlarını gönderir.

### Kurallar (oyun bunlara güvenir)

| Alan          | Kural                                                                                                                                                                                          |
| ------------- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| `EventId`     | Her TikTok olayı için benzersiz ve **sabit**. Aynı olay iki kez gelirse aynı ID ile gelmeli: oyun son 2048 ID'yi hatırlar ve tekrarı yok sayar (çift teklif olmaz).                            |
| `UserId`      | TikTok'un değişmeyen kullanıcı ID'si; **kullanıcı adı değil** (ad değişir, Altın ve koleksiyon ID'ye bağlıdır). `test:` ile başlayamaz; o ön ek test oyuncularınındır ve her açılışta silinir. |
| `DisplayName` | Ekranda görünen ad. Filtreyi oyun uygular (uygunsuz adlar maskelenir); adapter ham adı verir.                                                                                                  |
| Thread        | `EventReceived` herhangi bir thread'den çağrılabilir; oyun olayları ana thread'de işler. Adapter'da Godot API'si kullanmayın.                                                                  |
| Hediye        | `GiftEvent` sadece teşekkür üretir. Hediyeye, like'a, takibe veya paylaşıma Altın, avantaj ya da yeni olay türü **bağlanmaz** (bkz. Oyun kuralları ve ekonomi).                                |
| Gizli bilgi   | TikTok'un verdiği app key / secret / token **koda ve repoya yazılmaz**; ortam değişkeninden okunur (ör. `TIKTOK_APP_SECRET`).                                                                  |

Adapter'ı test etmek için `SimulatedLiveEventSource`'a ve `tests/SanalMezat.Core.Tests` içindeki `GameSession` testlerine
bakın; TikTok verisinden `LiveEvent` üreten çeviri kodu için de aynı projeye test ekleyin.

## Proje yapısı

```
src/SanalMezat.Core          Saf C# oyun mantığı (Godot'tan ve TikTok'tan bağımsız, test edilir)
  Auctions/                  Mezat kuralları, duraklatma, anti-snipe
  Game/                      GameSession, tur tipleri, takım savaşı, anket, görev/başarım, yayıncı varlığı
  Economy/ Storage/          Altın, ekonomi ayarları, IGameStore
  Items/ Moderation/         Eşya üretici, içerik filtresi
  Announcing/ Live/          Spiker metinleri + ISpeechService, platformdan bağımsız canlı olaylar
src/SanalMezat.Simulation    Sahte izleyici kalabalığı (geliştirme)
src/SanalMezat.Persistence   SQLite deposu (PRAGMA user_version migration'ları)
tests/SanalMezat.Core.Tests  xUnit testleri (in-memory ve SQLite store aynı sözleşme testlerinden geçer)
game/                        Godot projesi: yayın ekranı, sunucu paneli, OS TTS servisi
```

## EXE üretme

1. Godot 4.7.2 **.NET** export şablonlarını kurun (Editör → Proje → Dışa Aktar → "Dışa aktarma şablonlarını yönet").
2. Repo kökünde:

```powershell
& "<Godot_v4.7.2-stable_mono_win64_console.exe>" --headless --path game --export-release "Windows Desktop" ../builds/windows/SanalMezat.exe
```

`builds/windows/` klasörünün tamamı (EXE + `.pck` + `data_SanalMezat.Game_windows_x86_64`) birlikte dağıtılmalıdır.

## Lisans

Kod [MIT](LICENSE) lisanslıdır. Fontlar `game/fonts` içindeki OFL lisanslarıyla dağıtılır.
