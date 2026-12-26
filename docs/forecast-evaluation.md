# Đánh giá dự báo số khách cho từng lịch khởi hành

Công thức và chỉ số ở [forecast-theory.md](forecast-theory.md). Bảng đầy đủ do máy sinh ở
[forecast-evaluation-results.md](forecast-evaluation-results.md).

## Cách đánh giá

- **Rolling-origin backtest** (`Backtester`): với mỗi lịch đã đi trong 9 tháng gần nhất, đứng ở mốc còn 30, 14 và 7
  ngày, dự báo chỉ bằng các lịch đã khởi hành trước mốc đó (không nhìn trước tương lai; test
  `The_backtest_never_learns_from_departures_that_had_not_left_at_the_origin`), rồi so với số cuối thật.
- Khoảng 10%–90% và rủi ro được tính đúng như khi chạy thật, trên lịch sử có tới mốc đó.
- "Thiếu khách" = số cuối (thật hoặc dự báo) nhỏ hơn `min_guests`.
- **Dữ liệu (26/12/2026, `saihanh_public`):** 3.966 lịch đã đi, trong đó 3.965 mô phỏng (seed `forecast-history.mjs`,
  77 tour, 24 tháng) và 1 lịch thật. Tập kiểm tra có 1.492 lịch (31/03/2026 – 25/12/2026); 78 lịch trong số đó thật sự
  thiếu khách.
- Engine SSA trên máy chạy (Mac Apple Silicon): SSA viết bằng C#, vì ML.NET `ForecastBySsa` cần Intel MKL, không có
  bản arm64.

### Chạy lại (không chạy trong CI)

```bash
cd backend
SAIHANH_FORECAST_EVAL=1 Database__Name=saihanh_public dotnet test --filter ForecastEvaluationRun
```

Lệnh chỉ đọc database, ghi lại `docs/forecast-evaluation-results.md` (đổi chỗ ghi bằng `SAIHANH_FORECAST_EVAL_OUT`) và
mất khoảng 10 giây.

## Kết quả tóm tắt

MAE (số khách), thấp hơn là tốt hơn; **in đậm** là tốt nhất ở mốc đó.

| Mốc | Naive | Pickup | Pickup × mùa vụ (SSA) | Thắng |
|---|---|---|---|---|
| Còn 30 ngày | 7,20 | **2,12** | 2,92 | Pickup |
| Còn 14 ngày | 3,48 | **1,26** | 1,38 | Pickup |
| Còn 7 ngày | 1,72 | 0,89 | **0,88** | Mùa vụ (hơn pickup 0,01: coi như hòa) |

| Mốc | Phương pháp | RMSE | MAPE | Độ phủ 10–90% | Precision / recall thiếu khách |
|---|---|---|---|---|---|
| 30 | naive / pickup / mùa vụ | 8,14 / 2,71 / 3,81 | 38,4% / 12,3% / 16,2% | 85% / 86% / 70% | 13%·100% / 62%·50% / 44%·60% |
| 14 | naive / pickup / mùa vụ | 4,03 / 1,66 / 1,88 | 18,8% / 7,3% / 7,8% | 89% / 89% / 83% | 29%·100% / 69%·77% / 67%·82% |
| 7 | naive / pickup / mùa vụ | 2,13 / 1,18 / 1,19 | 9,3% / 5,1% / 5,1% | 89% / 87% / 86% | 45%·100% / 75%·91% / 76%·94% |

Không lịch nào có số cuối bằng 0, nên MAPE tính trên đủ 1.492 lịch.

## Nhận xét

1. **Additive pickup tốt hơn naive rõ rệt ở mọi mốc.** MAE giảm 70% ở mốc 30 ngày, 64% ở mốc 14 ngày và 48% ở mốc 7
   ngày. Naive giả định bán đều trong 90 ngày, trong khi khách đặt dồn về cuối (đường cong (1 − d/90)^k, k > 1). Vì
   thế naive dự báo quá thấp, báo "thiếu khách" gần như mọi lịch: recall 100% nhưng precision chỉ 13–45%. Kết quả này
   khớp với Weatherford & Kimes (2003): pickup là mốc khó vượt.
2. **Hiệu chỉnh mùa vụ bằng SSA không giúp ở mốc xa.** Ở mốc 30 ngày nó còn kém pickup (MAE 2,92 so với 2,12; độ phủ
   chỉ 70%). Ở mốc 14 ngày gần bằng pickup, ở mốc 7 ngày hòa. Các nguyên nhân có thể:
   - Chuỗi tuần trộn nhiều tour cùng vùng có độ lấp đầy khác nhau.
   - Các đỉnh lễ (Tết, 30/4, 2/9) chỉ kéo dài vài ngày, chuỗi tuần 2 năm khó học.
   - Hệ số được nhân vào toàn bộ pickup, nên sai số lớn nhất ở mốc xa, đúng nơi pickup còn nhiều.
   - Khoảng dự báo của phương pháp mùa vụ dùng lại sai số của pickup (xấp xỉ ghi trong forecast-theory.md), nên hẹp
     hơn mức cần ở mốc 30 ngày.
3. **Khoảng dự báo hơi rộng.** Độ phủ của pickup 86–89% so với mục tiêu 80%: khoảng hơi thận trọng, chấp nhận được.
4. **Cảnh báo thiếu khách tốt dần khi gần ngày đi.** Pickup: precision/recall 62%/50% ở mốc 30 ngày, 75%/91% ở mốc 7
   ngày. Cảnh báo sớm 30 ngày nên đọc là "cần theo dõi", chưa phải căn cứ để hủy lịch.

**Chọn phương pháp chạy thật:** `Forecast:Method = pickup`, tốt nhất ở mốc 30 và 14 ngày (khi quản lý còn kịp xoay xở)
và gần như hòa ở mốc 7 ngày.

## Giới hạn

- **Dữ liệu mô phỏng.** Toàn bộ đánh giá chạy trên dữ liệu mô phỏng. Dữ liệu được sinh bằng một mô hình biết trước
  (độ lấp đầy × mùa vụ × xu hướng × nhiễu, đường cong luỹ thừa), nên con số cho thấy cách các phương pháp *hoạt động*
  và so sánh tương đối giữa chúng. Nó không chứng minh độ chính xác trên khách thật. Khi có 12–18 tháng đơn thật, chạy
  lại lệnh trên.
- **Engine SSA.** Kết quả mùa vụ ở trên là của SSA C# thuần. Trên máy có MKL (Windows/Linux x64), ML.NET
  `ForecastBySsa` sẽ chạy thay, và số liệu có thể lệch đôi chút.
