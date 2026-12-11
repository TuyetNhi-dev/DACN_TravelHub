import type { Metadata } from "next";
import { TourCheckoutPage } from "@/components/checkout/TourCheckoutPage";
import { parseCheckout } from "@/lib/booking/checkout";
import { firstParam } from "@/lib/route-params";

export const metadata: Metadata = {
  title: "Đặt tour | SàiHành",
  robots: { index: false, follow: false },
};

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

/** ?tour=&departure=&adults=&children=&infants=[&buoc=xac-nhan], from the tour page or the cart's "Đặt ngay". */
export default async function TourCheckoutRoute({ searchParams }: { searchParams: SearchParams }) {
  const query = await searchParams;
  const values = Object.fromEntries(Object.entries(query).map(([key, value]) => [key, firstParam(value)]));
  const { choice, step } = parseCheckout(values);
  return <TourCheckoutPage choice={choice} step={step} />;
}
