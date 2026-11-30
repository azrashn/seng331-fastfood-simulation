# Event Graph

Sahibi: Azra · Issue #2 · Notebook'a aktarılacak açıklama.
Varsayımlar: [`assumptions.md`](assumptions.md).

![Event graph](event-graph.png)

Kaynak: [`event-graph.drawio`](event-graph.drawio) (diagrams.net ile düzenlenebilir). İkisi de `python src/event_graph.py` ile aynı tanımdan üretilir; değişiklik yapılacaksa script düzenlenip yeniden çalıştırılmalı, yoksa PNG ile `.drawio` birbirinden ayrılır.

## Durum değişkenleri

| Değişken | Anlamı | Başlangıç |
|---|---|---|
| `Q_order` | Ortak sipariş kuyruğundaki müşteri sayısı. Kuyruk FIFO bir liste olarak tutulur ve her müşterinin kanalı (W/D) saklanır. | 0 |
| `B_order` | Meşgul sipariş alıcı sayısı (0…c) | 0 |
| `Q_walk`, `Q_drive` | Walk-in tezgâh / drive-through pencere kuyruğundaki müşteri sayısı (grafikte `Q_k`) | 0 |
| `B_walk`, `B_drive` | Meşgul walk-in / drive-through çalışan sayısı, 0…2 (grafikte `B_k`) | 0 |

Parametreler: `c` = sipariş alıcı sayısı (2, 3, 4), `s_k` = kanal k'nin çalışan sayısı (2), `k ∈ {W, D}`.

## Olaylar ve durum değişiklikleri

| Olay | Durum değişikliği | Planladığı olaylar |
|---|---|---|
| `Run` | Tüm `Q` ve `B` = 0 | `Arr_W` (t_aW sonra), `Arr_D` (t_aD sonra) |
| `Arr_W` | `Q_order += 1` (W kuyruğun sonuna) | `Arr_W` (t_aW sonra); `B_order < c` ise `StartOrder` (hemen) |
| `Arr_D` | `Q_order += 1` (D kuyruğun sonuna) | `Arr_D` (t_aD sonra); `B_order < c` ise `StartOrder` (hemen) |
| `StartOrder` | `Q_order −= 1`, `B_order += 1`; k = kuyruk başındaki müşterinin kanalı | `EndOrder(k)` (t_o sonra) |
| `EndOrder(k)` | `B_order −= 1`, `Q_k += 1` | `Q_order > 0` ise `StartOrder` (hemen); `B_k < s_k` ise `StartFulfill(k)` (hemen) |
| `StartFulfill(k)` | `Q_k −= 1`, `B_k += 1` | `EndFulfill(k)` (t_f sonra) |
| `EndFulfill(k)` | `B_k −= 1` (müşteri sistemden çıkar) | `Q_k > 0` ise `StartFulfill(k)` (hemen) |

Gecikmeler: t_aW ~ Üstel(2.5), t_aD ~ Üstel(3) (baz; diğer senaryolar için `PLAN.md` tablosu), t_o ~ Üçgen(1, 2, 3), t_f ~ max(0, Normal(5, 1.5)), hepsi dakika.

Notlar:
- Sipariş aşaması kanallar için ortak olduğundan `StartOrder` ve `EndOrder` tek düğümdür; kanal bilgisi `EndOrder`'a parametre `k` olarak geçer. Fulfillment aşaması her kanal için ayrı olduğundan `StartFulfill(k)` / `EndFulfill(k)` her k için bir kopya demektir.
- Sistemdeki müşteri sayısı: `L(t) = Q_order + B_order + Q_walk + B_walk + Q_drive + B_drive`.
- Simülasyon 480. dakikada durur (SimPy `env.run(until=480)`); bunun için ayrı bir olay düğümü yoktur.

## `events.csv` ile eşleme

| Event graph | `events.csv` `event` | `server_id` |
|---|---|---|
| `Arr_W`, `Arr_D` | `ARRIVE` (`channel` = `WALK` / `DRIVE`) | -1 |
| `StartOrder` | `ORDER_START` | sipariş kasası no |
| `EndOrder(k)` | `ORDER_END` | sipariş kasası no |
| `StartFulfill(k)` | `FULFILL_START` | kanal içi çalışan no |
| `EndFulfill(k)` | `FULFILL_END` | kanal içi çalışan no |

`Run` CSV'ye yazılmaz. Gecikmesiz (hemen) kenarlar yüzünden aynı `time` değerine sahip birden çok satır olabilir; örneğin boş sisteme gelen müşteride `ARRIVE` ve `ORDER_START` aynı andadır.
