# Olay Kaydı Formatı (SimPy → Unity)

Sahibi: Azra & Fatih. Gün 2 sonunda kesinleşir; sonrasında değişiklik üç kişinin onayıyla yapılır.

## Dosyalar

```
output/<senaryo_adi>/events.csv
output/<senaryo_adi>/meta.json
```

Senaryo adı örneği: `ot3_base`, `ot2_drive25`, `ot4_drive50` (ot = order taker sayısı).

## events.csv

- Ayraç: virgül. Ondalık ayraç: nokta. Başlık satırı var. UTF-8.
- Satırlar `time` değerine göre artan sıralı.
- Zaman birimi: **dakika** (simülasyon başlangıcından itibaren).

| Sütun | Tip | Açıklama |
|---|---|---|
| `time` | float | Olay zamanı (dk) |
| `customer_id` | int | Müşteri numarası (1'den başlar, kanallar ortak sayaç) |
| `channel` | string | `WALK` veya `DRIVE` |
| `event` | string | Aşağıdaki olay türlerinden biri |
| `server_id` | int | İlgili sunucu (0'dan başlar); kuyruk olaylarında `-1` |

### Olay türleri

| `event` | Anlamı | `server_id` |
|---|---|---|
| `ARRIVE` | Müşteri geldi, sipariş kuyruğuna girdi | -1 |
| `ORDER_START` | Sipariş alıcıyla hizmet başladı | sipariş kasası no |
| `ORDER_END` | Sipariş bitti, fulfillment kuyruğuna geçti | sipariş kasası no |
| `FULFILL_START` | Fulfillment başladı | kanal içi çalışan no |
| `FULFILL_END` | Müşteri sistemden çıktı | kanal içi çalışan no |

### Örnek

```csv
time,customer_id,channel,event,server_id
0.812,1,WALK,ARRIVE,-1
0.812,1,WALK,ORDER_START,0
2.104,2,DRIVE,ARRIVE,-1
2.104,2,DRIVE,ORDER_START,1
2.950,1,WALK,ORDER_END,0
2.950,1,WALK,FULFILL_START,0
4.310,2,DRIVE,ORDER_END,1
4.310,2,DRIVE,FULFILL_START,0
8.020,1,WALK,FULFILL_END,0
```

## meta.json

```json
{
  "scenario": "ot3_base",
  "seed": 42,
  "sim_length_min": 480,
  "warmup_min": 60,
  "order_takers": 3,
  "walk_servers": 2,
  "drive_servers": 2,
  "walk_mean_interarrival": 2.5,
  "drive_mean_interarrival": 3.0
}
```

## Notlar

- Animasyon için **tek replikasyon** yeterli (sabit seed). İstatistikler notebook'ta çoklu replikasyonla hesaplanır.
- Warm-up dahil tüm olaylar yazılır; Unity isterse `warmup_min`'den önceyi hızlı geçer.
- Unity, `ARRIVE` ile `ORDER_START` arası müşteriyi sipariş kuyruğunda, `ORDER_END` ile `FULFILL_START` arası kanal kuyruğunda gösterir.
