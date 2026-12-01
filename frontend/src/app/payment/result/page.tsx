import type { Metadata } from "next";
import { VnPayResult } from "@/components/payments/VnPayResult";
import { vnPayCallbackQuery } from "@/lib/booking/vnpay-return";

export const metadata: Metadata = {
  title: "Kết quả thanh toán | SàiHành",
  robots: { index: false, follow: false },
};

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

export default async function PaymentResultPage({ searchParams }: { searchParams: SearchParams }) {
  return <VnPayResult query={vnPayCallbackQuery(await searchParams)} />;
}
