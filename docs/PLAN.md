# SENG-331 Proje 3 — Detaylı Plan

**Proje:** Fast-Food Restaurant with Drive-Through and Walk-In
**Ekip:** Azra Şahin, Fatih Oğuz Kaya, Sıla Yıldırım
**Süre:** 7 gün — 30 Kasım (Pzt) → 6 Aralık (Paz)
**Bonus:** Unity 2D animasyon (%10) — tamamı Azra'da

---

## 1. Model özeti

| Bileşen | Değer |
|---|---|
| Sipariş alıcı (ortak) | 3 sunucu (faktör: 2, 4) |
| Walk-in fulfillment | 2 çalışan |
| Drive-through fulfillment | 2 çalışan |
| Walk-in gelişler | Üstel, ortalama 2.5 dk |
| Drive-through gelişler | Üstel, ortalama 3 dk |
| Sipariş süresi | Üçgen(1, 2, 3) dk |
| Fulfillment süresi | Normal(5, 1.5) dk, negatifse 0'a kırpılır |

**Akış:** Geliş → ortak sipariş kuyruğu (FIFO) → sipariş alıcı → kanalın fulfillment kuyruğu → fulfillment çalışanı → çıkış.

### Kararlar

- **Drive-through oranı:** Toplam geliş hızı sabit (0.4 + 0.333 = 0.733/dk). %25 ve %50 senaryolarında drive-through payı bu toplamın oranıdır.

| Senaryo | Walk-in ort. aralık | Drive ort. aralık | Walk-in ρ | Drive ρ |
|---|---|---|---|---|
| Baz (≈%45) | 2.50 dk | 3.00 dk | 1.00 | 0.83 |
| %25 drive | 1.82 dk | 5.45 dk | 1.375 | 0.458 |
| %50 drive | 2.73 dk | 2.73 dk | 0.917 | 0.917 |

- **Kararsızlık bulgusu:** Baz senaryoda walk-in ρ = 1.0, %25 senaryoda 1.375. Kuyruk zamanla büyür; Q(t) grafikleriyle gösterilip bulgu olarak raporlanır. Bu yüzden simülasyon **sonlu ufuklu** (ör. 8 saatlik vardiya = 480 dk) çalıştırılır.
- **Warm-up:** Pilot çalıştırmada Welch yöntemiyle belirlenir (ön tahmin 60 dk).
- **Güven düzeyi:** %95. Pilot replikasyon n₀ = 10.
- **Replikasyon sayısı:** n = n₀ · (h₀ / β)², h₀ = pilot yarı-genişlik, β = hedef hata payı.

### Deney tasarımı

3 (sipariş alıcı: 2, 3, 4) × 3 (oran: baz, %25, %50) = **9 senaryo**.

---

## 2. İş bölümü

| Kişi | Alan | Ana çıktılar |
|---|---|---|
| **Azra** | Modelleme + **Unity (tamamı)** | Varsayımlar, event graph, olay kaydı formatı, Unity 2D oynatıcı, demo videosu |
| **Fatih** | SimPy kodu + grafikler | Model, metrik toplama, olay kaydı dışa aktarımı, B(t)/Q(t) grafikleri |
| **Sıla** | İstatistik + deneyler + notebook | Doğrulama, warm-up, güven aralıkları, β, 9 senaryo, notebook birleştirme, slaytlar |

Azra modelleme işini 1–2. günde bitirir, 3. günden itibaren yalnızca Unity'ye odaklanır. Unity, Fatih'in gerçek CSV'si gelmeden **sahte (mock) CSV** ile başlar, bu yüzden kimseyi beklemez.

---

## 3. Günlük takvim

| Gün | Tarih | Azra | Fatih | Sıla |
|---|---|---|---|---|
| 1 | 30 Kas Pzt | #1 Varsayımlar, #2 event graph taslağı | #10 SimPy iskeleti | Metrik tanımları, #14 analitik hesaplar |
| 2 | 1 Ara Sal | #2 event graph final, **#3 CSV formatı (Fatih ile)** | #11 süreçler + metrik toplama | #14 doğrulama kodu |
| 3 | 2 Ara Çar | #4 Unity kurulum + sahne, #5 CSV okuyucu (mock) | #12 olay kaydı dışa aktarma | #15 warm-up + pilot |
| 4 | 3 Ara Per | #5 zaman çizelgesi, #6 müşteri hareketi | #13 B(t), Q(t) grafikleri | #15 pilot güven aralıkları |
| 5 | 4 Ara Cum | #6 kuyruklar, #7 HUD + kontroller | Kod düzeltmeleri, Sıla'ya destek | #16 β ve düzeltilmiş CI, #17 senaryolar |
| 6 | 5 Ara Cmt | #8 senaryo seçimi, #9 build | Grafikleri notebook'a ekleme | #17 sonuç tabloları, #18 notebook |
| 7 | 6 Ara Paz | #9 demo videosu, notebook'a gömme | Son kod kontrolü | #19 slaytlar, prova (herkes) |

### Kontrol noktaları

- **Gün 2 sonu:** CSV formatı (`docs/event-log-format.md`) kesinleşir. Sonrasında değişiklik yalnızca üç kişinin onayıyla.
- **Gün 3 sonu:** Fatih ilk gerçek `events.csv`'yi paylaşır; Azra mock yerine onu kullanır.
- **Gün 5 sonu (Unity):** Müşteriler hareket ediyor ve sayaçlar doğru değilse #8 (senaryo seçimi) iptal edilir, tek senaryoyla devam edilir.
- **Gün 6 sonu:** Zorunlu çıktılar (CI, grafikler, senaryolar) bitmiş olmalı. Animasyon zorunlu çıktıların önüne geçmez.

---

## 4. Unity planı (Azra)

### Mimari

SimPy simülasyonu çalıştırır ve olayları `events.csv`'ye yazar. Unity yalnızca bu dosyayı **oynatır**; simülasyon mantığı Unity'de yoktur. Böylece animasyon ile notebook'taki sonuçlar birebir aynı kalır.

```
SimPy (notebook)  →  output/<senaryo>/events.csv + meta.json  →  Unity (StreamingAssets)  →  oynatıcı
```

### Sahne yerleşimi (2D, üstten görünüm)

```
 [Walk-in kapısı] → [Sipariş kuyruğu] → [3 Sipariş kasası] → [Walk-in tezgâh kuyruğu] → [2 Walk-in çalışan] → çıkış
 [Drive yolu]     ↗                                        ↘ [Drive pencere kuyruğu]  → [2 Drive çalışan]  → çıkış
```

- Walk-in müşteri: daire (mavi). Drive-through: dikdörtgen araç (turuncu).
- Sunucu: kare; boşken gri, meşgulken yeşil.
- Basit şekiller yeterli; sprite/asset aramaya zaman harcanmaz.

### Script'ler

| Script | Görev |
|---|---|
| `EventLogLoader.cs` | `StreamingAssets/events.csv` ve `meta.json` okur, olayları zamana göre sıralar |
| `SimClock.cs` | Simülasyon saatini yönetir; oynat/durdur, hız (1×, 5×, 20×, 60×) |
| `EventPlayer.cs` | Saat ilerledikçe sıradaki olayları tetikler |
| `CustomerAgent.cs` | Müşteri nesnesi; hedef noktaya yumuşak hareket (Lerp) |
| `QueueLane.cs` | Kuyruktaki sırayı ve slot pozisyonlarını yönetir |
| `ServerStation.cs` | Sunucu durumu (boş/meşgul) ve renk |
| `HudController.cs` | Sim saati, kuyruk uzunlukları, meşgul sunucular, tamamlanan müşteri sayısı |
| `ScenarioSelector.cs` | (İsteğe bağlı) Dropdown ile senaryo klasörü seçimi |

### Teknik notlar

- Unity 2022.3 LTS veya 6 LTS, 2D (URP) şablonu. Sürüm `ProjectSettings/ProjectVersion.txt` ile repoda sabitlenir.
- Unity projesi repoda `unity/` klasöründe; Unity'nin `.gitignore` şablonu kullanılır (`Library/`, `Temp/`, `Logs/`, `Build/` hariç tutulur).
- CSV okuma için harici paket gerekmez (`File.ReadAllLines` + `Split(',')`, `CultureInfo.InvariantCulture`).
- Olaylardan hesaplanan sayaçlar, Fatih'in Python'daki Q(t)/B(t) değerleriyle aynı anlarda karşılaştırılır (doğrulama).

### Teslim

- `unity/` klasöründe proje kaynağı, Windows build'i zip olarak Release'e.
- 60–90 saniyelik ekran kaydı (`docs/media/demo.mp4` veya GIF) notebook'a gömülür.
- Sunumda canlı demo; yedek olarak video.

---

## 5. Teslim kontrol listesi

- [ ] Event graph (notebook'ta görsel)
- [ ] SimPy kodu, yorumlu
- [ ] Her kuyruk için ortalama gecikme
- [ ] Ortalama sistem süresi (walk-in ve drive ayrı)
- [ ] Her kuyruk için zaman-ortalamalı sayı, sistemdeki zaman-ortalamalı sayı
- [ ] Her hizmet noktası için kullanım + B(t) grafikleri
- [ ] Her kuyruk için Q(t) grafikleri
- [ ] Çoklu replikasyon, %95 CI (tüm kuyruklar)
- [ ] β'ya göre replikasyon sayısı ve düzeltilmiş CI
- [ ] 9 senaryo faktör analizi
- [ ] Unity animasyonu + video (bonus)
- [ ] Sunum slaytları
