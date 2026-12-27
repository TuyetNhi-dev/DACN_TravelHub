import { DEPOSIT_RULE, dueDayLabel, paymentChoices } from "@/lib/booking/deposit";
import { formatCurrency } from "@/lib/format";
import type { PaymentPlan, TourQuote } from "@/types/booking";

interface PaymentPlanChoiceProps {
  quote: TourQuote;
  plan: PaymentPlan;
  onChange: (plan: PaymentPlan) => void;
}

/** "Trả hết" or "Đặt cọc 50%": the deposit is listed only when the server offers it for this order. */
export function PaymentPlanChoice({ quote, plan, onChange }: PaymentPlanChoiceProps) {
  const choices = paymentChoices(quote.total, quote.deposit);
  return (
    <fieldset className="sh-panel payment-plan">
      <legend>Hình thức thanh toán</legend>
      {choices.map(choice => (
        <label key={choice.value} className="sh-check">
          <input type="radio" name="payment-plan" value={choice.value} checked={plan === choice.value}
            onChange={() => onChange(choice.value)} />
          <span>
            {choice.label}: <strong>{formatCurrency(choice.amount)}</strong>
            {choice.balance !== undefined && choice.dueDate && (
              <small className="sh-hint">
                Còn lại {formatCurrency(choice.balance)}, thanh toán {dueDayLabel(choice.dueDate)}. {DEPOSIT_RULE}
              </small>
            )}
          </span>
        </label>
      ))}
      {!quote.deposit && quote.depositRefusal && <p className="sh-hint" role="note">{quote.depositRefusal}</p>}
    </fieldset>
  );
}
