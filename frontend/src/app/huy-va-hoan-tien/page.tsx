import { CancellationTiersTable } from "@/components/bookings/CancellationTiersTable";
import { ContentPage } from "@/components/content/ContentPage";
import { cancellationPolicy } from "@/data/policies";

export const metadata = { title: "Chính sách hủy & hoàn tiền | SàiHành" };

export default function CancellationPage() {
  return (
    <ContentPage document={cancellationPolicy}>
      <section aria-labelledby="bang-phi-huy">
        <h2 id="bang-phi-huy">Bảng phí hủy</h2>
        <CancellationTiersTable />
      </section>
    </ContentPage>
  );
}
