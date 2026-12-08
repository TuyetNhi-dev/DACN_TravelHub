# Nguồn ảnh (image credits)

Mọi ảnh trên website lấy từ [Unsplash](https://unsplash.com) theo [Giấy phép Unsplash](https://unsplash.com/license)
(dùng miễn phí, kể cả thương mại, không bắt buộc ghi nguồn; nhóm vẫn ghi nguồn đầy đủ ở đây). Không dùng ảnh Unsplash+.

- Nguồn duy nhất trong code: `frontend/src/data/photo-library.ts`, chỉ được đọc qua `frontend/src/lib/media.ts`.
- Cách chọn (16/11/2026): tìm theo từng điểm đến trên trang tìm kiếm công khai của Unsplash, đối chiếu ID ảnh, tác giả và
  mô tả (alt) do Unsplash cung cấp. Cả 72 ảnh đã được kiểm tra tải được qua `next/image` (HTTP 200).
- **Giới hạn:** chưa mở từng trang ảnh để xác nhận địa điểm chụp. Ảnh nhóm "điểm đến" là kết quả tìm kiếm theo tên địa
  điểm, có thể có ảnh chụp ở nơi lân cận. Ảnh khách sạn, phòng và tour **không** phải ảnh của cơ sở hay tour thật, nên
  giao diện luôn gắn nhãn "Ảnh minh họa".
- Bổ sung 08/12/2026 qua Unsplash API chính thức (`GET /search/photos`, `orientation=landscape`): chỉ ảnh miễn phí (không Unsplash+), mô tả của tác giả có tên địa danh, **từng ảnh được mở xem** để đối chiếu nội dung; đã gọi `download_location` cho mỗi ảnh được chọn theo hướng dẫn API. Cùng đợt này, 2 ảnh bị gắn nhầm nhóm được chuyển (Hang Múa từ `sapa` sang `ninhbinh`, phố đèn lồng Hội An từ `hanoi` sang `hoian`).

| Nhóm | Mô tả (alt) | Tác giả | Trang ảnh |
|---|---|---|---|
| halong | Thuyền trên làn nước xanh ngọc giữa các đảo đá vôi vịnh Hạ Long | Marina Lobato | [unsplash.com/photos/kG7pOXbBfNs](https://unsplash.com/photos/kG7pOXbBfNs) |
| halong | Đảo đá vôi trên vịnh lúc hoàng hôn | Vivu Vietnam | [unsplash.com/photos/wTJQjCQm90k](https://unsplash.com/photos/wTJQjCQm90k) |
| halong | Du thuyền đi qua vịnh giữa các núi đá vôi | Adam Young | [unsplash.com/photos/5RjpoBtb54o](https://unsplash.com/photos/5RjpoBtb54o) |
| halong | Toàn cảnh các đảo trên vịnh nhìn từ trên cao | Ryan Le | [unsplash.com/photos/8-hEg1OuFn8](https://unsplash.com/photos/8-hEg1OuFn8) |
| halong | Du khách chèo kayak qua hang đá trên vịnh | Duc Nguyen | [unsplash.com/photos/z944TIu1kZ0](https://unsplash.com/photos/z944TIu1kZ0) |
| halong | Thuyền neo đậu trong vịnh bao quanh bởi núi đá vôi | Xiaoqian Shen | [unsplash.com/photos/0fHWDfjjiX8](https://unsplash.com/photos/0fHWDfjjiX8) |
| hoian | Du khách đi qua cây cầu treo đèn lồng đỏ ở Hội An | Paul Macdonald | [unsplash.com/photos/H0W4aE-dy7Y](https://unsplash.com/photos/H0W4aE-dy7Y) |
| hoian | Đèn lồng nhiều màu sắc thắp sáng về đêm | Thanh Soledas | [unsplash.com/photos/XGuZ4HlC5qU](https://unsplash.com/photos/XGuZ4HlC5qU) |
| hoian | Thuyền trên sông trước dãy nhà cổ | Juup Schram | [unsplash.com/photos/1_nEuW-prkA](https://unsplash.com/photos/1_nEuW-prkA) |
| hoian | Người đạp xe trên phố cổ treo đèn lồng | Pete Walls | [unsplash.com/photos/gXNgbsazPg8](https://unsplash.com/photos/gXNgbsazPg8) |
| hoian | Người đạp xe trên phố cổ về đêm | Mario La Pergola | [unsplash.com/photos/0dxVxggDQSU](https://unsplash.com/photos/0dxVxggDQSU) |
| hoian | Phố tường vàng treo đèn lồng đỏ, người đạp xe qua (chuyển từ `hanoi` 08/12/2026) | Quang Tran | [unsplash.com/photos/yt1IMMb6hfA](https://unsplash.com/photos/yt1IMMb6hfA) |
| danang | Du khách trên cây cầu cong được nâng bởi bàn tay đá khổng lồ | jet dela cruz | [unsplash.com/photos/5QbZIJV8k4E](https://unsplash.com/photos/5QbZIJV8k4E) |
| danang | Cầu Rồng bắc qua sông, phía sau là thành phố và hàng cọ | Cong Long Vu | [unsplash.com/photos/6Oy-fhKD7Y4](https://unsplash.com/photos/6Oy-fhKD7Y4) |
| danang | Bãi biển và thành phố nhìn từ trên cao | Thach Tran | [unsplash.com/photos/w_0Dk0_JN3A](https://unsplash.com/photos/w_0Dk0_JN3A) |
| danang | Tàu hỏa leo núi màu đỏ bên lâu đài đá trên núi | Hussain Badshah | [unsplash.com/photos/YdwfKwY_pJk](https://unsplash.com/photos/YdwfKwY_pJk) |
| danang | Pháo hoa rực sáng trên sông và thành phố về đêm | Vivu Vietnam | [unsplash.com/photos/XAx8C-1MokU](https://unsplash.com/photos/XAx8C-1MokU) |
| phuquoc | Bãi cát trắng và hàng dừa bên bờ biển | Vivu Vietnam | [unsplash.com/photos/r6CIzamxaek](https://unsplash.com/photos/r6CIzamxaek) |
| phuquoc | Cáp treo vượt biển nhìn về thị trấn ven biển | Abdullah Ahmad | [unsplash.com/photos/wkyjTXvIQIs](https://unsplash.com/photos/wkyjTXvIQIs) |
| phuquoc | Tháp đồng hồ bên bờ biển lúc hoàng hôn | Vivu Vietnam | [unsplash.com/photos/PQkB0dX4BZw](https://unsplash.com/photos/PQkB0dX4BZw) |
| phuquoc | Bãi biển lúc hoàng hôn với con thuyền trên mặt nước | Vivu Vietnam | [unsplash.com/photos/2fhd8aZTn38](https://unsplash.com/photos/2fhd8aZTn38) |
| phuquoc | Thị trấn ven biển với bãi cát và nước biển xanh ngọc | Khai Hoan Chu | [unsplash.com/photos/3QWCNfJMbf4](https://unsplash.com/photos/3QWCNfJMbf4) |
| nhatrang | Bãi biển nhìn từ trên cao | Huy | [unsplash.com/photos/dLkyhhC-e6Y](https://unsplash.com/photos/dLkyhhC-e6Y) |
| nhatrang | Bãi biển với thành phố phía sau | Hải Sơn Đàm | [unsplash.com/photos/ZklRFJUVj8Y](https://unsplash.com/photos/ZklRFJUVj8Y) |
| nhatrang | Thành phố biển nhìn từ đồi hoa | Abhishek S | [unsplash.com/photos/WW8PJCfponc](https://unsplash.com/photos/WW8PJCfponc) |
| nhatrang | Thuyền đánh cá trong bến cảng nhộn nhịp | Jeswin Thomas | [unsplash.com/photos/VuSvdT3RX-g](https://unsplash.com/photos/VuSvdT3RX-g) |
| nhatrang | Thành phố và bãi biển ban ngày | Krisztian Tabori | [unsplash.com/photos/2yqNg-t_lXk](https://unsplash.com/photos/2yqNg-t_lXk) |
| dalat | Đồi núi chìm trong sương sớm | Pete Walls | [unsplash.com/photos/RTSpODtSxTw](https://unsplash.com/photos/RTSpODtSxTw) |
| dalat | Rừng thông xanh bên mặt hồ yên ả | Điệp Zader | [unsplash.com/photos/i29Z07meKds](https://unsplash.com/photos/i29Z07meKds) |
| dalat | Nhà thờ có tháp chuông dưới nắng | Nguyen Khiem | [unsplash.com/photos/j9Tt40nDd38](https://unsplash.com/photos/j9Tt40nDd38) |
| dalat | Nhà ven hồ nhìn ra núi dưới trời xanh | Huy Vo | [unsplash.com/photos/zD7tEg6Dg7Y](https://unsplash.com/photos/zD7tEg6Dg7Y) |
| dalat | Đồng cỏ, rặng cây và núi phía xa | Pete Walls | [unsplash.com/photos/Fl3bY0hWXv4](https://unsplash.com/photos/Fl3bY0hWXv4) |
| sapa | Ruộng bậc thang và nhà nhỏ trong thung lũng núi | Krisztian Tabori | [unsplash.com/photos/9r2yeRccyls](https://unsplash.com/photos/9r2yeRccyls) |
| sapa | Núi xanh nhìn từ trên cao | Doan Tuan | [unsplash.com/photos/3QFQOxGCVmE](https://unsplash.com/photos/3QFQOxGCVmE) |
| sapa | Cáp treo vượt trên biển mây | Vivu Vietnam | [unsplash.com/photos/4yV0yDIOWis](https://unsplash.com/photos/4yV0yDIOWis) |
| sapa | Bản làng nằm giữa thung lũng bao quanh bởi núi | Happysurd Photography | [unsplash.com/photos/GE381hCl2L0](https://unsplash.com/photos/GE381hCl2L0) |
| sapa | Ruộng bậc thang trước mùa gặt bên nhà sàn | Damien Kopp | [unsplash.com/photos/EXJPTXw48F4](https://unsplash.com/photos/EXJPTXw48F4) |
| sapa | Đỉnh Fansipan với lá cờ đỏ giữa trời xanh | Vivu Vietnam | [unsplash.com/photos/8tSX5I6__mU](https://unsplash.com/photos/8tSX5I6__mU) |
| hue | Chùa tháp dưới bầu trời xanh | Degaharu | [unsplash.com/photos/-nosLdNjHY0](https://unsplash.com/photos/-nosLdNjHY0) |
| hue | Tháp chùa bên hàng cây | Kha Vo | [unsplash.com/photos/1rh8S-gY39o](https://unsplash.com/photos/1rh8S-gY39o) |
| hue | Nắng chiếu vào sân đền cổ | Nguyễn Đức | [unsplash.com/photos/xOS_2rwFhcg](https://unsplash.com/photos/xOS_2rwFhcg) |
| hue | Công trình cổ có cầu bắc qua mặt nước | Phương Anh Nguyễn | [unsplash.com/photos/Wg5QlgFdrDQ](https://unsplash.com/photos/Wg5QlgFdrDQ) |
| hanoi | Đường tàu chạy xuyên qua con hẻm | Silver Ringvee | [unsplash.com/photos/niFWqrLdjlE](https://unsplash.com/photos/niFWqrLdjlE) |
| hanoi | Người đội nón lá gánh hàng trên phố | Eirik Skarstein | [unsplash.com/photos/TeeSdbW058I](https://unsplash.com/photos/TeeSdbW058I) |
| hanoi | Công trình kiến trúc cổ giữa hàng cây xanh | Hoang Anh | [unsplash.com/photos/NyvBShnGbPw](https://unsplash.com/photos/NyvBShnGbPw) |
| hanoi | Nhà cao tầng lúc hoàng hôn | Minh Luu | [unsplash.com/photos/XZHK8gR1xh4](https://unsplash.com/photos/XZHK8gR1xh4) |
| saigon | Đường chân trời thành phố về đêm | Tron Le | [unsplash.com/photos/wUk2U5Wirxg](https://unsplash.com/photos/wUk2U5Wirxg) |
| saigon | Thành phố về đêm với cây cầu phía trước | Nhat Tien Huynh | [unsplash.com/photos/rqstnU11Roc](https://unsplash.com/photos/rqstnU11Roc) |
| saigon | Nhà cao tầng nhìn từ trên cao ban ngày | jet dela cruz | [unsplash.com/photos/6p2AkWAIC8E](https://unsplash.com/photos/6p2AkWAIC8E) |
| saigon | Xe máy chạy qua khu chợ trước dãy nhà cũ | Evgeny Matveev | [unsplash.com/photos/zmuhzObtfrY](https://unsplash.com/photos/zmuhzObtfrY) |
| saigon | Đường chân trời thành phố bên kia sông | Leo Cap | [unsplash.com/photos/aF36oyxbgB0](https://unsplash.com/photos/aF36oyxbgB0) |
| ninhbinh | Chùa giữa mặt nước và núi đá | Rowan Heuvel | [unsplash.com/photos/PgSxHidgJHQ](https://unsplash.com/photos/PgSxHidgJHQ) |
| ninhbinh | Cổng đền cổ bên dòng sông và núi | Bernd Dittrich | [unsplash.com/photos/8lBK9egeyoM](https://unsplash.com/photos/8lBK9egeyoM) |
| ninhbinh | Du khách đi thuyền nhỏ trên sông | Jacob Pretorius | [unsplash.com/photos/6Rm7o1eEIgc](https://unsplash.com/photos/6Rm7o1eEIgc) |
| ninhbinh | Thuyền chèo trên sông ban ngày | Just Filip | [unsplash.com/photos/Mt1iIhkBk1I](https://unsplash.com/photos/Mt1iIhkBk1I) |
| ninhbinh | Chùa trên đỉnh núi đá | catherine dionne | [unsplash.com/photos/eqWw7Ee85mg](https://unsplash.com/photos/eqWw7Ee85mg) |
| ninhbinh | Bậc đá dẫn lên đỉnh núi có chùa, nhìn xuống đồng lúa (Hang Múa; chuyển từ `sapa` 08/12/2026) | JB | [unsplash.com/photos/3VK6Urf2vE8](https://unsplash.com/photos/3VK6Urf2vE8) |
| mekong | Người đội nón lá chèo thuyền dọc rặng dừa nước | Paul Macdonald | [unsplash.com/photos/7xH5ixi9Pxw](https://unsplash.com/photos/7xH5ixi9Pxw) |
| mekong | Người phụ nữ chèo thuyền, phía xa là nhà nổi | Paul Macdonald | [unsplash.com/photos/nJbjk4NrbxQ](https://unsplash.com/photos/nJbjk4NrbxQ) |
| mekong | Người đàn ông trên chiếc thuyền xanh giữa sông | Trang Trinh | [unsplash.com/photos/q8yPqjpYcxE](https://unsplash.com/photos/q8yPqjpYcxE) |
| mekong | Du khách đi thuyền trên sông ban ngày | Mike Swigunski | [unsplash.com/photos/z3cTN0mSNko](https://unsplash.com/photos/z3cTN0mSNko) |
| mekong | Cây xanh bên mặt nước ban ngày | diGital Sennin | [unsplash.com/photos/QttaHHgHz_w](https://unsplash.com/photos/QttaHHgHz_w) |
| hotel | Hồ bơi lớn bao quanh bởi hàng cọ | Valeriia Bugaiova | [unsplash.com/photos/_pPHgeHz1uk](https://unsplash.com/photos/_pPHgeHz1uk) |
| hotel | Sảnh khách sạn với ghế chờ và quầy lễ tân | Maverick Frame | [unsplash.com/photos/-l1mdvHjaR4](https://unsplash.com/photos/-l1mdvHjaR4) |
| hotel | Ghế tắm nắng và dù bên hồ bơi dưới hàng cọ | The Anam | [unsplash.com/photos/_twiIcIsp2s](https://unsplash.com/photos/_twiIcIsp2s) |
| hotel | Hồ bơi nhìn ra biển lúc hoàng hôn | Aalo Lens | [unsplash.com/photos/HtKPWiZq5qU](https://unsplash.com/photos/HtKPWiZq5qU) |
| hotel | Sảnh khách sạn nội thất gỗ | Frames For Your Heart | [unsplash.com/photos/zSG-kd-L6vw](https://unsplash.com/photos/zSG-kd-L6vw) |
| hotel | Ghế gỗ bên hồ bơi giữa hàng cọ | Christian Lambert | [unsplash.com/photos/vmIWr0NnpCQ](https://unsplash.com/photos/vmIWr0NnpCQ) |
| room | Giường trải ga trắng với gối tựa | Vojtech Bruzek | [unsplash.com/photos/Yrxr3bsPdS0](https://unsplash.com/photos/Yrxr3bsPdS0) |
| room | Phòng khách sạn giường gỗ nhìn ra vườn | visualsofdana | [unsplash.com/photos/T5pL6ciEn-I](https://unsplash.com/photos/T5pL6ciEn-I) |
| room | Nắng xuyên qua rèm mỏng trong phòng khách sạn | Hiram Huang | [unsplash.com/photos/NIbUk7ATSuw](https://unsplash.com/photos/NIbUk7ATSuw) |
| room | Giường trải ga trắng trong phòng | Point3D Commercial Imaging Ltd. | [unsplash.com/photos/oxeCZrodz78](https://unsplash.com/photos/oxeCZrodz78) |
| room | Phòng ngủ hiện đại có nội thất gỗ và ánh sáng tự nhiên | Marcel Strauß | [unsplash.com/photos/CMHgRFDANH8](https://unsplash.com/photos/CMHgRFDANH8) |
| room | Phòng ngủ giường lớn nhìn ra vườn | João Emanuel | [unsplash.com/photos/0ppqZpWTkXE](https://unsplash.com/photos/0ppqZpWTkXE) |

## Ảnh tour theo điểm đến (`tour-place-photos.ts`)

Điểm đến chỉ tìm được 1–2 ảnh miễn phí phù hợp (08/12/2026, Unsplash API, từng ảnh đã mở xem). Không đủ làm bộ ảnh
gallery nên chỉ dùng cho seed 012 (ảnh tour). Chưa có ảnh phù hợp, tour giữ ảnh minh họa có nhãn: Bạc Liêu, Kiên Giang,
Mộc Châu, Tam Đảo, Pleiku, Buôn Ma Thuột.

| Nhóm | Mô tả (alt) | Tác giả | Trang ảnh |
|---|---|---|---|
| hagiang | Bản làng giữa thung lũng, núi non trùng điệp | Ryan Le | [unsplash.com/photos/Ei7mGIWFlt4](https://unsplash.com/photos/Ei7mGIWFlt4) |
| hagiang | Dãy núi đá vôi trong sương sớm trên đèo Mã Pì Lèng | Dang Cong | [unsplash.com/photos/t5zo38BEB9k](https://unsplash.com/photos/t5zo38BEB9k) |
| caobang | Ruộng lúa chín giữa núi đá vôi ở Trùng Khánh nhìn từ trên cao | Huy Nguyen | [unsplash.com/photos/LZo6i_lTSbw](https://unsplash.com/photos/LZo6i_lTSbw) |
| caobang | Guồng nước tre bên sông, phía sau là núi đá vôi | Quang Nguyen Vinh | [unsplash.com/photos/gRu6x3dOpec](https://unsplash.com/photos/gRu6x3dOpec) |
| condao | Mái cong chùa Vân Sơn, phía xa là núi | Akela Biker | [unsplash.com/photos/10y2kh3TPzc](https://unsplash.com/photos/10y2kh3TPzc) |
| condao | Đoàn xe máy trên con đường ven biển | Tony Pham | [unsplash.com/photos/S24lMtNc7SM](https://unsplash.com/photos/S24lMtNc7SM) |
| muine | Đồi cát đỏ dưới bầu trời mây trắng | Margo Evardson | [unsplash.com/photos/Gry5B9NmYRU](https://unsplash.com/photos/Gry5B9NmYRU) |
| muine | Bình minh trên đồi cát | Melody Temple | [unsplash.com/photos/5PsU7ZefLec](https://unsplash.com/photos/5PsU7ZefLec) |
| phuyen | Mũi đất phủ cây xanh nhô ra biển | Dong Pham | [unsplash.com/photos/xIpxaWFVgPw](https://unsplash.com/photos/xIpxaWFVgPw) |
| quangbinh | Thuyền trên sông Son trước cửa động Phong Nha | pen_ash | [unsplash.com/photos/XW3p2QHqOjI](https://unsplash.com/photos/XW3p2QHqOjI) |
| quangbinh | Thuyền neo trong lòng động Phong Nha | Dennis Vu | [unsplash.com/photos/AuA7CVNkc2s](https://unsplash.com/photos/AuA7CVNkc2s) |
| lyson | Con đường ven vách đá phủ cỏ xanh nhìn ra biển | Abe Bee | [unsplash.com/photos/qJQaBMPulBw](https://unsplash.com/photos/qJQaBMPulBw) |
| quynhon | Ghềnh đá ven biển nước xanh ngọc | Hưng Nguyễn | [unsplash.com/photos/-xwTQMQnwlA](https://unsplash.com/photos/-xwTQMQnwlA) |
| tayninh | Tượng Phật vàng trên đỉnh núi Bà Đen | Hoang Dang Khoa | [unsplash.com/photos/px4wljPvJtI](https://unsplash.com/photos/px4wljPvJtI) |
| tayninh | Tượng trên đỉnh núi Bà Đen giữa biển mây | Vivu Vietnam | [unsplash.com/photos/qIn7qf2yeSk](https://unsplash.com/photos/qIn7qf2yeSk) |
| vungtau | Con đường ven biển nhìn từ trên cao | Nhan Nguyen | [unsplash.com/photos/-i_ScX32Io8](https://unsplash.com/photos/-i_ScX32Io8) |
| camau | Dòng sông và nhà ven sông ở Thới Bình nhìn từ trên cao | Chanh Duong | [unsplash.com/photos/bom1KiGtuR0](https://unsplash.com/photos/bom1KiGtuR0) |

## Ảnh bìa tour trong seed

Seed 008 và 010 chỉ dùng ảnh trong bảng trên; ảnh đầu tiên (`sort_order` nhỏ nhất) là ảnh bìa. Thứ tự bộ ảnh của
mỗi tour 010 khai báo ở trường `photos` trong `scripts/seeds/package-tours/data/tours-*.cjs`: bộ đứng đầu cho ảnh bìa.

| Ngày | Tour | Thay đổi | Ảnh bìa mới |
|---|---|---|---|
| 06/12/2026 | SH-MB-017 Hà Nội – Sa Pa – Fansipan 4 ngày 3 đêm | Ảnh bìa cũ là phố cổ Hà Nội có đèn lồng (bộ `hanoi`), dễ nhầm với Hội An và không nói lên tour Sa Pa. Đổi thứ tự thành `['sapa', 'hanoi']`; bộ ảnh thêm "Cáp treo vượt trên biển mây" (Vivu Vietnam, [unsplash.com/photos/4yV0yDIOWis](https://unsplash.com/photos/4yV0yDIOWis)) | Sa Pa: Núi đồi trùng điệp nhìn từ trên cao, tác giả JB, [unsplash.com/photos/3VK6Urf2vE8](https://unsplash.com/photos/3VK6Urf2vE8) |
| 08/12/2026 | SH-MB-017 Hà Nội – Sa Pa – Fansipan 4 ngày 3 đêm | Ảnh bìa "Núi đồi trùng điệp" của bộ `sapa` thực ra là Hang Múa (Ninh Bình), và ảnh "phố cổ đèn lồng" của bộ `hanoi` là Hội An. Seed 012 gỡ 2 ảnh này khỏi mọi tour đang gắn nhãn sai và thêm 2 ảnh Sa Pa mới cho tour này | Ruộng bậc thang trước mùa gặt bên nhà sàn (Damien Kopp) |

DB đã chạy seed 010 trước ngày này không tự nhận thay đổi (seed bỏ qua tour đã có mã); cập nhật 5 dòng `tour_images`
của SH-MB-017 cho khớp file seed.

## Logo đối tác thanh toán

| File | Nội dung | Nguồn | Ngày tải |
|---|---|---|---|
| `frontend/public/payments/vnpay-logo.svg` | Logo VNPAY (bản chính, không chỉnh sửa) | Website chính thức của VNPAY: [vnpay.vn](https://vnpay.vn), file `https://1889324617.cloud.edgevnpay.vn/assets/images/logo-icon/logo-primary.svg` (logo trên thanh menu của trang) | 21/11/2026 |

Logo VNPAY là nhãn hiệu của Công ty CP Giải pháp Thanh toán Việt Nam (VNPAY), chỉ dùng để chỉ cổng thanh toán mà
website tích hợp; không chỉnh màu, tỷ lệ hay ghép với logo khác. Không dùng logo của phương thức hệ thống không hỗ trợ.

## Logo kênh liên hệ

| File | Nội dung | Nguồn | Ngày thêm |
|---|---|---|---|
| `frontend/public/contact/zalo-logo.png` | Logo Zalo (bản chính, chỉ thu nhỏ còn 112×112 px, giữ nền trong suốt) | File PNG 960×960 px do nhóm cung cấp | 07/12/2026 |

Logo Zalo là nhãn hiệu của Công ty CP VNG, chỉ dùng trên nút "Chat Zalo" để chỉ kênh liên hệ qua Zalo; không chỉnh
màu, tỷ lệ hay ghép với logo khác.

## Bản đồ trang `/van-phong`

Bản đồ vector vẽ bằng MapLibre GL JS (giấy phép BSD-3-Clause) với style `liberty` (sáng) và `dark` (tối) của
[OpenFreeMap](https://openfreemap.org), dữ liệu [OpenStreetMap](https://www.openstreetmap.org/copyright) theo lược đồ
[OpenMapTiles](https://www.openmaptiles.org/). Góc bản đồ ghi: "OpenFreeMap © OpenMapTiles © OpenStreetMap
contributors" (`MAP_ATTRIBUTION` trong `frontend/src/lib/branch-map.ts`).

Điều khoản OpenFreeMap (đọc ngày 07/12/2026, <https://openfreemap.org/tos/>, cập nhật 24/11/2026): miễn phí, không
cần khóa API, không giới hạn lượt xem; dịch vụ "as-is", không cam kết SLA và có thể ngừng bất cứ lúc nào; bắt buộc ghi
nguồn OpenMapTiles và OpenStreetMap; **người tích hợp dịch vụ vào website phải từ 18 tuổi** (người xem bản đồ thì
không). Nhãn quần đảo Hoàng Sa, Trường Sa và Biển Đông do SàiHành tự vẽ; nhãn của tile trong vùng biển này bị ẩn.
