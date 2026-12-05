import type { Metadata } from "next";
import Link from "next/link";
import { VnPayResult } from "@/components/payments/VnPayResult";
import { vnPayCallbackQuery } from "@/lib/booking/vnpay-return";

export const metadata: Metadata = {
  title: "Kết quả thanh toán | SàiHành",
  robots: { index: false, follow: false },
};

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

export default async function PaymentResultPage({ searchParams }: { searchParams: SearchParams }) {
  const params = await searchParams;
  if (params.provider === "sepay") {
    return (
      <main className="sh-page-shell">
        <section className="sh-card" aria-labelledby="sepay-result-title">
          <h1 id="sepay-result-title">Đang xác nhận thanh toán</h1>
          <p>SePay sẽ gửi thông báo bảo mật để xác nhận đơn. Vui lòng tải lại trang đơn hàng sau ít phút.</p>
          <Link className="btn btn-primary" href="/don-hang">Xem đơn hàng</Link>
        </section>
      </main>
    );
  }
  return <VnPayResult query={vnPayCallbackQuery(params)} />;
}
