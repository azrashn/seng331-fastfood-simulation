# Varsayımlar ve Modelleme Kararları

Sahibi: Azra · Issue #1 · Notebook'un "Varsayımlar" bölümüne aktarılacak metin.
Sayılar ve senaryo tablosu [`PLAN.md`](PLAN.md) ile aynıdır; ikisi çelişirse `PLAN.md` geçerlidir.

## 1. Sistem yapısı

- Restorana iki tür müşteri gelir: **walk-in** (yaya) ve **drive-through** (araçlı). Her drive-through aracı tek müşteri sayılır.
- **Sipariş alıcılar iki kanal için ortaktır.** Baz senaryoda 3 sipariş alıcı vardır (faktör: 2, 3, 4).
- Gelen her müşteri, kanalı ne olursa olsun **tek bir ortak sipariş kuyruğuna** girer. Kuyruk disiplini **FIFO**'dur; boşalan ilk sipariş alıcı kuyruğun başındaki müşteriyi alır.
- Siparişten sonra müşteri kendi kanalının fulfillment aşamasına geçer:
  - Walk-in: 2 çalışan, kendi FIFO kuyruğu (tezgâh).
  - Drive-through: 2 çalışan, kendi FIFO kuyruğu (pencere).
- Kanallar arası geçiş yoktur; walk-in çalışanı drive-through müşterisine hizmet vermez, tersi de geçerlidir.

## 2. Sipariş alıcının bırakılması

- Sipariş alıcı, **sipariş bittiği anda** serbest kalır ve sıradaki müşteriyi alabilir.
- Müşteri aynı anda kanalının fulfillment kuyruğuna geçer. Fulfillment kuyruğu dolu olsa bile sipariş alıcıyı bloke etmez (kuyruk kapasitesi sınırsız, bkz. §6).
- Sipariş alma ve fulfillment ardışıktır: hazırlık, sipariş bitmeden başlamaz.

## 3. Olasılık dağılımları

| Büyüklük | Dağılım | Ortalama |
|---|---|---|
| Walk-in gelişler arası süre | Üstel | 2.5 dk (baz) |
| Drive-through gelişler arası süre | Üstel | 3.0 dk (baz) |
| Sipariş süresi (her iki kanal) | Üçgen(min 1, mod 2, max 3) dk | 2 dk |
| Fulfillment süresi (her iki kanal) | Normal(μ = 5, σ = 1.5) dk | 5 dk |

- İki kanalın geliş süreçleri birbirinden bağımsız Poisson süreçleridir.
- **Normal dağılımdan negatif değer gelirse 0'a kırpılır:** `max(0, X)`. Bunun olasılığı P(X < 0) = Φ(−5/1.5) = Φ(−3.33) ≈ 0.0004'tür. Bu yüzden kırpmanın ortalamaya etkisi ihmal edilebilir; analitik hesaplarda ortalama 5 dk alınır.
- Sipariş ve fulfillment süreleri her müşteri için bağımsız çekilir.

## 4. Drive-through oranı faktörü

Ödev drive-through oranını değiştirmeyi ister ama toplam talebin ne olacağını söylemez. Karar: **toplam geliş hızı sabit tutulur**, yalnızca bu toplamın kanallara bölünüşü değişir. Böylece senaryolar arasındaki fark yük artışından değil, karışımdan gelir.

- Baz toplam hız: λ = 1/2.5 + 1/3 = 0.400 + 0.333 = **0.733 müşteri/dk**.
- Baz senaryoda drive-through payı 0.333 / 0.733 ≈ **%45**.
- %25 ve %50 senaryolarında drive-through hızı = pay × 0.733, walk-in hızı = kalan.

| Senaryo | Walk-in ort. aralık | Drive ort. aralık | Walk-in ρ | Drive ρ |
|---|---|---|---|---|
| Baz (≈%45) | 2.50 dk | 3.00 dk | 1.00 | 0.83 |
| %25 drive | 1.82 dk | 5.45 dk | 1.375 | 0.458 |
| %50 drive | 2.73 dk | 2.73 dk | 0.917 | 0.917 |

Fulfillment kullanımı: ρ = λ_kanal × 5 / 2.

Sipariş alıcı kullanımı tüm senaryolarda aynıdır, çünkü toplam hız sabittir: ρ = 0.733 × 2 / c → c = 2 için 0.733, c = 3 için 0.489, c = 4 için 0.367. Yani darboğaz sipariş aşaması değil, walk-in fulfillment'tır.

## 5. Kararsızlık ve sonlu ufuk

- Baz senaryoda walk-in fulfillment için **ρ = 1.0**, %25 senaryosunda **ρ = 1.375**. ρ ≥ 1 olduğunda kuyruğun kararlı bir dengesi yoktur; walk-in tezgâh kuyruğu zamanla büyür.
- Bu bir model hatası değil, **sistemin bir bulgusudur**: verilen parametrelerle walk-in tezgâhı talebi karşılayamaz. Q(t) grafikleriyle gösterilip raporlanır.
- Kararlı bir denge olmadığı için uzun dönem (steady-state) ortalamaları anlamlı değildir. Bu yüzden simülasyon **sonlu ufukla** çalıştırılır: bir vardiya = **480 dk**. Raporlanan ortalamalar bu vardiyaya aittir.
- Sipariş sayısı faktörü (2, 3, 4) walk-in ρ'yu değiştirmez; bu senaryolarda da büyüme beklenir.

## 6. Diğer varsayımlar

- Kuyruk kapasiteleri sınırsızdır; drive-through şeridi de dahil.
- Müşteri kuyruktan vazgeçmez (balking/reneging yok) ve kuyruk değiştirmez.
- Sunucular vardiya boyunca kesintisiz çalışır; mola veya arıza yoktur.
- t = 0'da sistem boştur, tüm sunucular boştadır.
- Birden çok sunucu boştaysa en küçük numaralı sunucu hizmete başlar (yalnızca `server_id` kaydı için; sonuçları etkilemez).
- Vardiya sonunda (480. dk) sistemde kalan müşteriler istatistiğe yalnızca o ana kadarki süreleriyle (zaman-ortalamalı metrikler) girer; tamamlanmamış müşteriler gecikme ve sistem süresi ortalamalarına katılmaz.

## 7. Warm-up

- Warm-up süresinin **ön tahmini 60 dk**'dır. İstatistikler bu süreden sonra toplanır.
- Kesin değer pilot replikasyonlarla Welch yöntemiyle belirlenir (Sıla, #15). Değer değişirse bu belge ve `meta.json`'daki `warmup_min` güncellenir.
- Not: ρ ≥ 1 olan senaryolarda walk-in kuyruğu dengeye oturmadığı için warm-up yalnızca başlangıçtaki boş sistem etkisini atmak içindir; bu kuyruk için "kararlı hâl" iddia edilmez.
