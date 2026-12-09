import type { Metadata } from "next";
import { SePayResult } from "@/components/payments/SePayResult";
import { VnPayResult } from "@/components/payments/VnPayResult";
import { sePayReturn } from "@/lib/booking/sepay-return";
import { vnPayCallbackQuery } from "@/lib/booking/vnpay-return";

export const metadata: Metadata = {
  title: "Kết quả thanh toán | SàiHành",
  robots: { index: false, follow: false },
};

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

export default async function PaymentResultPage({ searchParams }: { searchParams: SearchParams }) {
  const params = await searchParams;
  if (params.provider === "sepay") return <SePayResult result={sePayReturn(params)} />;
  return <VnPayResult query={vnPayCallbackQuery(params)} />;
}
