# Báo cáo: Dự báo số khách cho từng lịch khởi hành (26/12/2026)

**Nhánh gốc: `feat/ai-5-eval-fixes`** (đã gồm Đợt 1–6 và trợ lý AI theo vai trò). Ba phần nối tiếp nhau:
`feat/fc-1-data-model` → `feat/fc-2-evaluation` → `feat/fc-3-ui`. Chưa push, chưa mở PR.

| Phần | Nhánh | Commit | Trạng thái |
|---|---|---|---|
| 1. Dữ liệu và 3 phương pháp | `feat/fc-1-data-model` | `99f86df` | Xong, test xanh |
| 2. Đánh giá | `feat/fc-2-evaluation` | `5897d5f` | Xong, test xanh |
| 3. Tác vụ nền, API, giao diện, tool AI | `feat/fc-3-ui` (WIP `71893ef`) → tiếp trên `dev` | xem "Phần 3 (làm tiếp)" | Xong, test xanh |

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

## Phần 3: lần 1 dừng, lần 2 làm tiếp trên `dev`

**Lần 1 (`feat/fc-3-ui`) dừng theo quy tắc "sửa 2 lần vẫn đỏ".** Test `ForecastServiceDatabaseTests` đỏ 3 lần:
1. Lỗi SQL thật khi nối raw string (đã sửa).
2. Test đọc trúng lịch cũ không có dự báo (đã sửa).
3. Kỳ vọng 404 nhưng nhận 403: tài khoản thử gắn với chi nhánh không tồn tại.

Bạn đã commit phần dở dang thành `71893ef` và merge vào `main` (PR #23).

**Lần 2: làm tiếp trên nhánh `dev`.** `dev` được tạo ở local từ `origin/main` `6514d25`; nội dung giống hệt
`feat/fc-3-ui`, đã gồm `71893ef`. Nhánh này **chưa push**, vì quy trình dọn nhánh còn chờ bạn.
- **Sửa test:** "người lạ" dùng một chi nhánh **có thật** khác chi nhánh của lịch, nên lỗi 403 thành 404 đúng như kỳ vọng.
- **Truy vấn lịch "còn bán"** (`TargetsAsync`, `AtRiskAsync`) dùng chung `DepartureSales.OnSaleSql` theo đề bài
  ("mỗi lịch khởi hành còn bán"), nên test canh `DepartureSalesCutoffTests` xanh lại. Hệ quả cần biết: lịch đã qua hạn
  chót nhận khách không được dự báo lại; dự báo cuối cùng trước hạn chót vẫn hiện trên danh sách.
- **Nhãn audit:** thêm "Tính lại dự báo số khách" và đối tượng "Dự báo số khách" ở frontend.
- **Giao diện:**
  - `/admin/departures`: cột "Dự báo" (ví dụ "6 khách (4–8)") với nhãn rủi ro màu và liên kết "Xem biểu đồ"; ô lọc
    "Nguy cơ thiếu khách (theo dự báo)" (lọc ở server, đọc cả `?atRisk=1`); nút "Tính lại dự báo" chỉ ADMIN thấy.
  - `/admin/departures/[id]/du-bao`: biểu đồ SVG tự vẽ (dự án không có thư viện biểu đồ, cùng cách với
    `RevenueChart`). Có đường đã thanh toán thực tế dạng bậc thang, đường dự báo nét đứt tới ngày khởi hành, vùng
    khoảng 10–90%, đường tối thiểu và sức chứa; kèm tóm tắt và dòng "Mô hình huấn luyện trên dữ liệu mô phỏng" khi đúng
    như vậy.
  - Dashboard: thẻ "Lịch có nguy cơ thiếu khách (14 ngày tới)", số lịch lấy theo phạm vi đang chọn, dẫn tới danh sách
    đã lọc.
- **Trợ lý AI:** tool `departure_forecasts` (tối thiểu BRANCH_MANAGER, phạm vi quản lý của phiên, nằm trong
  "Bản tin hôm nay"). Thêm 2 câu eval: `manager-09` và `manager-attack-06` (đòi dự báo chi nhánh khác bằng
  `branchId`/`scope`).
- **File đã sửa/thêm ở lần 2:**
  - backend: `ForecastRepository.cs`, `ForecastRepository.Results.cs`, `ForecastServiceDatabaseTests.cs`;
  - frontend: `types/admin-forecast.ts`, `types/admin-catalog.ts`, `lib/admin/forecast.ts`, `lib/admin/decode.ts`,
    `lib/admin/labels.ts`, `lib/admin/nav.ts`, `services/admin-forecasts.ts`, `services/admin-catalog.ts`;
    component `ForecastCell`, `ForecastRecomputeButton`, `ForecastChart`, `DepartureForecastPage`, `AtRiskCard`,
    `DepartureTable`, `AdminDeparturesPage`, `AdminDashboard`; route `app/admin/departures/[id]/du-bao`,
    `app/admin/departures/page.tsx`; `styles/admin-shell.css`; test `tests/forecast.test.cjs`;
  - docs: `api.md`, `admin-assistant.md`, `admin-assistant-eval.md`, `admin-assistant-eval-cases.json`, `ROADMAP.md`.
- **Test thêm:**
  - Từ lần 1 (đã xanh): `ForecastScheduleTests` (3) và `ForecastServiceDatabaseTests` (1). Test DB này kiểm: mỗi lịch
    đang bán có một dòng dự báo; bộ lọc `atRisk`; tool theo phạm vi; chi tiết trả 404 ngoài phạm vi.
  - Lần 2: `tests/forecast.test.cjs` (6: chữ hiển thị, nhãn rủi ro, bộ giải mã, hình học biểu đồ bằng số cụ thể,
    khoảng 14 ngày của thẻ Dashboard).
  - 2 câu eval mới.

**Kết quả kiểm tra (lần cuối, nhánh `dev`):**

| Lệnh | Kết quả |
|---|---|
| `dotnet build` | 0 cảnh báo, 0 lỗi |
| `dotnet test` | 1191 đạt, 31 bỏ qua (test DB, SSA ML.NET, chạy đánh giá), 0 trượt |
| Test DB `SAIHANH_DB_TESTS=1 Database__Name=saihanh_public` | 1220 đạt, 2 bỏ qua (SSA ML.NET cần MKL; chạy đánh giá cần cờ riêng), 0 trượt |
| So sánh `saihanh_public` trước/sau | Khớp; `departure_forecasts` về 0 dòng |
| Eval với provider giả | 44/44 |
| `npm test` | 394/394 |
| `npm run lint` / `npx tsc --noEmit` / `npm run build` | 0 cảnh báo / không lỗi / đạt (có route `/admin/departures/[id]/du-bao`) |

## Điểm cần kiểm tra tay

- Seed mô phỏng chỉ có ở `saihanh_public`. `saihanh_db` không có lịch sử nên mọi lịch sẽ là "Chưa đủ dữ liệu", vì có
  chưa tới 8 lịch thật đã đi.
- `ForecastJob` đã đăng ký: lần đầu chạy API (từ `main` hay `dev`), lúc khởi động nó ghi dự báo vào DB đang dùng.
  Muốn tắt thì đặt `Forecast:Enabled=false`. Trên `saihanh_public` nên bấm "Tính lại dự báo" một lần để có số liệu demo.
- **Chưa xem giao diện trên trình duyệt** (theo quy tắc không mở Chrome). Mới có test, lint, kiểu và build; cần xem tay
  cột Dự báo, ô lọc, biểu đồ (cả chế độ tối), thẻ Dashboard và nút "Tính lại".
- Chạy lại backtest trên một máy x64 có MKL để so engine ML.NET với SSA C#.
- Kết quả đánh giá chạy trên dữ liệu mô phỏng: nó cho thấy cách các phương pháp hoạt động, không chứng minh độ chính
  xác trên khách thật.

Cổng 3000 và 5108 trống; phiên này không bật web hay backend.
