# Dự báo số khách cho từng lịch khởi hành: cơ sở lý thuyết

Bài toán: với mỗi lịch khởi hành còn bán, dự báo **số khách đã thanh toán tại ngày khởi hành** (gọi là *số cuối*),
kèm khoảng dự báo và xác suất số cuối thấp hơn `min_guests`. Hệ thống chỉ dự báo và cảnh báo; quyết định (khuyến mãi,
ghép đoàn, đổi ngày, hủy lịch) vẫn do quản lý. Code nằm ở `backend/src/TravelHub.Api/Features/Forecast/`.

## Ký hiệu

| Ký hiệu | Nghĩa |
|---|---|
| d | Số ngày còn lại tới ngày khởi hành (mốc dự báo); d = 0 là ngày khởi hành |
| B(d) | Số khách đã thanh toán tích lũy khi còn d ngày (đường cong đặt chỗ, dạng bậc thang) |
| F = B(0) | Số cuối |
| C, m | Sức chứa (`capacity`) và số khách tối thiểu (`min_guests`) |
| H | Số ngày mở bán, cố định 90 (`ForecastRules.SalesWindowDays`) |
| R | Tập lịch tham chiếu (lịch đã đi dùng để học) |

**Đường cong đặt chỗ.** Mỗi đơn tour `confirmed`/`completed` góp số khách hiện tại của đơn (người lớn + trẻ em, nên
hủy bớt khách đã được trừ) vào ngày Việt Nam muộn hơn giữa lần thanh toán cuối (`payments.paid_at`) và lần đổi ngày
cuối sang lịch này (`booking_changes`). B(d) đọc theo bậc thang: giá trị của lần quan sát gần nhất *không sau* mốc d
(`DepartureCurve.PaidAt`). Một xấp xỉ cần biết: đơn bị hủy bớt khách được tính bằng số khách sau khi hủy ngay từ lúc
thanh toán.

**Lịch tham chiếu R** (`PickupModel.Reference`). Ưu tiên các lịch đã đi *cùng tour*. Nếu ít hơn 8 lịch
(`ForecastRules.MinSamples`) thì lùi về các lịch *cùng vùng và cùng số ngày đi*, rồi về *toàn bộ*. Toàn bộ vẫn ít
hơn 8 thì trả "Chưa đủ dữ liệu để dự báo", không đưa ra con số. Chỉ dùng lịch có ngày khởi hành trước ngày dự báo,
nên không nhìn trước tương lai.

## Ba phương pháp

### 1. Naive (mốc so sánh)

Giả định tốc độ bán đều trong H ngày:

  F̂ = min(C, B(d) · H / (H − d)),  chỉ xác định khi d < H.

### 2. Additive pickup (Weatherford & Kimes, 2003)

*Pickup* của một lịch đã đi tại mốc d là số khách nó nhận thêm từ lúc còn d ngày tới ngày đi: P_r(d) = F_r − B_r(d).
Dự báo cộng pickup trung bình của R vào số hiện tại:

  P̄(d) = (1/|R|) Σ_{r∈R} (F_r − B_r(d)),  F̂ = clamp(B(d) + P̄(d), B(d), C).

`clamp` giữ dự báo không thấp hơn số đã thanh toán và không vượt sức chứa. Phương pháp cộng (additive) được
Weatherford & Kimes đánh giá là ổn định và chính xác nhất trong nhóm pickup cho dữ liệu đặt phòng khách sạn.

### 3. Pickup hiệu chỉnh mùa vụ bằng SSA

Nhu cầu du lịch có mùa (Tết Nguyên Đán, 30/4–1/5, hè, 2/9). Dựng chuỗi theo tuần y_1…y_N (N = 104 tuần, hai chu kỳ
năm). y_t là số cuối trung bình của các lịch cùng vùng khởi hành trong tuần t; tuần không có lịch lấy giá trị trung
bình của chuỗi (`SeasonalAdjuster.WeeklySeries`). SSA dự báo ŷ cho tuần khởi hành (cách cuối chuỗi h tuần, h ≤ 52);
hệ số mùa vụ là

  s = clamp(ŷ_{N+h} / ȳ, 0,5, 1,5),  F̂ = clamp(B(d) + s · P̄(d), B(d), C).

Giới hạn [0,5; 1,5] để một tuần bất thường không làm lệch dự báo quá xa.

**SSA (Singular Spectrum Analysis, Golyandina & Zhigljavsky).**
1. Trừ trung bình.
2. Nhúng chuỗi vào ma trận quỹ đạo X (L × K, L = 26 tuần, K = N − L + 1).
3. Phân rã trị riêng ma trận hiệp phương sai trễ S = XXᵀ và giữ r thành phần đầu, đủ 90% năng lượng (tối đa 8).
4. Tái dựng chuỗi bằng trung bình theo đường chéo phụ.
5. Dự báo tiếp bằng công thức truy hồi tuyến tính (LRR): y_n = Σ_{k=1}^{L−1} a_k y_{n−k}, với
   a = (1/(1−ν²)) Σ_{i≤r} π_i U_i^∇. Trong đó π_i là thành phần cuối của vectơ riêng U_i, U_i^∇ là U_i bỏ thành phần
   cuối, và ν² = Σ π_i².

**Engine.** Engine chính là ML.NET `ForecastBySsa` (gói `Microsoft.ML.TimeSeries` 6.0.0). Gói này cần thư viện native
Intel MKL, mà MKL không có bản cho Apple Silicon (osx-arm64). Trên những máy đó (kể cả máy demo Mac), hệ thống tự dùng
`ManagedSsa`: cùng thuật toán basic SSA + LRR ở trên, viết bằng C# (phân rã trị riêng bằng phép quay Jacobi). Test
`Managed_ssa_follows_a_yearly_cycle` kiểm rằng nó tiếp nối đúng chuỗi 15 + 5·sin(2πw/52) (sai số < 0,05). Hai engine
không cho kết quả giống hệt nhau từng chữ số: ML.NET tự chọn hạng, còn bản C# chọn theo 90% năng lượng.

## Khoảng dự báo (empirical residual quantiles)

Với mỗi lịch r ∈ R, dự báo lại số cuối của nó *như thể* đứng ở mốc d rồi lấy sai số e_r = F_r − F̂_r:
- Pickup dùng leave-one-out: P̄ tính trên R bỏ chính r (`PickupModel.MeanPickupWithout`).
- Naive dùng đúng công thức naive.
- Phương pháp mùa vụ dùng lại sai số của pickup. Xấp xỉ này giả định mùa vụ dời điểm dự báo chứ không đổi độ rộng
  sai số.

Khoảng 10%–90%:

  [F̂ + Q_{0,1}(e), F̂ + Q_{0,9}(e)], làm tròn, rồi kẹp trong [B(d), C].

Q là phân vị nội suy tuyến tính (Hyndman–Fan loại 7, mặc định của R và NumPy). Ít hơn 8 sai số thì không dự báo.

## Rủi ro "không đủ min_guests"

  p = P(F < m) ≈ |{e ∈ E : F̂ + e < m}| / |E|,  p = 0 nếu B(d) ≥ m.

Mức: **Cao** khi p ≥ 0,5, **Trung bình** khi 0,2 ≤ p < 0,5, **Thấp** khi p < 0,2 (`ForecastRules.RiskLevel`).

## Chỉ số đánh giá

Đánh giá bằng backtest rolling-origin: đứng ở mốc còn 30/14/7 ngày của các lịch đã đi, chỉ dùng thông tin có trước
mốc đó, dự báo rồi so với số cuối thật. Kết quả ở [forecast-evaluation.md](forecast-evaluation.md).

| Chỉ số | Công thức | Ghi chú |
|---|---|---|
| MAE | (1/n) Σ \|F − F̂\| | Sai số trung bình tính theo số khách, dễ đọc nhất |
| RMSE | √((1/n) Σ (F − F̂)²) | Phạt nặng sai số lớn |
| MAPE | (100/n') Σ \|F − F̂\| / F | Bỏ lịch có F = 0 (chia cho 0); n' là số lịch còn lại |
| Độ phủ | Tỉ lệ F nằm trong khoảng 10%–90% | Lý tưởng gần 80% |
| Precision / recall "thiếu khách" | Dự báo F̂ < m so với thật F < m | Precision: báo thiếu thì đúng bao nhiêu; recall: bắt được bao nhiêu lịch thiếu thật |

## Dữ liệu mô phỏng

Dữ liệu thật quá ít để học: mới vài chục đơn tour đã thanh toán. Vì vậy `database/seeds/forecast-history.mjs` sinh 24
tháng lịch sử cho các tour đang bán:
- mỗi tour một lịch mỗi 14 ngày;
- số cuối = sức chứa × độ lấp đầy riêng của tour × mùa vụ (Tết ×1,55, 30/4 ×1,45, 2/9 ×1,35, hè ×1,25, thu ×0,85) ×
  xu hướng tăng nhẹ (0,9 → 1,1) × nhiễu log-chuẩn σ = 0,18;
- đường cong tích lũy theo dạng (1 − d/90)^k, với k riêng của tour (khách đặt muộn), cộng nhiễu.

Seed cố định nên tái lập được. Dữ liệu chỉ nằm trong `departure_booking_history` với `is_simulated = 1`, không tạo
đơn hay thanh toán giả. Vì phương pháp được đánh giá trên chính dữ liệu do một mô hình biết trước sinh ra, kết quả
đánh giá cho thấy cách các phương pháp *hoạt động*, không chứng minh độ chính xác trên dữ liệu thật. Giao diện ghi rõ
"Mô hình huấn luyện trên dữ liệu mô phỏng".

## Tài liệu tham khảo

- L. R. Weatherford, S. E. Kimes (2003). *A comparison of forecasting methods for hotel revenue management*.
  International Journal of Forecasting 19(3), 401–415.
- N. Golyandina, A. Zhigljavsky (2013/2020). *Singular Spectrum Analysis for Time Series*. SpringerBriefs in
  Statistics, Springer. (Thêm: N. Golyandina, V. Nekrutkin, A. Zhigljavsky (2001). *Analysis of Time Series Structure:
  SSA and Related Techniques*. Chapman & Hall/CRC.)
- R. J. Hyndman, G. Athanasopoulos (2021). *Forecasting: Principles and Practice*, 3rd ed., OTexts. https://otexts.com/fpp3/
  (chỉ số sai số, khoảng dự báo, đánh giá rolling-origin).
- R. J. Hyndman, Y. Fan (1996). *Sample quantiles in statistical packages*. The American Statistician 50(4), 361–365.
