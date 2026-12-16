import { SITE_CONTACT } from "@/data/site-contact";
import type { ContentDocument } from "@/types/content";

/**
 * Policy pages. Every statement describes what the code does today (checked against the backend on 21/11/2026):
 * 8-hour sign-in session, 6-digit email OTP valid 10 minutes and cancelled after 5 wrong tries, passwords of at
 * least 12 characters hashed with PBKDF2, 10-minute tour holds, cancellation only before payment and before the
 * trip, simulated payment and the VNPAY and SePay sandboxes. Update this file with the code. Terms of use and the
 * cancellation policy live in terms.ts (same date and contact line).
 */
export const UPDATED = "21/11/2026";
export const CONTACT_LINE = `Email: ${SITE_CONTACT.email} · Tổng đài: ${SITE_CONTACT.hotline} (${SITE_CONTACT.hours}). `
  + "Đây là thông tin liên hệ mô phỏng của đồ án; trong bản demo, nhóm thực hiện tiếp nhận yêu cầu trực tiếp.";

export const privacyPolicy: ContentDocument = {
  title: "Chính sách riêng tư",
  updated: "13/12/2026",
  intro: "Trang này nói ngắn gọn SàiHành thu thập gì khi bạn dùng website, dùng để làm gì và lưu ở đâu. "
    + "Phần chi tiết theo pháp luật về bảo vệ dữ liệu cá nhân nằm ở trang Chính sách bảo vệ dữ liệu cá nhân.",
  sections: [
    { id: "du-lieu-thu-thap", heading: "1. Dữ liệu chúng tôi thu thập", items: [
      "Tài khoản: họ tên, email, mật khẩu (chỉ lưu dạng băm, không ai đọc được mật khẩu gốc), số điện thoại liên hệ "
        + "nếu bạn lưu. Nếu đăng nhập bằng Google, chúng tôi lưu thêm mã định danh tài khoản Google do "
        + "Google cung cấp. Thời điểm bạn tích đồng ý với Chính sách bảo vệ dữ liệu cá nhân và Thỏa thuận sử dụng "
        + "cũng được lưu.",
      "Đơn đặt chỗ: dịch vụ bạn chọn, ngày đi, số khách, giá đã tính, trạng thái đơn và thời điểm thanh toán.",
      "Hành khách: họ tên từng người, loại khách (người lớn/trẻ em) và ngày sinh nếu bạn nhập (không bắt buộc).",
      "Ghi chú đặc biệt của từng khách đi tour (ví dụ ăn chay, dị ứng, tình trạng sức khỏe), nếu bạn tự nguyện nhập. "
        + "Đây là dữ liệu cá nhân nhạy cảm: không bắt buộc, chỉ nhân viên phụ trách chuyến đi xem được, dùng để chuẩn "
        + "bị bữa ăn và hỗ trợ bạn trong chuyến đi; không đưa vào email, thống kê hay trợ lý Hành, và được xóa cùng "
        + "đơn.",
      "Yêu cầu dịch vụ cộng thêm (vé tham quan, thuê xe, visa, tour đoàn): họ tên, số điện thoại, email nếu có, "
        + "ghi chú và các thông tin của từng dịch vụ (ví dụ ngày đi, số người). Chúng tôi không hỏi và không lưu số "
        + "hộ chiếu hay số căn cước, và không lưu địa chỉ IP của bạn.",
      "Giỏ hàng: tour, lịch khởi hành và số khách bạn đã lưu; khi đã đăng nhập, giỏ lưu theo tài khoản.",
      "Mã xác nhận email: chỉ lưu dạng băm, hết hạn sau 10 phút.",
      "Trợ lý Hành: tin nhắn bạn gõ chỉ dùng để trả lời trong cuộc trò chuyện đó; SàiHành không lưu nội dung trò "
        + "chuyện vào cơ sở dữ liệu.",
    ] },
    { id: "cookie", heading: "2. Cookie và bộ nhớ trình duyệt", paragraphs: [
      "Chúng tôi chỉ dùng cookie cần thiết để website hoạt động, không dùng cookie quảng cáo hay theo dõi:",
    ], items: [
      "Cookie phiên đăng nhập: giữ bạn đăng nhập tối đa 8 giờ, sau đó cần đăng nhập lại.",
      "Cookie chống giả mạo yêu cầu (CSRF): bảo vệ các thao tác như đặt chỗ, thanh toán, hủy đơn.",
      "Bộ nhớ trình duyệt (localStorage) trên máy của bạn: khu vực khởi hành bạn chọn, giao diện sáng/tối và giỏ "
        + "hàng khi chưa đăng nhập. Khi bạn đăng nhập, giỏ hàng này được chuyển vào tài khoản rồi xóa "
        + "khỏi trình duyệt. "
        + "Bạn có thể xóa dữ liệu này bất cứ lúc nào trong cài đặt trình duyệt.",
      "Bản nháp đặt tour (sessionStorage, chỉ trong tab đang mở): họ tên, ghi chú hành khách và thông tin liên hệ "
        + "đã điền ở trang đặt tour, để tải lại trang không mất. Bản nháp bị xóa khi đơn được tạo hoặc khi bạn đóng "
        + "tab, và không gửi lên máy chủ cho tới khi bạn bấm đặt.",
    ] },
    { id: "muc-dich", heading: "3. Chúng tôi dùng dữ liệu để làm gì", items: [
      "Tạo và bảo vệ tài khoản, gửi mã xác nhận qua email.",
      "Tạo đơn, giữ chỗ tour, tính tiền, để nhân viên liên hệ xác nhận và hỗ trợ bạn.",
      "Liên hệ lại theo yêu cầu dịch vụ cộng thêm bạn gửi (bạn phải tích đồng ý trước khi gửi).",
      "Không dùng dữ liệu để quảng cáo và không bán dữ liệu cho bất kỳ ai.",
    ] },
    { id: "chia-se", heading: "4. Chia sẻ dữ liệu", items: [
      "Nhân viên và quản trị viên của SàiHành xem đơn và yêu cầu dịch vụ để xử lý; khách hàng chỉ xem được dữ liệu "
        + "của chính mình.",
      "Dịch vụ gửi email (Gmail SMTP) nhận địa chỉ email và nội dung thư chứa mã xác nhận.",
      "Google nhận yêu cầu đăng nhập khi bạn chọn \"Tiếp tục với Google\".",
      "Trợ lý Hành gửi tin nhắn của cuộc trò chuyện tới Google Gemini để tạo câu trả lời. Vui lòng không gõ thông tin "
        + "cá nhân như số điện thoại hay mã đơn vào khung trò chuyện.",
      "Thanh toán: bạn chọn thanh toán mô phỏng (không trừ tiền) hoặc cổng VNPAY, SePay (môi trường thử nghiệm). "
        + "Với VNPAY và SePay, bạn nhập thông tin thẻ hoặc chuyển khoản trên trang của cổng; SàiHành không nhận và "
        + "không lưu số thẻ, chỉ lưu mã giao dịch và kết quả thanh toán cổng gửi về.",
    ] },
    { id: "luu-tru", heading: "5. Lưu ở đâu và bao lâu", paragraphs: [
      "Dữ liệu lưu trên máy chủ cơ sở dữ liệu MySQL do nhóm thực hiện đồ án quản lý, kết nối có mã hóa. Tài khoản, đơn "
        + "và yêu cầu dịch vụ được giữ trong thời gian đồ án vận hành để bạn xem lại lịch sử; khi kết thúc đồ án, dữ "
        + "liệu demo có thể được xóa toàn bộ. Món trong giỏ được xóa khi bạn xóa, khi bạn đặt lịch đó, hoặc khi lịch "
        + "khởi hành bị xóa khỏi hệ thống.",
    ] },
    { id: "quyen", heading: "6. Quyền của bạn", paragraphs: [
      "Bạn có thể xem và sửa số điện thoại trong trang Tài khoản, xem đơn trong trang Đơn của tôi và xóa món khỏi giỏ "
        + "bất cứ lúc nào. Hiện website chưa có chức năng tự xóa tài khoản; để yêu cầu xem, sửa hoặc xóa dữ liệu khác, "
        + "hãy liên hệ theo mục bên dưới. Chi tiết các quyền theo pháp luật nằm ở trang Chính sách bảo vệ "
        + "dữ liệu cá nhân.",
    ] },
    { id: "lien-he", heading: "7. Liên hệ", paragraphs: [CONTACT_LINE] },
  ],
};

export const dataProtectionPolicy: ContentDocument = {
  title: "Chính sách bảo vệ dữ liệu cá nhân",
  updated: UPDATED,
  intro: "Chính sách này mô tả cách SàiHành xử lý dữ liệu cá nhân, căn cứ theo pháp luật Việt Nam về bảo vệ dữ liệu "
    + "cá nhân. Vì đây là website đồ án sinh viên, nhóm thực hiện đóng vai trò bên kiểm soát và xử lý dữ liệu trong "
    + "phạm vi bản demo.",
  sections: [
    { id: "can-cu", heading: "1. Căn cứ pháp lý", paragraphs: [
      "Chính sách này căn cứ các văn bản đang có hiệu lực sau:",
    ], items: [
      "Luật Bảo vệ dữ liệu cá nhân số 91/2025/QH15, được Quốc hội thông qua ngày 26/6/2025, có hiệu lực từ 01/01/2026.",
      "Nghị định số 356/2025/NĐ-CP quy định chi tiết Luật Bảo vệ dữ liệu cá nhân, có hiệu lực từ 01/01/2026. Nghị định "
        + "này thay thế Nghị định 13/2023/NĐ-CP về bảo vệ dữ liệu cá nhân (đã hết hiệu lực).",
      "Chính sách chỉ tóm tắt cách website áp dụng các văn bản trên, chưa đối chiếu với từng điều khoản "
        + "cụ thể. Khi cần "
        + "chính xác, vui lòng đọc toàn văn trên Cổng thông tin điện tử Chính phủ.",
    ] },
    { id: "loai-du-lieu", heading: "2. Loại dữ liệu được xử lý", paragraphs: [
      "Website chỉ xử lý dữ liệu cá nhân cơ bản: họ tên, email, số điện thoại, ngày sinh của hành khách (nếu bạn "
        + "nhập), thông tin đơn đặt chỗ và yêu cầu dịch vụ. Website không thu thập dữ liệu tài chính, sinh trắc học "
        + "hay vị trí, không hỏi số căn cước, hộ chiếu hay thông tin thẻ. Danh sách đầy đủ từng trường dữ liệu có ở "
        + "trang Chính sách riêng tư.",
      "Dữ liệu nhạy cảm duy nhất là ô \"Ghi chú\" của từng khách đi tour (ăn chay, dị ứng, sức khỏe…). Ô này không "
        + "bắt buộc: bạn tự nguyện cung cấp, và việc nhập ghi chú là sự đồng ý cho đúng mục đích chuẩn bị bữa ăn và hỗ "
        + "trợ bạn trong chuyến đi. Chỉ nhân viên phụ trách chuyến đi (danh sách đoàn của chi nhánh điều hành) xem "
        + "được; ghi chú không được gửi qua email, không vào thống kê, không gửi cho trợ lý AI, và được xóa cùng đơn.",
    ] },
    { id: "muc-dich", heading: "3. Mục đích và cơ sở xử lý", items: [
      "Thực hiện dịch vụ bạn yêu cầu: tạo tài khoản, đặt chỗ, liên hệ xác nhận đơn và hỗ trợ.",
      "Sự đồng ý của bạn: bạn chủ động tích đồng ý khi đăng ký tài khoản (hoặc ở màn hình Hoàn tất đăng ký khi đăng "
        + "nhập bằng Google lần đầu) và khi gửi yêu cầu dịch vụ cộng thêm; thời điểm đồng ý được lưu lại. Khi chưa "
        + "đồng ý, tài khoản không dùng được các tính năng cần đăng nhập.",
      "An toàn hệ thống: phiên đăng nhập, chống giả mạo yêu cầu và giới hạn số lần thao tác để chống lạm dụng.",
    ] },
    { id: "bao-ve", heading: "4. Biện pháp bảo vệ", items: [
      "Mật khẩu băm bằng thuật toán PBKDF2; mã xác nhận email chỉ lưu dạng băm, hết hạn sau 10 phút và bị hủy sau "
        + "5 lần nhập sai.",
      "Phân quyền: khách hàng chỉ truy cập dữ liệu của mình; nhân viên và quản trị viên mới xem được đơn và yêu cầu "
        + "dịch vụ để xử lý.",
      "Câu lệnh truy vấn cơ sở dữ liệu luôn tham số hóa; kết nối tới cơ sở dữ liệu có mã hóa.",
      "Không ghi mật khẩu, mã xác nhận hay thông tin cá nhân vào nhật ký hệ thống.",
    ] },
    { id: "luu-tru", heading: "5. Thời gian lưu trữ", paragraphs: [
      "Dữ liệu được lưu trong thời gian đồ án vận hành và có thể được xóa toàn bộ khi kết thúc đồ án. Phiên đăng nhập "
        + "hết hạn sau 8 giờ. Dữ liệu trong trình duyệt (localStorage) do bạn quản lý và có thể tự xóa.",
    ] },
    { id: "ben-thu-ba", heading: "6. Bên nhận dữ liệu", items: [
      "Dịch vụ gửi email (Gmail SMTP): địa chỉ email và thư chứa mã xác nhận.",
      "Google: khi bạn chọn đăng nhập bằng Google.",
      "VNPAY: khi cổng thanh toán VNPAY (môi trường thử nghiệm) được dùng, VNPAY xử lý thông tin thẻ trên trang của "
        + "họ; SàiHành không nhận và không lưu số thẻ.",
      "Dữ liệu không được bán hay chuyển cho bên khác vì mục đích quảng cáo.",
    ] },
    { id: "quyen", heading: "7. Quyền của chủ thể dữ liệu", paragraphs: [
      "Theo pháp luật về bảo vệ dữ liệu cá nhân, bạn có các quyền như: được biết về việc xử lý dữ liệu; đồng ý hoặc "
        + "không đồng ý, rút lại sự đồng ý; xem, chỉnh sửa hoặc yêu cầu chỉnh sửa dữ liệu; yêu cầu xóa, hạn chế xử lý "
        + "hoặc phản đối việc xử lý dữ liệu; khiếu nại, tố cáo, khởi kiện và yêu cầu bồi thường theo quy định.",
      "Trên website, bạn tự sửa được số điện thoại liên hệ và xóa món trong giỏ. Các yêu cầu khác (ví dụ xóa tài "
        + "khoản) hiện được nhóm xử lý thủ công khi bạn liên hệ; website chưa có chức năng tự xóa tài khoản.",
    ] },
    { id: "su-co", heading: "8. Khi có sự cố", paragraphs: [
      "Nếu phát hiện dữ liệu bị lộ hoặc truy cập trái phép, nhóm sẽ khóa nguyên nhân, đánh giá phạm vi ảnh hưởng và "
        + "thông báo cho người bị ảnh hưởng qua email đã đăng ký.",
    ] },
    { id: "lien-he", heading: "9. Liên hệ", paragraphs: [CONTACT_LINE] },
  ],
};
