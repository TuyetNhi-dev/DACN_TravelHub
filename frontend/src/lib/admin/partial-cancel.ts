/** "Hủy bớt khách" (plan-biz-6, 6b): what the screen allows; PartialCancelRules on the server decides. */

interface Party {
  id?: string;
  passengerType: string;
}

interface OrderFacts {
  serviceType: string;
  itemStatus: string;
  startDate: string | null;
  passengers: Party[];
}

/** Paid tour orders before departure with more than one traveller, for branch managers and admins. */
export function canPartialCancel(booking: OrderFacts, today: string, capabilities: { manageCatalog: boolean })
  : boolean {
  return capabilities.manageCatalog && booking.serviceType === "tour" && booking.itemStatus === "confirmed"
    && booking.startDate !== null && booking.startDate > today && booking.passengers.length > 1;
}

/** Same refusals as the server, so staff learn before asking for a quote; null when the choice can go ahead. */
export function selectionProblem(party: Party[], chosen: string[]): string | null {
  if (chosen.length === 0) return "Chọn khách cần hủy.";
  const staying = party.filter(p => !chosen.includes(p.id ?? ""));
  if (staying.length === 0) return "Không hủy hết khách ở đây: dùng \"Hủy đơn đã thanh toán\".";
  const adults = staying.filter(p => p.passengerType === "adult").length;
  if (adults === 0) return "Đơn phải còn ít nhất 1 người lớn.";
  if (staying.filter(p => p.passengerType === "infant").length > adults) {
    return "Mỗi người lớn đi kèm tối đa 1 em bé.";
  }
  return null;
}
