import { BudgetPlanner } from "@/components/tours/BudgetPlanner";
import { vietnamToday } from "@/lib/format";
import { budgetFormFromParams } from "@/lib/tours/budget";

export const metadata = { title: "Gợi ý tour theo ngân sách | SàiHành" };

type SearchParams = Promise<Record<string, string | string[] | undefined>>;

export default async function BudgetToursPage({ searchParams }: { searchParams: SearchParams }) {
  const params = await searchParams;
  const get = (key: string) => (typeof params[key] === "string" ? params[key] : null);
  const form = budgetFormFromParams(get, vietnamToday());
  return <BudgetPlanner key={JSON.stringify(form)} initialForm={form} searchOnLoad={get("budget") !== null} />;
}
