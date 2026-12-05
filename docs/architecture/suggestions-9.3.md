# Gợi ý tour, khách sạn, vé không dùng AI (ROADMAP 9.3)

Trạng thái: **đã code** (05/12/2026), nhánh `feat/tour-suggestions`. Không migration.

## Phạm vi

Mục "Gợi ý cho chuyến đi này" ở cuối trang chi tiết tour `/tour/[id]`, lấy từ
`GET /api/tours/{id}/suggestions` (xem [api.md](api.md)). Mỗi gợi ý kèm câu giải thích. Không dùng AI và không
dùng lịch sử người dùng: chưa có dữ liệu hành vi, và chưa có thiết kế xin đồng ý để thu thập dữ liệu đó.

| Nhóm | Cách chọn |
|---|---|
| Tour tương tự (tối đa 4) | Chấm điểm theo luật, xem bảng dưới. Chỉ tour đang bán, có lịch còn đặt được, khác tour đang xem |
| Vé máy bay (tối đa 3) | Báo giá hạng phổ thông còn bán, bay **tới thành phố khởi hành** của lịch gần nhất, cất cánh trong 2 ngày trước ngày đi (giờ Việt Nam, không tính ngày đi). Vé deal trước, rồi theo giá. Mỗi nơi đi một chuyến; **không lấy vé có điểm đi trùng thành phố khởi hành** |
| Khách sạn (tối đa 3) | Khách sạn **ở thành phố khởi hành**, có giá hợp đồng cho **đêm trước ngày đi**. Sao cao trước, rồi theo giá |

Giao diện: nhóm vé và khách sạn nằm trong khung **"Dành cho khách ở tỉnh khác"**. Nhóm nào rỗng thì ẩn cả nhóm,
không hiện khung rỗng; cả ba nhóm rỗng thì ẩn luôn mục gợi ý. Khách sạn và vé ghi "giá hợp đồng, chờ xác nhận chỗ";
chỉ vé deal ghi "xác nhận ngay, còn N ghế". Không dùng chữ "rẻ nhất".

## Vì sao đổi thiết kế (khách sạn và vé)

Bản đề xuất đầu gợi ý **vé từ thành phố khởi hành tới điểm đến** và **khách sạn ở điểm đến**. Dữ liệu cho thấy làm
vậy là gợi ý trùng thứ tour đã bao gồm:

- 54/130 tour đi máy bay, và phần "Giá tour bao gồm" ghi "Vé máy bay khứ hồi hạng phổ thông…".
- Tour trọn gói đã bao gồm chỗ ở tại điểm đến.
- Mọi lịch khởi hành đều xuất phát từ 4 thành phố: TP. Hồ Chí Minh, Hà Nội, Đà Nẵng, Cần Thơ.

Khách dễ mua trùng vé hoặc phòng. Thứ tour **không** lo là đưa khách ở tỉnh khác tới nơi tập trung. Vì vậy vé bay
**tới** thành phố khởi hành và khách sạn ở đó **đêm trước ngày đi**, ghép thành một chuyến: bay tới → nghỉ một đêm →
đi tour. Đã duyệt ngày 05/12/2026.

Hệ thống không biết khách đang ở đâu, nên tiêu đề ghi rõ nhóm này dành cho khách ở tỉnh khác.

## Chấm điểm tour tương tự

Mỗi tiêu chí khớp cộng điểm và thêm một câu giải thích; hiện tối đa 3 câu, mạnh nhất trước. Dưới 20 điểm thì không
gợi ý (chỉ trùng thành phố khởi hành hoặc hạng là quá yếu). Bằng điểm thì lịch đi sớm hơn trước, rồi theo id.

| Tiêu chí | Điểm | Câu giải thích |
|---|---:|---|
| Cùng điểm đến | 40 | Cùng điểm đến Đà Nẵng |
| Cùng bộ sưu tập theo mùa (`tour_collections` đang bật) | 30 | Cùng bộ sưu tập “Biển hè” |
| Có lịch khởi hành cùng tháng với lịch gần nhất của tour đang xem | 15 | Có lịch khởi hành tháng 12/2026 |
| Số ngày chênh tối đa 1 | 10 | Thời lượng tương tự (3 ngày) |
| Có lịch khởi hành từ cùng thành phố | 10 | Cũng khởi hành từ Hà Nội |
| Cùng hạng (`tour_categories`) | 5 | Cùng hạng Tiêu chuẩn |

"Mùa" dùng bộ sưu tập và tháng khởi hành, không dùng `season_label` vì đó là chữ tự do (vd "Tháng 6 – 7 (dự kiến)").
Không có mô hình để huấn luyện: muốn chỉnh thì sửa trọng số trong `TourRecommendationRules`.

## Mã nguồn

- Backend `Features/Recommendations/`: `TourRecommendationEndpoints` → `TourRecommendationService` →
  `TourRecommendationRepository` (đặc điểm toàn bộ tour đang bán, khoảng 130 tour). Luật thuần trong
  `TourRecommendationRules`, test ở `TourRecommendationRulesTests`. Dùng lại `TourRepository.ListPublishedByIdsAsync`,
  `HotelRepository.ListPricedInCityAsync`, `FlightRepository.ListArrivalsAsync`.
- Frontend: `TourRecommendations.tsx` → `useTourRecommendations` → `services/recommendations.ts`; logic hiển thị ở
  `lib/tours/recommendations.ts` (test `tests/tour-recommendations.test.cjs`); CSS `styles/tour-suggestions.css`
  (tiền tố `tsg-`). Thẻ dùng lại `TourCard`, `HotelTile`, `FareCard`.

## Đã kiểm tra trên database local (05/12/2026)

130 tour đều có 4 tour tương tự; 129 có khách sạn; 85 có vé, 45 không có chuyến bay phù hợp (nhóm vé ẩn).
Id sai trả 400, tour không có trả 404.
