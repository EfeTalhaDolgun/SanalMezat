# Sanal Mezat — Tasarım Kararları

Seçilen yön: **Bitpazarı Tezgâhı**. Arayüz, görsel ve metinle ilgili her işte bu dosyaya uy. Buradan
sapmak gerekiyorsa önce bu dosyayı güncelle, sonra kodu değiştir.

## Hikâye

Yayın, bir eskicinin ahşap tezgâhının tepeden çekilmiş görüntüsü. Ürünler tezgâha tek tek konur;
her birinin ipe bağlı, keçeli kalemle yazılmış bir fiyat etiketi vardır. Eskici yıllardır bu işi
yapıyor: etiketlerde silinmiş fiyatlar, tezgâhta çay bardağı izi, kenarda maskeleme bandı. Hiçbir şey
yeni ve kusursuz değil.

Hedef his: **biri bunu eliyle hazırlamış, saatlerce uğraşmış.** Yayını izleyen durup baksın.

## Ekran

- Tuval **1080×1920** dikey. OBS'te pencere yakalamayla alınır, telefonda izlenir.
- Bütün ölçüler bu tuvale göredir (maketlerdeki 540 genişlik ×2).
- Ekran üç bölgedir: **üstte ürün sahnesi** (~%55), **ortada ad + hikâye**, **altta sayaç / teklif /
  defter + yasal metin**.
- Metin sola yaslıdır. Ortalanmış metin sadece etiketlerde ve "satıldı" bandında kullanılır.

## Renk

| Token          | Hex       | Kullanım                          |
| -------------- | --------- | --------------------------------- |
| `ceviz`        | `#2B1D14` | Tezgâh, ana arka plan             |
| `ceviz-acik`   | `#3A2719` | Ahşap damarının açık tonu         |
| `kraft`        | `#C9A675` | Fiyat etiketi                     |
| `kraft-kenar`  | `#8A6A3D` | Etiket kenarı, kâğıt gölgesi      |
| `murekkep`     | `#1A1A2E` | Keçeli kalem, ürün konturları     |
| `bant`         | `#E8D27A` | Maskeleme bandı, sayaç vurgusu    |
| `pas`          | `#9C4A1F` | Dikiş, uyarı, üstü çizilmiş fiyat |
| `keten`        | `#E6DCC6` | Nadir kartı, fiş kâğıdı           |
| `muhur`        | `#8F1D1D` | Mum mühür, "satıldı" damgası      |
| `kadife-yesil` | `#2F4A3A` | Destansı tepsisi                  |
| `kadife-bordo` | `#5A1A22` | Efsanevi vitrin içi               |
| `pirinc`       | `#C9A044` | Köşelik, künye (koyusu `#6E5420`) |
| `yazi`         | `#F1E6D0` | Tezgâh üstündeki ana metin        |
| `yazi-soluk`   | `#D9C9AA` | Hikâye metni                      |
| `yazi-yasal`   | `#BCA98A` | Yasal bilgilendirme               |

Kurallar:

- Saf siyah (`#000`) ve saf beyaz (`#FFF`) yok. En koyu `murekkep`, en açık `keten`.
- Gradient yalnızca ışık için (vitrin camı yansıması). Dekoratif gradient yok.
- Parlayan çerçeve / neon glow yok. Işık; cam, varak ya da pirinçten gelir.

## Yazı

| Rol                   | Font                          | Boyut (1080 tuval)                     |
| --------------------- | ----------------------------- | -------------------------------------- |
| Ürün adı              | Bricolage Grotesque ExtraBold | 104 px                                 |
| Hikâye, gövde         | Bricolage Grotesque Medium    | 40–42 px                               |
| Sayaç ("kalan 27 sn") | Kalam Bold                    | 64 px                                  |
| Etiket, bant, defter  | Kalam Bold                    | 44–80 px (etiketteki fiyat 104–120 px) |
| Yasal metin           | Bricolage Grotesque Medium    | en az 28 px                            |

- Kalam **yalnızca kısa el yazısı parçalarında**: fiyat etiketi, sayaç, bant üstü yazı, koleksiyon defteri,
  "satıldı" bandındaki isim. Teklif etikete eskici eliyle yazılır; sayaç da onun tezgâha düştüğü kısa nottur. Uzun metin Kalam'la yazılmaz; uzaktan okunmaz.
- İki font yeter. Üçüncü font eklenmez.
- Türkçe karakterlerin (ç ğ ı İ ö ş ü) ikisinde de çalıştığı maketle doğrulandı. Fontlar OFL lisanslı,
  `game/fonts/` altına TTF olarak eklenir ve lisans dosyası yanında durur.
- Büyük harfle yazılmış etiket yok. Nadirlik adları da cümle düzeninde yazılır: "Efsanevi", "EFSANEVİ" değil.

## El yapımı his

- **Düzensiz kenar:** Kâğıt, etiket, bant ve kart kenarları titrek çizilir. Titreme her eşya için sabit
  bir seed'le üretilir; her karede değişmez, kıpırdamaz.
- **Doku:** Ahşap damarı, kâğıt lifi, kadife tüyü. Dokular bir kez üretilip görüntü olarak kullanılır.
- **Kusur:** Her ekranda en az bir küçük kusur: bant ucu kalkık, etiket hafif eğik, tezgâhta çay
  bardağı izi, silinmiş eski fiyat. Ama tek ekranda üçten fazla dekoratif kusur olmaz.
- **Eğiklik:** Kâğıt parçaları −4° ile +4° arası döner. Hiçbir kâğıt tam düz değildir; hiçbir kâğıt 6°'den
  fazla eğik değildir (okunurluk).
- **El çizimi çerçeve ve ikon:** Çizgiler eşit kalınlıkta değildir; köşeler kapanmayabilir.

## Ürün görselleri

- **Teknik:** Guaj boya görünümü. Düz renk bölgeleri, belli fırça izi, kuru fırça vurgusu.
- **Kontur:** `murekkep` renginde, 1080 tuvalde **8–12 px**. Kalınlık çizgi boyunca değişir; köşelerde
  kalınlaşır.
- **Gölgelendirme:** Tek ışık sol üstten. Bir koyu ton bölgesi (sağ alt) + bir kuru fırça vurgusu
  (sol üst). Yumuşak airbrush gölge yok.
- **Renk sınırı:** Ürün başına **en fazla 5 renk** (kontur hariç). Renkler doygun değil, toprak tonlarına
  çekilmiş.
- **Arka plan:** Görselin kendisi şeffaf arka planlıdır; tezgâh, kart, tepsi veya vitrin oyun tarafından
  çizilir. Ürünün altına tek, sert kenarlı bir temas gölgesi düşer.
- **Kompozisyon:** Ürün hafif açılı (dümdüz önden değil), tuvalin %70'ini kaplar.
- **Hikâyedeki detay görselde görünür.** Açıklamada "kapağına Rize 1974 kazınmış" yazıyorsa o kazıntı
  çizimde vardır.
- **Boyut:** Her ürün 1024×1024 PNG, `game/art/items/<id>.png`.
- **Kaynak ve üretim:** Çizimin kaynağı `art/items/<id>.svg`. Ortak fırça/doku kiti `art/defs.svg`
  (`ink`, `edge`, `gouache`, `dry-v`, `dry-h`). PNG'ler `python art/build.py [id ...] [--sheet ad]` ile üretilir;
  PNG'yi elle düzenleme, SVG'yi düzenleyip yeniden üret. Her 10 üründe bir `--sheet` ile toplu kontrol yap.
- **Koyu malzeme** (demir, siyah lake) tezgâhta kaybolur: sol üst kenara sıcak bir kenar ışığı (`#b9a37e` civarı) ekle.

## Nadirlik

Nadirlik **dört şeyle** ayrışır: sergilendiği yer, ürünün işçiliği, giriş anı, ses. Renk tek başına
nadirlik anlatmaz.

|              | Sergilendiği yer                          | Ürünün işçiliği                           | Giriş anı                                                | Ses                                 |
| ------------ | ----------------------------------------- | ----------------------------------------- | -------------------------------------------------------- | ----------------------------------- |
| **Sıradan**  | Çıplak tezgâh, kraft etiket, bant parçası | Mat, çizik, aşınmış; vurgu yok            | Ürün tezgâha bırakılır, hafifçe sekip durur (0.4 sn)     | Ahşaba konan nesnenin "tok" sesi    |
| **Nadir**    | Dikiş izli keten kart, mum mühür          | Bir kuru fırça vurgusu, temiz kontur      | Kart kayarak gelir, mühür basılır (0.6 sn)               | Mühür basma sesi                    |
| **Destansı** | Yeşil kadife tepsi, pirinç köşelikler     | İki vurgu, cilalı yüzey, ince süsleme     | Tepsi alttan kayarak gelir (0.7 sn)                      | Kadife sürtünmesi + hafif metal tın |
| **Efsanevi** | Camlı vitrin, bordo kadife, pirinç künye  | Varak işleme, oyma detay, en zengin palet | Vitrin kapağı açılır, camdan tek bir ışık geçer (1.2 sn) | Vitrin kilidi + küçük el zili       |

- Efsanevi en az iki ayrı şeyle destansıdan ayrılır (vitrin + varak). Farkı yalnızca renk olamaz.
- Etikette nadirlik adı el yazısıyla yazılır: sıradanda bant üstüne, nadirde mührün yanına, destansıda
  tepsi kenarındaki küçük karta, efsanevide pirinç künyeye kazınmış.
- Sesler kısa (≤ 1.5 sn) ve yayın sesini bastırmaz (−18 dB civarı). CC0 kaynaktan ya da sentezle; kaynak
  ve lisans `game/audio/KAYNAKLAR.md` içinde yazılır.

## Kritik anlar

### Ürün kartı (önizleme ve mezat sırasında)

```
┌────────────────────────────────────┐
│ ▭bant: sıradaki mezat              │
│ ┌──────────────────────────┐       │
│ │   nadirlik zemini         │ ○─ip─┐│
│ │   (tezgâh/keten/tepsi/   │ ┌────┴┐│
│ │    vitrin)               │ │kraft││
│ │        [ürün]            │ │ 200 ││
│ │                          │ └─────┘│
│ │ (mühür / künye)          │       │
│ └──────────────────────────┘       │
│ Bakır Pusula            (104 px)   │
│ Kapağının içine biri çakıyla…      │
│ (hikâye, en fazla 3 satır)         │
│                                    │
│ teklifler 4 sn sonra  ┌fiş─────────┐│
│                       │koleksiyon  ││
│                       │defteri 1..3││
│                       └╲╱╲╱╲╱╲╱╲╱╲╱┘│
│ yasal metin (28 px)                │
└────────────────────────────────────┘
```

### Teklif artışı

```
etiket:   ┌──────────┐        ┌──────────┐
          │   450    │  ───▶  │  4̶5̶0̶     │   eski fiyatın üstü pas renkli
          │ Altın'dan│        │  520     │   keçeli kalemle tek çizgiyle çizilir,
          └──────────┘        │ @duman_k │   yeni fiyat altına yazılır (0.3 sn),
                              └──────────┘   etikette en fazla 2 eski fiyat görünür.
```

- Etiket kısa bir an sallanır (±3°, 0.4 sn). Ekran sarsılmaz, flaş yok.
- Teklif veren kullanıcının adı etikete küçük el yazısıyla eklenir.

### Satıldı

```
┌────────────────────────────────────┐
│ ┌──────────────────────────┐       │
│ │        [ürün]            │       │
│ │   ╔══════════════════╗   │       │   kırmızı mum mühür ürünün üstüne
│ │   ║   SATILDI        ║◀──┼── eğik │   eğik basılır (−8°), mürekkep hafif
│ │   ║   @duman_kedi    ║   │       │   taşmış; alttaki isim Kalam'la.
│ │   ║   520 Altın      ║   │       │
│ │   ╚══════════════════╝   │       │
│ └──────────────────────────┘       │
│ etiket ipten koparılmış, köşede    │
└────────────────────────────────────┘
```

- "Satıldı" damgası tek seferlik bir basma animasyonudur (0.25 sn büyüyüp oturur). Ses: tokmak + damga.
- "SATILDI" damga metnidir; büyük harf kuralının tek istisnasıdır (gerçek damgalar böyle yazar).
- Damga 3 sn ekranda kalır, sonra ürün tezgâhtan kayarak çıkar.
- Damga ekrandayken "satıldı" başka hiçbir yerde yazmaz: üstteki bant gizlenir, sayaç satırı boş kalır.

## Hareket

- Sürekli dönen, yanıp sönen, nabız atan hiçbir şey yok.
- Her an tek bir hareket olur: giriş, teklif ya da satış. Aynı anda iki animasyon oynamaz.
- Boşta ekranda yalnızca sayaç değişir.

## Asla yapma

- Parlayan (glow) çerçeve, neon, dönen ışık hüzmesi, uçuşan parıltı yıldızları (✦ ★).
- Arayüzde emoji (🥉 🎙 📢 ✋ vb.). İkon gerekiyorsa el çizimi olur.
- Lacivert kart + yuvarlak köşe + renkli kenarlık "oyun nadirlik kartı" şablonu.
- Gri / mavi / mor / altın nadirlik renk kodlaması tek başına nadirlik anlatımı olarak.
- Godot varsayılan fontu (`ThemeDB.FallbackFont`) ve varsayılan gri arka plan.
- Inter, Roboto, Arial, Poppins ve üçüncü bir font.
- Büyük harfli etiketler, harf aralığı açılmış başlıklar ("SIRADAKİ · MEZAT").
- Orta noktayla birleştirilmiş bilgi dizileri ("Destansı · 350 Altın · 50 sn").
- Düz poligon + eşit konturlu clip-art ikon; yumuşak airbrush gölge; doygun saf renkler.
- Aynı bilginin iki kez yazılması ("Teklifler birazdan açılıyor" + "Teklifler 4 sn içinde açılıyor").
- Ekran sarsıntısı, beyaz flaş, ekranın yarısından fazlasını kaplayan efekt.
- Her karede değişen titreme ("boiling line"); titreme sabit seed'lidir.
- Ürün açıklamalarında "Bu eşsiz…", "Efsaneye göre…" gibi kalıp açılışlar.
- Gerçek bir markayı, kişiyi veya var olan bir oyunun eşyasını taklit eden ürün.
