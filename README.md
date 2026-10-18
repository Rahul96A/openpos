# OpenPOS

An **original, open-source point-of-sale / billing** web app — ASP.NET Core
Web API + React. Built from scratch. It is *not* a copy or reverse-engineering
of any proprietary POS/payment product; it talks to payment gateways through
their own official, documented integrations.

It ships with a **sandbox payment provider** so the whole flow runs locally
with no gateway account and no real money. The payment layer is an interface,
so a real gateway (Razorpay, Stripe, a UPI PSP, or Pine Labs' official **Plural**
APIs for merchants) can be added as a drop-in provider.

## Features

- Product catalog (SKU, price, stock), seeded with a demo menu
- Cart → bill with configurable tax rate
- Orders with snapshotted line items and totals (prices frozen at sale time)
- Pluggable payment providers resolved by name — **sandbox** + **Razorpay**
  (official SDK, hosted Payment Links, webhook-reconciled)
- Order lifecycle: `Pending → Paid` driven by the gateway outcome
- Money stored in minor units (paise/cents) as integers — no float rounding
- React POS UI: tap to add, charge, and settle a sale
- **Catalog admin screen**: add / edit / delete products, show or hide them

## Stack

| Layer    | Tech                                      |
|----------|-------------------------------------------|
| Backend  | ASP.NET Core 10 Web API, EF Core (SQLite) |
| Frontend | React 19 + Vite                           |

## Project layout

```
PineLabs/
├─ backend/OpenPos.Api/      ASP.NET Core Web API
│  ├─ Models/                Product, Order, OrderItem, Payment
│  ├─ Data/PosDbContext.cs   EF Core context + demo seed
│  ├─ Payments/              IPaymentProvider, sandbox + Razorpay, registry, reconciler
│  ├─ Dtos/                  request/response contracts
│  └─ Controllers/           Products, Orders, Payments
├─ frontend/                 React + Vite POS UI
└─ OpenPos.sln
```

## Run it

Two terminals.

**Backend** (http://localhost:5131):

```bash
cd backend/OpenPos.Api
dotnet run --launch-profile http
```

The SQLite file `openpos.db` is created automatically on first run and
seeded with demo products. Delete it to reset.

**Frontend** (http://localhost:5173):

```bash
cd frontend
npm install
npm run dev
```

Open http://localhost:5173, add products, **Create bill**, **Charge**, then
**Simulate success** to settle the sandbox payment.

## API

| Method | Route                                  | Purpose                              |
|--------|----------------------------------------|--------------------------------------|
| GET    | `/api/products`                        | List catalog (`?includeInactive=true`) |
| POST   | `/api/products`                        | Create a product                     |
| PUT    | `/api/products/{id}`                   | Update a product                     |
| DELETE | `/api/products/{id}`                   | Delete a product                     |
| POST   | `/api/orders`                          | Create an order from product lines   |
| GET    | `/api/orders/{id}`                     | Get an order (with items + payment)  |
| GET    | `/api/payment-providers`               | List registered providers            |
| POST   | `/api/orders/{id}/payment`             | Start a payment for an order         |
| GET    | `/api/payments/{ref}`                  | Reconcile / poll payment status      |
| POST   | `/api/payments/{ref}/simulate`         | **Sandbox only** — settle an intent  |
| POST   | `/api/webhooks/razorpay`               | Razorpay webhook (signature-verified)|

The sandbox `/simulate` endpoint and the Razorpay webhook both funnel through
one reconciler (`PaymentReconciler`), so order status is updated the same way
regardless of provider.

## Razorpay (real gateway) — test mode

A working `RazorpayPaymentProvider` is included, built on the official
`Razorpay` .NET SDK and **Payment Links**. It stays dormant until you add
test keys, so the app runs on the sandbox alone out of the box.

1. Create a free Razorpay account and grab your **Test** key id/secret from
   the dashboard (Settings → API Keys). Put them in configuration — prefer
   user-secrets over committing them:

   ```bash
   cd backend/OpenPos.Api
   dotnet user-secrets init
   dotnet user-secrets set "Payments:Razorpay:KeyId" "rzp_test_xxxxxxxx"
   dotnet user-secrets set "Payments:Razorpay:KeySecret" "xxxxxxxxxxxxxxxx"
   ```

   On restart, `razorpay` appears in the provider dropdown. Choosing it and
   charging creates a hosted payment link; the UI opens it in a new tab.

2. **Webhook** (so paid links settle automatically). In the dashboard add a
   webhook pointing at `https://<your-host>/api/webhooks/razorpay` for the
   events `payment_link.paid`, `payment_link.cancelled`, `payment_link.expired`,
   set a secret, and configure it:

   ```bash
   dotnet user-secrets set "Payments:Razorpay:WebhookSecret" "your_webhook_secret"
   ```

   The endpoint verifies the `X-Razorpay-Signature` header against the raw
   body before acting. For local testing, expose the port with a tunnel
   (e.g. `ngrok http 5131`) and use the tunnel URL in the dashboard. Until
   the webhook arrives, "I've paid — refresh status" polls the gateway.

### Adding another provider (Stripe, Pine Labs Plural, a UPI PSP…)

Implement `IPaymentProvider` with the provider's official SDK/test keys,
register it in `Program.cs`, and (if it uses webhooks) add a signature-verified
endpoint that calls `PaymentReconciler`. Set `Payments:DefaultProvider` to
pick the default.

No card data, PANs, or credentials are ever stored by this app — hosted/
tokenized gateway flows handle all sensitive data. Going live with card
acceptance also means PCI-DSS scope and a real merchant agreement.

## License

MIT (see `LICENSE`). Add your own if you prefer a different one.
