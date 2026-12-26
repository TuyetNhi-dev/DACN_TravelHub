# Ma trận quyền: chức năng × tác nhân

Lập 06/12/2026 từ code trên `main` (không chép từ tài liệu thiết kế), kèm kết quả gọi API thật bằng tài khoản demo.
Phần thiết kế và lý do: [admin-spec.md](admin-spec.md) mục 3 và 10, [ADR 003](decisions/003-branch-scopes.md).

## Tác nhân

| Tác nhân | Trong DB | Cách nhận ra |
|---|---|---|
| Khách vãng lai | **Không phải vai trò trong DB**: là người chưa đăng nhập | Không có cookie phiên |
| CUSTOMER | `user_role_assignments`, scope `self` | Gán khi đăng ký |
| STAFF | scope `branch`, `region` hoặc `global` | ADMIN gán trong "Nhân viên & phân quyền" |
| BRANCH_MANAGER | scope `branch`, `region` hoặc `global` | ADMIN gán |
| ADMIN | luôn scope `global` | ADMIN gán; không gỡ được ADMIN cuối cùng |

## Quyền được kiểm tra ở đâu

- Endpoint của khách cần đăng nhập dùng `RequireAuthorization()`: phải có phiên **và** đã đồng ý điều khoản
  (`TermsAcceptedRequirement`). Không kiểm tra vai trò, nên mọi tài khoản đã đăng nhập (kể cả nhân viên) dùng được
  phần của khách; đơn hàng chỉ chủ đơn xem/sửa được (`customer_id`), người khác nhận 404.
- Mọi `/api/admin/*` cũng chỉ yêu cầu đăng nhập ở tầng endpoint; vai trò và phạm vi được service kiểm tra qua
  `AdminAccessService` trước khi đọc dữ liệu, dựng lại từ DB mỗi request (`AdminScopeRules.Resolve`):
  - `RequireAsync`: có vai trò STAFF/BRANCH_MANAGER/ADMIN, không thì 403.
  - `RequireManagerAsync`: có phạm vi **quản lý** (BRANCH_MANAGER hoặc ADMIN; STAFF chỉ có phạm vi **xem**).
  - `RequireAdminAsync`: ADMIN.
  - `RequireNationwideViewerAsync` / `RequireNationwideManagerAsync`: phạm vi toàn quốc (khách sạn, vé deal, mã
    giảm giá không thuộc chi nhánh nào).
  - Đối tượng ngoài phạm vi xem → 404 (không lộ là có tồn tại); thấy được nhưng ngoài phạm vi quản lý → 403;
    tham số `scope` vượt phạm vi → 403.
- Callback cổng thanh toán (`/api/payments/vnpay/*`, `/api/payments/sepay/ipn`) cho phép ẩn danh vì do VNPAY/SePay
  gọi; được xác thực bằng chữ ký/khóa của cổng, không phải chức năng của tác nhân nào.

## Ma trận

✓ = được; — = bị chặn (401 với khách vãng lai, 403 với tài khoản đã đăng nhập); "phạm vi" = chỉ đối tượng thuộc
chi nhánh/khu vực được gán (ngoài phạm vi: 404). Nhân viên toàn quốc (scope `global`) có thêm các quyền ghi chú
"toàn quốc".

### Phía khách

| Chức năng | Vãng lai | CUSTOMER | STAFF | BRANCH_MANAGER | ADMIN |
|---|---|---|---|---|---|
| Xem/tìm tour, lịch, gợi ý, gợi ý theo ngân sách, khách sạn, vé, kỳ nghỉ | ✓ | ✓ | ✓ | ✓ | ✓ |
| Trợ lý Hành (giới hạn 6 câu/phút) | ✓ | ✓ | ✓ | ✓ | ✓ |
| Báo giá giỏ hàng lưu trên trình duyệt (`POST /api/cart/quote`) | ✓ | ✓ | ✓ | ✓ | ✓ |
| Gửi yêu cầu tư vấn dịch vụ | ✓ | ✓ | ✓ | ✓ | ✓ |
| Đăng ký, đăng nhập, Google, xác thực email, quên mật khẩu | ✓ | không cần | không cần | không cần | không cần |
| Giỏ hàng lưu trên tài khoản, gộp giỏ | — | ✓ | ✓¹ | ✓¹ | ✓¹ |
| Đặt tour / khách sạn / vé, thanh toán, hủy, yêu cầu hóa đơn VAT, vé QR | — | ✓ (đơn của mình) | ✓¹ | ✓¹ | ✓¹ |
| Xem trạng thái lịch của đơn tour (Đảm bảo khởi hành, Đang diễn ra, Chuyến đi đã hoàn tất) | — | ✓ (đơn của mình) | ✓¹ | ✓¹ | ✓¹ |
| Kiểm tra mã giảm giá | — | ✓ | ✓¹ | ✓¹ | ✓¹ |
| Cập nhật số điện thoại | — | ✓ | ✓ | ✓ | ✓ |

¹ Code không chặn nhân viên dùng phần của khách; tài liệu thiết kế không nói tới (xem "Khác với tài liệu").

### Quản trị

| Chức năng | Vãng lai | CUSTOMER | STAFF | BRANCH_MANAGER | ADMIN |
|---|---|---|---|---|---|
| Vào trang quản trị, dashboard | — | — | ✓ phạm vi | ✓ phạm vi | ✓ toàn quốc |
| Xem "Lịch sắp đi chưa đủ khách" (dashboard; thêm ở trang Thống kê cho quản lý) | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Thống kê kinh doanh `/admin/thong-ke` (doanh thu, tỉ lệ hủy) | — | — | — | ✓ phạm vi quản lý | ✓ |
| Xem đơn, lọc, xem lịch sử đơn | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Đơn khách sạn/vé (không thuộc chi nhánh) | — | — | chỉ toàn quốc | chỉ toàn quốc | ✓ |
| Xác nhận đối tác / từ chối / hoàn tất / hủy đơn chưa thanh toán | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Ghi chú nội bộ trên đơn, ghi số hóa đơn VAT | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Hủy đơn đã thanh toán, xử lý hoàn tiền (đã hoàn / thất bại) | — | — | — | ✓ phạm vi | ✓ |
| Nhập điểm và giờ tập trung của lịch (form "Sửa" lịch) | — | — | — | ✓ phạm vi | ✓ |
| "Gửi nhắc thử" email nhắc khởi hành (gửi tới email của chính mình) | — | — | — | — | ✓ |
| Xem hàng đợi hoàn tiền | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Xem tour, lịch khởi hành | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Thêm/sửa/ẩn/nhân bản tour, ảnh, lịch trình, bao gồm | — | — | — | ✓ phạm vi | ✓ |
| Tạo/sửa lịch khởi hành, mở/đóng/hủy lịch | — | — | — | ✓ phạm vi | ✓ |
| Danh sách đoàn, xuất Excel (kèm ghi chú đặc biệt từng khách; mỗi lần xem, tải đều ghi nhật ký) | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Xem ghi chú đặc biệt (ăn chay, dị ứng, sức khỏe) của khách | — | chỉ đơn của mình | ✓ phạm vi | ✓ phạm vi | ✓ |
| Check-in: quét QR, đánh dấu lên xe | — | — | ✓ phạm vi | ✓ phạm vi | ✓ |
| Check-in: hoàn tác | — | — | — | ✓ phạm vi | ✓ |
| Xem khách hàng | — | — | ✓ phạm vi² | ✓ phạm vi² | ✓ |
| Khóa / mở khóa khách hàng | — | — | — | — | ✓ |
| Yêu cầu tư vấn: xem, đổi trạng thái, ghi chú, nhận xử lý | — | — | ✓ (mọi yêu cầu)³ | ✓ (mọi yêu cầu)³ | ✓ |
| Khách sạn, vé deal, mã giảm giá: xem | — | — | chỉ toàn quốc | chỉ toàn quốc | ✓ |
| Khách sạn, vé deal, mã giảm giá: tạo/sửa | — | — | — | chỉ toàn quốc | ✓ |
| Nhật ký thao tác | — | — | — | ✓ phạm vi | ✓ |
| Nhân viên & phân quyền, khóa nhân viên | — | — | — | — | ✓ |

² Khách có đơn bán ở chi nhánh trong phạm vi. ³ Yêu cầu tư vấn không gắn chi nhánh; theo thiết kế (quyết định Q3)
mọi nhân viên đều thấy.

## Tài khoản demo

Tạo bởi `database/seeds/demo/001_demo_operations.sql`, dùng chung mật khẩu demo (không ghi trong repo):

| Email | Vai trò | Phạm vi |
|---|---|---|
| `demo01…demo04@saihanh.example` | CUSTOMER | self |
| `nhanvien.hn@saihanh.example` | STAFF | chi nhánh HN |
| `quanly.hn@saihanh.example` | BRANCH_MANAGER | chi nhánh HN |
| `quantri@saihanh.example` | ADMIN | toàn quốc (`global`) |

Ba tài khoản nhân viên **không** bị `000_reset_demo.sql` xóa (nhật ký thao tác trỏ tới họ); chạy lại `001` không tạo
trùng. Mật khẩu demo đặt bằng `.local/scripts/set-demo-password.sh` (xem docs/BAN-GIAO.md).

## Kết quả chạy thật (06/12/2026)

API Development trên DB Docker local sau khi chạy reset + seed demo. Lệnh ghi được gửi với body rỗng: qua được
bước kiểm tra quyền thì bị từ chối ở bước kiểm tra dữ liệu (400), nên không thay đổi dữ liệu (sau khi chạy: 0 dòng
nhật ký của 2 tài khoản nhân viên). Đơn DEMO-0004…0007 bán ở HN; DEMO-0001 ở HCM; DEMO-0008 là khách sạn (không chi
nhánh). Lịch #867 và tour #2 thuộc HN; lịch #864 và tour #1 thuộc HCM.

| Gọi | Vãng lai | CUSTOMER | STAFF HN | BRANCH_MANAGER HN |
|---|---|---|---|---|
| Xem tour, gợi ý ngân sách, khách sạn | 200 | 200 | 200 | 200 |
| `/api/auth/me`, đơn của tôi, giỏ hàng, kiểm tra mã giảm giá | 401 | 200 | 200 | 200 |
| Xem đơn DEMO-0001 của demo01 | 401 | 200 (demo01), 404 (demo02) | 404 | 404 |
| `/api/admin/context` (quyền trả về) | 401 | 403 | 200, mọi quyền `false` | 200, `manageCatalog` + `viewAudit` |
| Dashboard, danh sách tour, khách hàng, hoàn tiền, yêu cầu tư vấn | 401 | 403 | 200 | 200 |
| Danh sách đơn | 401 | 403 | 200: chỉ DEMO-0004…0007 | 200: chỉ DEMO-0004…0007 |
| Danh sách đơn `scope=branch:HCM` | 401 | 403 | 403 | 403 |
| Đơn HN / đơn HCM / đơn khách sạn | 401 | 403 | 200 / 404 / 404 | 200 / 404 / 404 |
| Danh sách đoàn, bảng check-in lịch HN / lịch HCM | 401 | 403 | 200 / 404 | 200 / 404 |
| Tạo tour; sửa tour HN; sửa lịch HN | 401 | 403 | 403 | 400 (qua quyền) |
| Sửa tour HCM; sửa lịch HCM | 401 | 403 | 403 | 404 |
| Hủy đơn đã thanh toán (đơn DN) | 401 | 403 | 403 | 400⁴ |
| Khóa khách hàng | 401 | 403 | 403 | 403 |
| Khách sạn, vé deal, mã giảm giá (admin) | 401 | 403 | 403 | 403 |
| Nhật ký thao tác | 401 | 403 | 403 | 200 |
| Nhân viên & phân quyền | 401 | 403 | 403 | 403 |

⁴ Kiểm tra dữ liệu chạy trước kiểm tra phạm vi đơn, nên body rỗng trả 400 thay vì 404. Không lộ dữ liệu (400 như
nhau dù đơn có tồn tại hay không).

**Chưa chạy thật:** cột ADMIN (không có tài khoản ADMIN demo; các ô ADMIN lấy từ code), nhân viên phạm vi khu vực và
toàn quốc. Các quy tắc phạm vi có test đơn vị trong `backend/tests` (`AdminScopeRules`).

## Khác với tài liệu thiết kế

1. **Nhân viên dùng được phần của khách** (đặt chỗ, giỏ hàng, mã giảm giá): code chỉ yêu cầu đăng nhập, không yêu
   cầu vai trò CUSTOMER. `admin-spec.md` không nói tới. Nếu nhân viên demo đặt thử, đơn đó **không** bị reset demo
   xóa (reset chỉ xóa đơn `DEMO-…` và đơn của `demo…@saihanh.example`).
2. Bảng ở mục 3 của `admin-spec.md` thiếu các dòng đã chốt ở mục 10 (khách sạn/vé deal/mã giảm giá theo phạm vi
   toàn quốc, hủy đơn đã thanh toán, hoàn tiền, khóa khách chỉ ADMIN, hoàn tác check-in). Bảng trên đã gộp đủ.
   Danh sách khách hàng chỉ gồm tài khoản CUSTOMER không kiêm vai trò nhân viên.
3. Hủy đơn đã thanh toán ngoài phạm vi trả 400 khi dữ liệu gửi lên sai, thay vì 404 (ghi chú ⁴).
