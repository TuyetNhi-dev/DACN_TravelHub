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
payment by one rule (`SePayPayment`: order `CAPTURED`, transaction `APPROVED` `PAYMENT`, VND, amounts equal) and
key it by SePay's transaction `id` (`sepay-{id}`), the only identifier both the IPN and the order-detail API carry,
so whichever comes first records it and the other replays it. **Not yet checked against the live sandbox:** that the
IPN's `transaction.id` equals the order-detail API's `transactions[].id` (SePay's docs do not say). After the first
sandbox payment, compare `payments.idempotency_key` with SePay's dashboard; if they differ, an IPN after a verify
would be counted as a duplicate payment.

Orders can be paid only when `CanPay` is true: tour and flight-deal holds must be active, while partner-quoted hotel
and flight orders must first be confirmed by staff. The SePay callback does not trust browser return parameters. A
payment received after a hold was released is queued for manual refund, consistent with the existing payment
lifecycle.

SePay's sandbox is isolated from production and uses its own credentials. The QR/checkout can only be exercised
against SePay after configuring merchant credentials. Locally, the result page confirms the order through the
order-detail API; a public HTTPS callback is only needed to test the IPN itself.
