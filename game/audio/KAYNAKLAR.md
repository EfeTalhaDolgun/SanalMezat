# Ses kaynakları

Bu klasördeki bütün sesler `art/gen_sounds.py` ile sinüs bileşenleri ve filtrelenmiş gürültüden **sentezlenir**.
Üçüncü taraf ses kaydı kullanılmaz, bu yüzden lisans takibi gerekmez. Sesi değiştirmek için script'i düzenle ve
`python art/gen_sounds.py` çalıştır.

| Dosya          | Ne zaman                    | Ne                                    |
| -------------- | --------------------------- | ------------------------------------- |
| `siradan.wav`  | Sıradan eşya tezgâha konur  | Ahşaba konan nesnenin "tok" sesi      |
| `nadir.wav`    | Keten kart kayarak gelir    | Kâğıt/kumaş sürtünmesi                |
| `muhur.wav`    | Nadir: mühür basılır        | Boğuk vuruş + mum çıtırtısı           |
| `destansi.wav` | Kadife tepsi gelir          | Kadife sürtünmesi + hafif pirinç tını |
| `efsanevi.wav` | Vitrin açılır               | İki kilit tıkırtısı + küçük el zili   |
| `teklif.wav`   | Etikete yeni teklif yazılır | Kalem cızırtısı                       |
| `satildi.wav`  | Satıldı mührü               | Tokmak + damga                        |

Dosyalar -6 dBFS tepe seviyesindedir; oyun bunları -12 dB'de çalar (toplam ≈ -18 dB, DESIGN.md).
