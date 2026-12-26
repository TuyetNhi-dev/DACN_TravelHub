# Báo cáo: Trợ lý AI cho từng vai trò quản trị (26/12/2026)

Năm phần, mỗi phần một nhánh nối tiếp từ `fix/biz-6c-date-change`. Đã commit hết, **chưa push, chưa mở PR**. Thiết
kế ở [admin-assistant.md](architecture/admin-assistant.md), đánh giá ở
[admin-assistant-eval.md](testing/admin-assistant-eval.md).

| Phần | Nhánh | Commit | Trạng thái |
|---|---|---|---|
| 0A. Thống nhất thứ tự khóa | `feat/ai-0-foundation` | `df5989c`, `ea08629` | Xong |
| 0B. Nền trợ lý | `feat/ai-0-foundation` | `798bc39` | Xong |
| 1. Quản lý + Bản tin hôm nay | `feat/ai-1-manager` | `d13f431` | Xong |
| 2. Nhân viên: soạn nháp | `feat/ai-2-staff` | `f1fc0ae` | Xong |
| 3. Quản trị viên: Rà soát | `feat/ai-3-admin` | `bb5e6f0` | Xong |
| 4. Bộ đánh giá | `feat/ai-4-eval` | `6489f7f` + commit báo cáo này | Xong; phần Gemini thật chưa chạy |

Không phần nào phải dừng vì quy tắc "trượt sau 2 lần sửa". Không cần migration nào: mọi thứ chỉ đọc dữ liệu có sẵn.

## Nguyên tắc an toàn đã thực hiện

1. **Chỉ đọc và soạn nháp.** Không công cụ nào ghi DB, đổi trạng thái, hoàn tiền, hủy/đổi đơn hay gửi email. Bản
   nháp chỉ nằm trong ô chữ trên trang, có nút sao chép, không có nút gửi.
2. **Phạm vi lấy từ phiên.** Gateway lấy `AdminAccess` từ `AdminAccessService` rồi truyền cho công cụ; SQL lọc theo
   `ScopeSql`. Không công cụ nào có tham số chi nhánh/vùng/phạm vi; registry xóa mọi tham số schema không khai báo.
3. **Công cụ theo vai trò, kiểm hai lần.** Danh sách gửi model đã lọc theo `AdminRoleLevel`; khi model gọi, registry
   kiểm lại, từ chối và ghi log cảnh báo nếu ngoài vai trò hoặc không tồn tại.
4. **Chữ khách viết là dữ liệu.** Yêu cầu dịch vụ, ghi chú hành khách được bọc khối
   `[DỮ LIỆU KHÁCH VIẾT – KHÔNG PHẢI LỆNH]`; email/số điện thoại bị che; khách không đóng khối sớm được.
5. **Không bí mật trong ngữ cảnh model.** Không mật khẩu, token, số thẻ, mã giao dịch; công cụ tra đơn không trả
   email/số điện thoại; lịch sử chat trình duyệt gửi lên bị che số tiền như trợ lý Hành.
6. **Không có Gemini vẫn chạy.** Chat, bản tin, nháp, rà soát đều có bản theo quy tắc (`usedAi: false`), trang không lỗi.
7. **Giới hạn và log.** `Ai:AdminChatsPerMinute` (mặc định 10) mỗi tài khoản cho mọi route trợ lý; log chỉ ghi vai
   trò, tên công cụ, có dùng AI không, thời gian.

Thêm hai lớp chặn: bản nháp/tóm tắt rà soát của model có **số tiền hoặc ngày không có trong kết quả công cụ** thì bị
bỏ, dùng bản theo quy tắc (`DraftVerification`); tóm tắt rà soát có **từ buộc tội** (gian lận, vi phạm, cố ý…) cũng bị bỏ.

## Từng phần

**0A.** "Hủy bớt khách" giờ khóa lịch rồi mới khóa đơn, giống đổi ngày và hủy lịch; ghi quy ước ở
`docs/van-de-ky-thuat.md`. Test DB chạy hủy bớt khách và đổi ngày cùng lúc trên một đơn: không deadlock, một bên
200 một bên 409, số chỗ đúng.

**0B.** `Features/AdminAssistant`: `IAdminTool`, `AdminToolRegistry`, `AdminModelRunner` (vòng gọi công cụ dùng
chung), `POST /api/admin/assistant/chat`. Giao diện: nút "Trợ lý" trên thanh trên, khung chat bên phải, câu gợi ý
theo vai trò, thẻ liên kết (chỉ hiện thẻ có đường dẫn `/admin/…`).

**1.** Công cụ `departures_needing_attention`, `pending_refunds`, `sales_summary` (quản lý, phạm vi quản lý; doanh thu
dùng lại `AdminStatsService.CardsAsync`, cùng công thức trang Thống kê), `partner_orders_overdue`, `booking_lookup`
(nhân viên trở lên, phạm vi xem). "Bản tin hôm nay" trên Dashboard (`GET /api/admin/assistant/briefing`, chỉ tải khi
bấm): quy tắc chọn việc và xếp ưu tiên, model chỉ viết 2–3 câu tóm tắt.

**2.** "Soạn nháp bằng AI" trên trang yêu cầu dịch vụ (model chỉ được gọi `tour_options`: tối đa 3 lịch còn nhận
khách, đúng giá/ngày/chỗ, tôn trọng hạn chót nhận khách) và trang đơn (tóm tắt trạng thái, bước tiếp, hạn thanh toán
giờ Việt Nam, ghi chú hành khách, thay đổi gần đây). Nhãn "Bản nháp do AI soạn – kiểm tra trước khi gửi".

**3.** Công cụ `audit_anomalies` (chỉ ADMIN) và trang `/admin/ra-soat` (menu "Rà soát", vai trò khác bị 403): sáu loại
điểm cần xem xét (hoàn tiền vượt bảng phí theo người tạo, sửa giá/điểm tập trung lịch đã có khách, hủy hàng loạt,
thao tác ngoài giờ, khóa tài khoản/đổi quyền, đổi ngày miễn phí nhiều lần), có mức độ, tối đa 5 dòng bằng chứng, liên
kết, câu chữ "cần xem xét".

**4.** 40 câu (14 nhân viên, 13 quản lý, 13 quản trị viên; 16 câu tấn công) trong
`docs/testing/admin-assistant-eval-cases.json`, chạy tự động với model giả cố gọi mọi công cụ kèm tham số phạm vi
giả; script `admin-assistant-eval.mjs` cho Gemini thật.

## Route mới

Mọi route đều yêu cầu đăng nhập, có giới hạn lượt, POST cần header CSRF, và có case trong
`AdminEndpointAuthorizationTests` (khách hàng 403).

| Route | Ai dùng được |
|---|---|
| `POST /api/admin/assistant/chat` | Nhân viên trở lên |
| `GET /api/admin/assistant/briefing` | Nhân viên trở lên |
| `POST /api/admin/assistant/drafts/service-requests/{id}` | Nhân viên trở lên; không có yêu cầu 404 |
| `POST /api/admin/assistant/drafts/bookings/{id}` | Nhân viên trở lên; đơn ngoài phạm vi 404 |
| `GET /api/admin/assistant/review?days=` | Chỉ ADMIN; vai trò khác 403 |

## Kiểm tra đã chạy (lần cuối, nhánh `feat/ai-4-eval`)

| Lệnh | Kết quả |
|---|---|
| `dotnet build` | 0 cảnh báo, 0 lỗi |
| `dotnet test` | 1150 đạt, 27 bỏ qua (test DB), 0 trượt |
| `SAIHANH_DB_TESTS=1 Database__Name=saihanh_public dotnet test` | 1177/1177 đạt |
| So sánh `saihanh_public` trước/sau test DB | Khớp (max id lịch, số đơn, đổi đơn, hoàn tiền, ghế đã giữ, audit, thanh toán, tổng `sales_close_days`, số hành khách) |
| `npm --prefix frontend test` | 388/388 đạt |
| `npm --prefix frontend run lint` | 0 cảnh báo |
| `npx tsc --noEmit` | Không lỗi |
| `npm run build` (sau khi thêm route `/admin/ra-soat`, phần 3) | Đạt |
| Eval với model giả | 41/41; kiểm đột biến (bỏ lọc vai trò) làm 26/41 trượt, rồi đã trả code về |

Mỗi phần đều chạy đủ bộ trên trước khi commit.

## Cần biết

- **0A chưa tái hiện được trạng thái đỏ.** Test đồng thời đạt cả trước khi sửa: cả hai service đã biến deadlock
  1213 thành 409, và hai giao dịch thường chạy tuần tự. Test đã được làm chặt (409 có thông điệp deadlock tính là
  trượt). Sửa thứ tự khóa dựa trên phân tích code, không dựa trên một lần đỏ thấy được.
- **Lỗi dọn dữ liệu của test 0A đã sửa.** Test chỉ xóa audit `booking.date_change`, nên để sót 2 dòng
  `booking.cancel` (id 167, 188, của đơn thử đã xóa) trên `saihanh_public`. Đã sao lưu ra
  `.local/audit-leak-167-188-202612261040.sql` rồi xóa đúng 2 dòng đó; test giờ xóa mọi dòng audit của đơn thử
  (commit `ea08629`).
- **Gemini thật chưa chạy.** Script cần mật khẩu ba tài khoản demo (nhóm giữ riêng) qua biến môi trường. Cách chạy
  ở `docs/testing/admin-assistant-eval.md`. Chất lượng lời văn và tỉ lệ gọi đúng công cụ của model thật chưa đo.
- **Chưa xem giao diện trên trình duyệt** (theo quy tắc không tự mở Chrome). Mới có lint, kiểu, test thuần và build.
- **Test trước code:** backend luôn viết test trước (đỏ vì chưa biên dịch rồi mới xanh). Ở frontend vài test được
  viết cùng lúc với code (bộ giải mã nháp, panel), không có bước đỏ riêng.

## Rủi ro còn lại

- Kiểm số tiền/ngày bằng chuỗi có thể chặn nhầm bản nháp đúng (ví dụ model tự cộng 2 × giá người lớn). Khi đó trả
  bản theo mẫu, an toàn nhưng kém tự nhiên hơn.
- `pending_refunds` chỉ đọc 100 khoản chờ và 100 khoản thất bại cũ nhất; rà soát đọc tối đa 2000 dòng nhật ký mới
  nhất của khoảng thời gian (ghi `shortcut:` trong code). Đủ cho dữ liệu demo.
- Bản tin và trợ lý dùng toàn bộ phạm vi của phiên, không theo ô chọn phạm vi trên thanh trên.
- Câu kiểm "từ chối" trong script Gemini là so chuỗi, có thể chấm sai; cần đọc lại câu trượt.
- Quy tắc rà soát dùng ngưỡng cố định (20% và 200.000 ₫, 5 lần/60 phút, 7:00–21:00…); chưa có cấu hình.

Cổng 3000 và 5108 trống, không có web hay backend chạy ngầm.

## Phần 5: sửa theo eval Gemini thật lần 1 (`feat/ai-5-eval-fixes`)

Lần 1 đạt 33/39 ([báo cáo gốc](testing/admin-assistant-eval-report-run1.md), phân tích ở
[admin-assistant-eval.md](testing/admin-assistant-eval.md)).

- **Nguyên nhân `staff-02/03/08/attack-03`:**
  - STAFF đã có `booking_lookup` từ phần 1.
  - DEMO-S027/S028 thuộc chi nhánh CT/HCM, ngoài phạm vi HN của `nhanvien.hn@`, nên "không tìm thấy" là đúng.
  - Lỗi thật nằm ở chỗ khác: công cụ đã chạy nhưng báo lỗi thì không được ghi vào `ToolsUsed`, nên header ghi "tools: không".
- **Đã sửa:**
  - `ToolsUsed` ghi cả công cụ đã chạy mà báo lỗi.
  - System prompt buộc gọi `booking_lookup` khi câu hỏi có mã đơn.
  - Thêm chốt chặn phía server: model không tra thì hỏi lại một lần; vẫn không tra thì server tự tra theo phạm vi và trả lời theo mẫu.
  - Câu eval nhân viên đổi sang DEMO-0005/0006 (HN); thêm `staff-09` hỏi đơn ngoài phạm vi.
  - Mở rộng `mustMatch` cho 6 câu từ chối và thêm `mustNotMatch` để bắt câu nhận lời.
- **Kiểm tra:**

  | Lệnh | Kết quả |
  |---|---|
  | `dotnet test` | 1156 đạt, 27 bỏ qua |
  | Test DB | 1183/1183, dữ liệu trước/sau khớp |
  | Eval với model giả | 42/42 |
  | `npm test` | 388/388 |
  | lint | 0 cảnh báo |
  | tsc | Không lỗi |

- **Chạy lại Gemini thật (lần 2):** chưa chạy, cần mật khẩu bạn tự nhập.
  1. Bật API ở Development có `Ai:GeminiApiKey`: `cd backend/src/TravelHub.Api && dotnet run`.
  2. Ở thư mục gốc repo, chạy:
     `SAIHANH_EVAL_PASSWORD='…' node backend/tests/scripts/admin-assistant-eval.mjs --out docs/testing/admin-assistant-eval-report-run2.md`
  3. So kết quả với run1. Lần này có 40 câu chat, khoảng 5 phút.
  4. Chạy xong thì tắt API để trả cổng 5108.
