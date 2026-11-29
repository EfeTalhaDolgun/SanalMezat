# Sanal Mezat

TikTok LIVE için interaktif sanal koleksiyon oyunu. Ekrana tamamen orijinal, sanal bir eşya gelir;
izleyiciler ücretsiz oyun içi **Altın** ile chat'ten teklif verir, en yüksek geçerli teklifi veren eşyayı
koleksiyonuna alır. Godot 4.7 (C#) ile Windows EXE olarak çalışır.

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

İzin alındığında: `ILiveEventSource` (`src/SanalMezat.Core/Live/LiveEvents.cs`) arayüzünü uygulayan bir adapter yazıp
`Main.cs`'te `SimulatedLiveEventSource` yerine verin. GameCore'a dokunmak gerekmez. Adapter olayları herhangi bir
thread'den gönderebilir; oyun bunları ana thread'de sıraya alır.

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
