import type { ContentDocument } from "@/types/content";
import { CONTACT_LINE, UPDATED } from "@/data/policies";

/** Terms of use and the cancellation policy; the privacy pages are in policies.ts. Update this file with the code. */
export const termsOfUse: ContentDocument = {
  title: "Thỏa thuận sử dụng",
  updated: UPDATED,
  intro: "Khi dùng website SàiHành, bạn đồng ý với các điều kiện dưới đây.",
  sections: [
    { id: "do-an", heading: "1. Website đồ án mô phỏng", paragraphs: [
      "SàiHành là website đồ án chuyên ngành của sinh viên HUTECH, không phải doanh nghiệp lữ hành thật. Tour, giá, "
        + "lịch khởi hành, khách sạn, chuyến bay và thông tin liên hệ là dữ liệu mô phỏng. Không có dịch vụ du lịch "
        + "thật nào được cung cấp và thanh toán hiện không trừ tiền thật.",
    ] },
    { id: "tai-khoan", heading: "2. Tài khoản", items: [
      "Bạn cung cấp họ tên và email chính xác. Tài khoản đăng ký bằng mật khẩu chỉ hoạt động sau khi bạn nhập đúng mã "
        + "6 số gửi tới email; mật khẩu tối thiểu 12 ký tự.",
      "Bạn có thể đăng nhập bằng Google; nếu email đó đã có tài khoản SàiHành, hai tài khoản được liên kết.",
      "Bạn tự bảo mật mật khẩu và mã xác nhận. SàiHành không bao giờ hỏi mã xác nhận qua điện thoại hay tin nhắn.",
      "Cần lưu số điện thoại liên hệ trong tài khoản trước khi đặt chỗ.",
    ] },
    { id: "dat-cho", heading: "3. Đặt chỗ", items: [
      "Tour: khi tạo đơn, chỗ được giữ trong lúc bạn thanh toán (số phút ghi trên trang tour). Thanh toán trong thời "
        + "gian này thì đơn được xác nhận; quá hạn thì đơn tự hủy và chỗ được trả lại.",
      "Khách sạn và vé máy bay: giá là giá hợp đồng với đối tác. Đơn chờ nhân viên xác nhận với đối tác trước, sau "
        + "đó bạn mới thanh toán. SàiHành không cam kết còn phòng hay còn ghế trước khi xác nhận.",
      "Vé deal (có ghi \"Xác nhận ngay\") được giữ ghế 10 phút như tour.",
      "Giỏ hàng chỉ lưu lựa chọn, không giữ chỗ và không giữ giá.",
    ] },
    { id: "gia", heading: "4. Giá có thể thay đổi", paragraphs: [
      "Giá hiển thị có thể thay đổi theo thời điểm đặt. Tổng tiền của đơn luôn do hệ thống tính lại theo giá của lịch "
        + "khởi hành hoặc báo giá tại lúc đặt, không dựa trên số tiền hiển thị trên trình duyệt hay trong giỏ hàng.",
    ] },
    { id: "su-dung", heading: "5. Sử dụng đúng mục đích", items: [
      "Không dùng công cụ tự động gửi số lượng lớn yêu cầu; hệ thống giới hạn số lần thao tác để chống lạm dụng.",
      "Không nhập thông tin của người khác khi chưa được họ đồng ý.",
      "Không tìm cách truy cập dữ liệu của người dùng khác hoặc khu vực quản trị.",
    ] },
    { id: "trach-nhiem", heading: "6. Giới hạn trách nhiệm", paragraphs: [
      "Vì đây là website mô phỏng, nhóm thực hiện không chịu trách nhiệm về quyết định du lịch thật dựa trên thông tin "
        + "trên website. Nội dung cẩm nang du lịch chỉ mang tính tham khảo chung. Website có thể tạm dừng "
        + "hoặc thay đổi "
        + "chức năng bất cứ lúc nào trong quá trình làm đồ án.",
    ] },
    { id: "lien-quan", heading: "7. Chính sách liên quan", items: [
      "Chính sách riêng tư và Chính sách bảo vệ dữ liệu cá nhân: cách website xử lý dữ liệu của bạn.",
      "Chính sách hủy & hoàn tiền: khi nào bạn tự hủy được đơn.",
    ] },
    { id: "lien-he", heading: "8. Liên hệ", paragraphs: [CONTACT_LINE] },
  ],
};

export const cancellationPolicy: ContentDocument = {
  title: "Chính sách hủy & hoàn tiền",
  updated: UPDATED,
  intro: "Quy định dưới đây khớp với cách hệ thống đang xử lý đơn. Phần nào chưa được làm trên hệ thống đều ghi rõ.",
  sections: [
    { id: "tu-huy", heading: "1. Khi nào bạn tự hủy được đơn", paragraphs: [
      "Mở đơn từ trang Đơn của tôi, nút \"Hủy đơn\" chỉ hiện khi đơn đủ cả hai điều kiện:",
    ], items: [
      "Đơn chưa thanh toán và chưa được xác nhận: đang giữ chỗ chờ thanh toán (tour, vé deal), đang chờ đối tác xác "
        + "nhận, hoặc đã được đối tác xác nhận nhưng bạn chưa thanh toán (khách sạn, vé máy bay).",
      "Chưa đến ngày sử dụng dịch vụ (ngày khởi hành hoặc ngày nhận phòng).",
    ] },
    { id: "da-thanh-toan", heading: "2. Đơn đã thanh toán", items: [
      "Tour đã thanh toán: bấm \"Hủy đơn\" trên trang đơn để tự hủy, đến hết ngày trước ngày khởi hành. Trước khi "
        + "xác nhận, hệ thống hiện mức phí và số tiền hoàn lại; phí tính theo bảng ở mục 4.",
      "Tour đặt theo lịch ghi \"Giá ưu đãi\": vẫn hủy được để trả chỗ, nhưng không được hoàn tiền.",
      "Trong ngày khởi hành, và với khách sạn, vé máy bay đã thanh toán: vui lòng liên hệ tổng đài. Giá phòng ghi "
        + "\"Không hoàn hủy\" không được hoàn tiền khi hủy.",
    ] },
    { id: "tu-dong-huy", heading: "3. Đơn tự hủy", items: [
      "Tour và vé deal: nếu không thanh toán trong thời gian giữ chỗ, đơn tự hủy và chỗ được trả lại. Bạn không "
        + "mất phí.",
      "Khách sạn và vé máy bay: nếu đối tác báo hết phòng hoặc hết chỗ, đơn chuyển sang trạng thái không thành công. "
        + "Bạn chưa thanh toán ở bước này nên không mất phí.",
    ] },
    { id: "phi-huy", heading: "4. Phí hủy tour đã thanh toán", paragraphs: [
      "Phí tính trên giá trị tour (tổng tiền đơn sau khuyến mãi; hủy bớt khách thì trên phần bị hủy), theo số ngày "
        + "từ hôm nay (giờ Việt Nam) đến ngày khởi hành; số tiền được làm tròn đến đồng. Bạn được hoàn phần đã trả "
        + "vượt quá phí; nếu đã trả ít hơn phí (đơn đặt cọc) thì không phải trả thêm khi hủy cả đơn. Bảng phí dưới đây "
        + "lấy trực tiếp từ hệ thống, đúng mức được áp dụng khi bạn hủy.",
    ] },
    { id: "dat-coc", heading: "5. Đặt cọc", items: [
      "Tour khởi hành từ 15 ngày trở lên tính từ ngày đặt có thể chọn đặt cọc 50% tổng tiền (làm tròn lên đến "
        + "1.000 đ) thay vì trả hết. Còn dưới 15 ngày, hoặc lịch \"Giá ưu đãi\" không hoàn tiền: cần trả hết.",
      "Sau khi cọc, đơn được xác nhận và giữ chỗ chắc chắn. Phần còn lại thanh toán đến hết ngày khởi hành − 7 ngày "
        + "(giờ Việt Nam) bằng nút \"Thanh toán phần còn lại\" trên trang đơn; SàiHành gửi email nhắc trước hạn "
        + "2 ngày.",
      "Vé điện tử (mã QR) có sau khi thanh toán đủ; đơn còn nợ chưa check-in được.",
      "Quá hạn chưa thanh toán, đơn tự hủy theo chính sách hủy ở mục 4: phí tính trên giá trị tour, hoàn phần đã "
        + "trả vượt quá phí (nếu có).",
    ] },
    { id: "hoan-tien", heading: "6. Hoàn tiền", items: [
      "Thanh toán hiện là mô phỏng, không trừ tiền thật, nên không phát sinh hoàn tiền thật.",
      "Thanh toán qua VNPAY (môi trường thử nghiệm): khoản hoàn sau khi hủy được ghi nhận ngay và nhân viên hoàn thủ "
        + "công qua VNPAY.",
      "Khi dùng cổng VNPAY (môi trường thử nghiệm): nếu VNPAY báo đã trừ tiền nhưng thời gian giữ chỗ đã hết và đơn đã "
        + "tự hủy, giao dịch được ghi nhận là cần hoàn tiền và nhân viên xử lý hoàn tiền thủ công qua VNPAY. Việc hoàn "
        + "tiền này đang áp dụng thử nghiệm.",
    ] },
    { id: "lien-he", heading: "7. Liên hệ", paragraphs: [CONTACT_LINE] },
  ],
};
