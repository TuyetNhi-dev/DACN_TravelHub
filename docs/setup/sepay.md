# SePay Payment Gateway (Sandbox)

SePay sandbox opens its checkout page with a signed HTML form. The form does not fix `payment_method`, so the
customer picks one of the methods enabled for the merchant on SePay's page: VietQR bank transfer
(`BANK_TRANSFER`), NAPAS QR (`NAPAS_BANK_TRANSFER`) or Visa/Mastercard/JCB card (`CARD`). Enable the methods you
want under the gateway settings in my.sepay.vn; SePay has no e-wallet method. For a bank transfer, SePay displays
the QR code;
the browser return carries no payment data. An order is confirmed either by the authenticated IPN at
`/api/payments/sepay/ipn`, or, when the customer comes back, by the server asking SePay's order-detail API itself
(`POST /api/bookings/{id}/pay/sepay/verify`). The second path is what makes a local demo work: SePay cannot deliver
the IPN to `localhost`. The server checks the separate IPN secret, invoice, captured/approved state, currency, amount, and duplicate
transaction before changing a booking.

## Sandbox credentials and environment

In SePay, enable **Test mode**, activate the Payment Gateway and copy the sandbox Merchant ID and Merchant Secret
Key. Configure an IPN secret in the IPN settings (authentication type `SECRET_KEY`) and set its callback URL to:

```text
https://<public-host>/api/payments/sepay/ipn
```

SePay cannot call `localhost`; expose the backend over HTTPS while developing locally. Set these backend environment
variables (or equivalent `dotnet user-secrets` keys):

| Environment variable | User secrets key | Value |
|---|---|---|
| `SePay__MerchantId` | `SePay:MerchantId` | Sandbox Merchant ID |
| `SePay__MerchantSecretKey` | `SePay:MerchantSecretKey` | Sandbox merchant secret used to sign checkout fields |
| `SePay__IpNSecretKey` | `SePay:IpNSecretKey` | Secret configured separately for IPN authentication |
| `SePay__CheckoutUrl` | `SePay:CheckoutUrl` | Defaults to `https://pay-sandbox.sepay.vn/v1/checkout/init` |
| `SePay__ApiUrl` | `SePay:ApiUrl` | Order-detail API host; defaults to `https://pgapi-sandbox.sepay.vn` (production `https://pgapi.sepay.vn`) |
| `SePay__SuccessUrl` | `SePay:SuccessUrl` | Defaults to `http://localhost:3000/payment/result?provider=sepay` |
| `SePay__ErrorUrl` | `SePay:ErrorUrl` | Defaults to local payment result page |
| `SePay__CancelUrl` | `SePay:CancelUrl` | Defaults to local payment result page |

The root `.env.example` lists these variables with empty credential values. Never commit actual credentials. The
merchant secret signs the checkout fields with HMAC-SHA256 and Base64 output, in the order SePay documents:
`order_amount, merchant, currency, operation, order_description, order_invoice_number, customer_id,
payment_method, success_url, error_url, cancel_url`, joined as `name=value` with commas, empty values skipped. The IPN secret is independent
and checked in constant time against `X-Secret-Key`.

The root `.env` is read by Docker Compose, not automatically by `dotnet run`. For local backend development, use
the user-secrets commands below, or export those variables into the shell that starts the backend.

## Local setup

From `backend/src/TravelHub.Api`, set secrets without putting them in source control:

```sh
dotnet user-secrets set "SePay:MerchantId" "<SANDBOX_MERCHANT_ID>"
dotnet user-secrets set "SePay:MerchantSecretKey" "<SANDBOX_MERCHANT_SECRET_KEY>"
dotnet user-secrets set "SePay:IpNSecretKey" "<IPN_SECRET_CONFIGURED_IN_SEPAY>"
```

Set `SePay:SuccessUrl`, `SePay:ErrorUrl`, and `SePay:CancelUrl` to the frontend public URL if it differs from
localhost. The backend stays available when credentials are missing; the SePay payment endpoint returns 503 and
simulated payment remains available.

## Endpoints

| Endpoint | Caller | Purpose |
|---|---|---|
| `POST /api/bookings/{id}/pay/sepay` | Signed-in customer | Returns a signed form field set for SePay sandbox checkout |
| `POST /api/bookings/{id}/pay/sepay/verify` | Signed-in customer (result page) | Asks SePay's order-detail API (Basic auth `merchant_id:merchant_secret`) and records an approved payment like the IPN |
| `POST /api/payments/sepay/ipn` | SePay | Checks `X-Secret-Key` and confirms the booking idempotently |

The checkout's return URLs get `&booking={id}` so the result page (`/payment/result?provider=sepay`) knows which
order to check; it shows the order status the server returns, never anything from the URL. Both paths judge a
payment by one rule (`SePayPayment`: order `CAPTURED`, transaction `APPROVED` `PAYMENT`, VND, amounts equal).

### Chống ghi trùng (idempotency key)

Both paths key the payment by the order's invoice number, which is our booking code: `sepay-{mã đơn}`.

Why not the transaction id: the IPN sends `transaction.id` and `transaction.transaction_id`, the order-detail API
sends only `transactions[].id`, and SePay's docs (IPN page, order-detail page, EN and VI, read 09/12/2026) give no
description of these fields and never say the IPN's id equals the API's. If they differed, an IPN arriving after the
result-page check would be counted as a second payment and queued for a refund of money the customer paid once.
The invoice number is the same on both, and SePay's create-order page says: "`order_invoice_number` must be unique
and not duplicated" (developer.sepay.vn/en/cong-thanh-toan/API/don-hang/form-thanh-toan).

**Trade-off:** if SePay ever captured two payments for the same invoice number, the second would be read as a replay
of the first and would **not** join the refund queue by itself; staff would see it only on SePay's dashboard. A
second payment through another gateway (VNPAY, simulated) for an order already paid via SePay still has its own key
and is queued for refund as before.

**Known limitations (09/12/2026):**

- **Not run against the real SePay sandbox yet** (no sandbox credentials): the checkout form, the order-detail API
  answer and the IPN are checked only by tests with SePay's documented examples.
- **Paying again through SePay for the same order may be refused:** SePay requires `order_invoice_number` to be
  unique, and every checkout of an order sends the same booking code. A customer who leaves SePay's page and tries
  SePay again for that order may get an error from SePay; VNPAY or simulated payment still work for that order.
- **The demo uses VNPAY** (run against its sandbox on 07/12/2026, docs/setup/vnpay.md), not SePay.

`SePayDatabaseTests` checks this on a real database: an IPN then a result-page check with different transaction ids
give one `payments` row, no refund, a confirmed order. It writes rows, so it runs only with `SAIHANH_DB_TESTS=1`
against a database on this machine (otherwise it is reported as skipped), and deletes what it created (back the
database up first):

```sh
SAIHANH_DB_TESTS=1 dotnet test --filter SePayDatabaseTests
```

The checkout page must be `https://pay.sepay.vn/…` or `https://pay-sandbox.sepay.vn/…`: the backend treats any other
`SePay:CheckoutUrl` as not configured, and the frontend posts only to those two (`SEPAY_CHECKOUT_ORIGINS`).

Orders can be paid only when `CanPay` is true: tour and flight-deal holds must be active, while partner-quoted hotel
and flight orders must first be confirmed by staff. The SePay callback does not trust browser return parameters. A
payment received after a hold was released is queued for manual refund, consistent with the existing payment
lifecycle.

SePay's sandbox is isolated from production and uses its own credentials. The QR/checkout can only be exercised
against SePay after configuring merchant credentials. Locally, the result page confirms the order through the
order-detail API; a public HTTPS callback is only needed to test the IPN itself.
