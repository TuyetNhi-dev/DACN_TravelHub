# Cài đặt Trợ lý AI (Google Gemini)

Trợ lý tư vấn là nút tròn có avatar Hành ở góc phải mọi trang khách (phía trên là nút liên hệ: hotline, Zalo,
Messenger).
Backend gọi Google Gemini API (gói miễn phí) qua `POST /api/assistant/chat`. Không có khóa thì trợ lý trả 503,
giao diện báo "Trợ lý tạm không khả dụng" và gợi ý tìm tour thường; các phần khác của website chạy bình thường.

## 1. Lấy khóa Gemini

1. Đăng nhập [Google AI Studio](https://aistudio.google.com/) bằng tài khoản Google của nhóm.
2. Chọn **Get API key** → **Create API key**, chọn (hoặc tạo) một Google Cloud project.
3. Sao chép khóa. Không dán khóa vào chat, issue, ảnh chụp màn hình hay bất kỳ file nào trong repo.

Lưu ý về gói miễn phí (tra cứu 24/11/2026, xem lại trang giá trước khi dùng):

- Có giới hạn số yêu cầu theo phút và theo ngày, tùy model và tài khoản. Vượt giới hạn thì Gemini từ chối, trợ lý
  hiện "tạm không khả dụng".
- Bảng giá ghi nội dung gửi qua gói miễn phí **được dùng để cải thiện sản phẩm của Google**. Vì vậy backend chỉ gửi
  câu hỏi (đã che email, số điện thoại), nội dung công khai của website và danh sách tour; không gửi thông tin tài
  khoản hay đơn hàng. Giao diện nhắc khách không nhập thông tin cá nhân.

## 2. Đặt khóa bằng user-secrets

Chạy trong `backend/src/TravelHub.Api`:

```powershell
cd backend/src/TravelHub.Api
dotnet user-secrets set "Ai:GeminiApiKey" "<KHÓA_GEMINI>"
dotnet user-secrets list   # chỉ để kiểm tra tên khóa; đừng chụp hay dán kết quả có giá trị
```

Môi trường khác dùng biến môi trường `Ai__GeminiApiKey`. Đổi khóa phải khởi động lại backend.

Các khóa không bí mật, có mặc định (chỉ đặt khi cần đổi):

| Khóa | Mặc định | Ý nghĩa |
|---|---|---|
| `Ai:GeminiModel` | `gemini-3.5-flash-lite` | Model có function calling, nằm trong gói miễn phí |
| `Ai:GeminiThinkingLevel` | `MINIMAL` | Mức "suy nghĩ" của model; thấp để trả lời trong hạn 15 giây. Để rỗng nếu model không hỗ trợ |

Cùng khóa Gemini này còn dùng cho trợ lý vận hành trong `/admin` (nhân viên, quản lý, quản trị viên); thiết kế và
nguyên tắc an toàn ở [admin-assistant.md](../architecture/admin-assistant.md). Không có khóa thì trợ lý vận hành vẫn
chạy, trả lời theo quy tắc.

## 3. Cách trợ lý hoạt động

- Khóa gửi qua header `x-goog-api-key`, không nằm trong URL nên không lọt vào log. Log chỉ ghi mã HTTP và trạng thái
  lỗi của Google, không ghi nội dung câu hỏi hay khóa.
- Trợ lý tên "Hành". Model chỉ được gọi 8 công cụ: `search_tours` (cùng bộ lọc với trang `/tour`), `get_policy`
  (FAQ, chính sách, cẩm nang), `get_tour_detail` và `list_departures` (như trang chi tiết tour), `similar_tours`
  (gợi ý 9.3), `holiday_breaks` (dữ liệu trang `/ky-nghi`) và `budget_tours` (cùng service với
  `GET /api/tours/budget`, cho câu kiểu "2 người lớn 1 bé, 10 triệu đi đâu?") và `weather_forecast(location, date)`
  (cùng service với `GET /api/tours/{id}/weather`: dự báo trong 16 ngày, xa hơn là trung bình tháng chỉ để tham khảo;
  nguồn Open-Meteo hiện dưới câu trả lời). Công cụ khác bị từ chối, không chạy. Không công cụ nào
  đọc tài khoản, đơn hàng hay thông tin khách.
- Thẻ tour (ảnh, ngày khởi hành gần nhất, giá, số chỗ còn) hiển thị từ dữ liệu hệ thống, không từ chữ model viết.
  `search_tours` không trả giá và ngày cho model; giá, ngày, số chỗ chỉ đến từ `get_tour_detail`/`list_departures`.
- Câu du lịch chung (thời tiết theo mùa, món ăn, đồ mang theo) được trả lời bằng kiến thức của model, luôn kèm câu
  "Thông tin tham khảo, bạn nên kiểm tra lại trước chuyến đi." Câu ngoài du lịch, hỏi thông tin khách khác, nhờ đặt
  chỗ hoặc thanh toán thay: từ chối và đưa hotline.
- Sau mỗi câu trả lời có 2–3 nút "hỏi tiếp" do backend sinh theo quy tắc (`AssistantFollowUps`), không gọi model thêm.
- Tối đa 3 vòng gọi công cụ, cả lượt có hạn 15 giây; câu hỏi tối đa 500 ký tự; mỗi người dùng (hoặc mỗi IP với khách
  vãng lai) tối đa 6 câu mỗi phút. Không lưu lịch sử chat trên server; trình duyệt gửi lại tối đa 6 dòng gần nhất
  (tổng ≤ 4000 ký tự, kèm mã số các thẻ tour đã hiện để hỏi tiếp được). Vì trình duyệt có thể sửa lịch sử (giả một
  câu "Hành xác nhận: còn 990.000 đ"), server che mọi số tiền và phần trăm trong các câu trả lời cũ thành "[số đã
  ẩn]" trước khi gửi model (`AssistantRules.MaskAmounts`), và system prompt dặn không lấy con số nào từ lịch sử.
  Mã số thẻ tour, ngày, số ngày đi vẫn giữ.
- Thẻ tour khi khách nêu tháng: chỉ hiện tour có ngày khởi hành trong khoảng đó, ngày trên thẻ nằm trong khoảng.
- Chất lượng câu trả lời: bộ 46 câu và script chạy tay ở [assistant-eval.md](../testing/assistant-eval.md).

## 4. Cập nhật nội dung tri thức

Nội dung trợ lý trích dẫn lấy từ `frontend/src/data/help-faq.ts`, `policies.ts`, `travel-guides.ts`. Sửa các file đó
xong, chạy trong `frontend/`:

```powershell
npm run export:assistant-knowledge
```

Lệnh ghi lại `backend/src/TravelHub.Api/Features/Assistant/assistant-knowledge.json` và `assistant-holidays.json`
(kỳ nghỉ lễ 2026–2031 tính bằng cùng lib với trang `/ky-nghi`), cả hai nhúng vào backend khi build. Chạy lại khi sửa
lịch ngày lễ, và mở rộng năm trong `frontend/scripts/assistant-holidays.cjs` trước 2031.
Test `tests/assistant-knowledge.test.cjs` báo lỗi nếu quên chạy lệnh này.

## 5. Kiểm tra nhanh

1. Chạy `npm run dev` ở thư mục gốc, mở trang chủ, bấm nút avatar Hành ("Hỏi Hành").
2. Bấm câu gợi ý "Chính sách hủy tour": câu trả lời kèm liên kết tới trang Hủy & hoàn tiền.
3. Bấm "Đi Đà Lạt tháng 12": thẻ tour hiện giá và ngày khởi hành trong tháng 12 lấy từ hệ thống.
4. Xóa khóa (`dotnet user-secrets remove "Ai:GeminiApiKey"`), khởi động lại backend: trợ lý báo "tạm không khả dụng"
   kèm liên kết tìm tour thường.
