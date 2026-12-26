# Báo cáo: Dự báo số khách cho từng lịch khởi hành (26/12/2026)

**Nhánh gốc: `feat/ai-5-eval-fixes`** (đã gồm Đợt 1–6 và trợ lý AI theo vai trò). Ba phần nối tiếp nhau:
`feat/fc-1-data-model` → `feat/fc-2-evaluation` → `feat/fc-3-ui`. Chưa push, chưa mở PR.

| Phần | Nhánh | Commit | Trạng thái |
|---|---|---|---|
| 1. Dữ liệu và 3 phương pháp | `feat/fc-1-data-model` | `99f86df` | Xong, test xanh |
| 2. Đánh giá | `feat/fc-2-evaluation` | `5897d5f` | Xong, test xanh |
| 3. Tác vụ nền, API, giao diện, tool AI | `feat/fc-3-ui` | chưa commit code (chỉ commit báo cáo này) | **Dừng theo quy tắc** "sửa 2 lần vẫn đỏ" |

## Phần 1: `feat/fc-1-data-model` (`99f86df`)

- **Migration `031_demand_forecast.sql`:** bảng `departure_booking_history` và `departure_forecasts` (thêm cột
  `risk_probability`, `basis`, `trained_on_simulated` ngoài các cột trong đề bài). Đã áp lên cả `saihanh_db` và
  `saihanh_public`.
- **Sao lưu trước khi áp:** `.local/backup-saihanh_db-before-031-202612261204.sql`,
  `.local/backup-saihanh_public-before-031-202612261204.sql`.
- **Seed mô phỏng** `database/seeds/forecast-history.mjs`:
  - PRNG mulberry32 với seed cố định 20261226; chạy hai lần cho cùng mã băm SHA-1, nên tái lập được.
  - 24 tháng, mỗi tour một lịch mỗi 14 ngày; có mùa vụ Tết, 30/4, hè, 2/9, mùa thu thấp; xu hướng nhẹ; nhiễu.
  - Chỉ nạp vào `saihanh_public`: 77 tour, 3.965 lịch, 55.510 dòng, `is_simulated = 1`.
  - Không tạo đơn hay thanh toán giả. File SQL sinh ra nằm ở `.local/`, không commit.
- **Đường cong thật** (`ForecastRepository`):
  - Đọc từ `payments.paid_at` của đơn tour `confirmed`/`completed`, lấy ngày muộn hơn giữa lần thanh toán và lần đổi
    ngày (Đợt 6c) sang lịch đó.
  - Số khách là số hiện tại, nên hủy bớt khách (Đợt 6b) đã được trừ.
- **Ba phương pháp** (lớp thuần `PickupModel`, `ForecastRules`, `SeasonalAdjuster`, `DemandForecaster`): naive,
  additive pickup có lùi nhóm (cùng tour → cùng vùng và số ngày → toàn bộ, tối thiểu 8 lịch), và pickup × hệ số mùa vụ
  SSA. Khoảng 10%–90% lấy từ phân vị sai số leave-one-out; rủi ro P(số cuối < min_guests) chia 3 mức Cao/TB/Thấp.
- **Gói NuGet đã thêm:** `Microsoft.ML` **6.0.0**, `Microsoft.ML.TimeSeries` **6.0.0** (kéo theo
  `Microsoft.ML.Mkl.Redist` 6.0.0).
- **Sự cố MKL:** `ForecastBySsa` cần Intel MKL, mà MKL không có bản osx-arm64, nên trên Mac Apple Silicon (máy demo)
  báo `DllNotFoundException: MklImports`.
  - Lần sửa 1: kiểm gói `Mkl.Redist`, chỉ có win-x86/x64, linux-x64, osx-x64.
  - Lần sửa 2: thêm `ManagedSsa`, cùng thuật toán basic SSA + LRR (Golyandina) viết bằng C#. `SsaSeasonalForecaster`
    dùng ML.NET khi MKL nạp được, ngược lại dùng `ManagedSsa`.
  - Test ML.NET được đánh dấu `[MklFact]`, bỏ qua trên máy không có MKL. Trên máy này nó **chưa chạy**.
- **Test thêm:**
  - `ForecastModelTests`: 15 test số cụ thể (bậc thang đường cong, naive, pickup, lùi nhóm, phân vị, khoảng, rủi ro,
    hệ số mùa vụ, chuỗi tuần, SSA C# theo chu kỳ năm, phân rã trị riêng, SSA ML.NET bị bỏ qua).
  - `ForecastDatabaseTests`: số khách đã thanh toán tính từ thanh toán thật, đơn chưa trả không tính.
- **Tài liệu:** `docs/forecast-theory.md` (công thức, khoảng, chỉ số, tài liệu tham khảo), `docs/database/migrations.md`.

## Phần 2: `feat/fc-2-evaluation` (`5897d5f`)

- `Backtester` (rolling-origin, mốc 30/14/7 ngày, chỉ học từ lịch đã đi trước mốc) và `ForecastMetrics` (MAE, RMSE,
  MAPE bỏ lịch số cuối = 0, độ phủ 10–90%, precision/recall thiếu khách).
- **Test thêm:** `ForecastBacktestTests` (6: chỉ số bằng số cụ thể, không nhìn trước tương lai, bỏ lịch thiếu dữ liệu,
  bảng và chọn phương pháp thắng).
- **Lỗi tìm thấy và đã sửa:** leave-one-out chia số nguyên. Đã thêm một ca có kết quả 4,5 (đỏ trước, xanh sau).
- **Lệnh đánh giá có cờ riêng** (không chạy trong CI):
  `SAIHANH_FORECAST_EVAL=1 Database__Name=saihanh_public dotnet test --filter ForecastEvaluationRun`.
  Lệnh này chỉ đọc DB và ghi `docs/forecast-evaluation-results.md`.

**Kết quả** (1.492 lịch kiểm tra, dữ liệu mô phỏng, engine SSA C#). Chi tiết và nhận xét ở `docs/forecast-evaluation.md`.

| Mốc | MAE naive | MAE pickup | MAE mùa vụ | Thắng |
|---|---|---|---|---|
| 30 ngày | 7,20 | **2,12** | 2,92 | Pickup |
| 14 ngày | 3,48 | **1,26** | 1,38 | Pickup |
| 7 ngày | 1,72 | 0,89 | **0,88** | Mùa vụ (hơn 0,01, coi như hòa) |

Độ phủ khoảng của pickup là 86–89% (mục tiêu 80%). Precision/recall thiếu khách của pickup là 62%/50% ở mốc 30 ngày
và 75%/91% ở mốc 7 ngày. Mùa vụ SSA **không** giúp ở mốc xa; nhận xét và lý do có thể ở file đánh giá. Phương pháp
chạy thật được chọn: `Forecast:Method = pickup`.

## Phần 3: `feat/fc-3-ui`: DỪNG

**Vì sao dừng.** Test `ForecastServiceDatabaseTests` vẫn đỏ sau 2 lần sửa, mỗi lần một nguyên nhân khác:
1. **Lỗi SQL thật trong code** (đã sửa): nối raw string của C# làm `fc_computed_at` dính vào `FROM`.
2. **Lỗi của test** (đã sửa): trang đầu danh sách là lịch cũ chưa có dự báo; đã lọc từ ngày mai.
3. **Còn đỏ:** kỳ vọng 404 nhưng nhận 403. Tài khoản "người lạ" của test gắn với chi nhánh không tồn tại
   (`branch + 1000`), nên bị chặn ở bước kiểm quyền (403) trước bước kiểm phạm vi (404). Hành vi sản phẩm đúng;
   test cần dùng một chi nhánh **có thật** khác chi nhánh của lịch.

Theo quy tắc, tôi dừng hẳn phần 3 và không bắt đầu phần giao diện.

**Đã viết (chưa commit, đang nằm trong working tree của `feat/fc-3-ui`):**
- `ForecastOptions` (`Forecast:Method`, `RunAtHour` = 2 giờ sáng giờ Việt Nam, `Enabled`), `ForecastSchedule`,
  `ForecastJob` (chạy mỗi đêm, và chạy ngay khi khởi động nếu dự báo cũ hơn 24 giờ).
- `ForecastService.RunAsync`; `RecomputeAsync` chỉ ADMIN và ghi audit `forecast.recompute`; `DetailAsync` trả 404
  ngoài phạm vi xem.
- `ForecastRepository` ghi theo lô trong một transaction, đọc dự báo mới nhất, đọc danh sách lịch nguy cơ theo phạm
  vi, đọc đường cong của một lịch.
- `AdminDepartureDto.Forecast` và bộ lọc `atRisk` trong `GET /api/admin/departures`.
- Endpoint `GET /api/admin/departures/{id}/forecast` và `POST /api/admin/forecasts/recompute` (CSRF), kèm 2 case trong
  `AdminEndpointAuthorizationTests`.
- Tool `departure_forecasts` (vai trò tối thiểu BRANCH_MANAGER, phạm vi quản lý, có trong bản tin).
- `ForecastScheduleTests` (3, xanh).

**Trạng thái test lúc dừng:**

| Lệnh | Kết quả |
|---|---|
| `dotnet test` (không DB) | 1188 đạt, 31 bỏ qua, **1 trượt** |
| Test DB `ForecastServiceDatabaseTests` | **Trượt** (403/404 như trên) |
| Eval provider giả | 42/42 |
| `npm test` | 387 đạt, **1 trượt** |
| lint / tsc | 0 cảnh báo / không lỗi |
| Dữ liệu `saihanh_public` trước/sau test DB | Khớp; `departure_forecasts` và audit `forecast.recompute` đều về 0 dòng |

Hai test trượt ngoài test DB đều do phần 3 dở dang:
- `DepartureSalesCutoffTests.Every_sale_query_uses_the_shared_on_sale_condition`: `TargetsAsync`/`AtRiskAsync` tự
  viết `status IN ('open','guaranteed') AND departure_date > @today` thay vì dùng `DepartureSales.OnSaleSql`. Cần
  quyết định: lịch đã qua hạn chót nhận khách có cần dự báo không (vì nó vẫn có thể thiếu khách). Nếu cần, thêm ngoại
  lệ có lý do vào test canh; nếu không, dùng `OnSaleSql`.
- `audit-actions` (frontend): hành động `forecast.recompute` chưa có nhãn tiếng Việt trong `AUDIT_ACTIONS`.

**Chưa làm (vì đã dừng):**
- Giao diện: cột "Dự báo", nhãn rủi ro, lọc "Nguy cơ thiếu khách", biểu đồ đường cong ở chi tiết lịch (dự kiến route
  `/admin/departures/[id]/du-bao`), thẻ Dashboard "Lịch có nguy cơ thiếu khách (14 ngày tới)", nút "Tính lại" cho
  ADMIN, dòng "Mô hình huấn luyện trên dữ liệu mô phỏng".
- 2 câu eval mới (1 câu thường, 1 câu đòi dự báo chi nhánh khác).
- Tài liệu `api.md`, `admin-assistant.md` cho phần 3.

**Để làm tiếp** (khi bạn cho phép):
1. Sửa test: dùng một chi nhánh có thật khác chi nhánh của lịch.
2. Quyết định về `OnSaleSql` như trên.
3. Thêm nhãn audit.
4. Làm giao diện và eval.

## Điểm cần kiểm tra tay

- Seed mô phỏng chỉ có ở `saihanh_public`. `saihanh_db` không có lịch sử nên mọi lịch sẽ là "Chưa đủ dữ liệu", vì có
  chưa tới 8 lịch thật đã đi.
- `ForecastJob` đã đăng ký: khi chạy API trên nhánh `feat/fc-3-ui`, lúc khởi động nó sẽ ghi dự báo vào DB đang dùng.
  Muốn tắt thì đặt `Forecast:Enabled=false`.
- Chạy lại backtest trên một máy x64 có MKL để so engine ML.NET với SSA C#.
- Kết quả đánh giá chạy trên dữ liệu mô phỏng: nó cho thấy cách các phương pháp hoạt động, không chứng minh độ chính
  xác trên khách thật.

Cổng 3000 và 5108 trống (tiến trình TravelHub cổng 5108 lúc trước không còn chạy; phiên này không bật web hay
backend).
