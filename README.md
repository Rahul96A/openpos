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
- Pluggable payment providers resolved by name — **sandbox**, **Razorpay**,
  and **Pine Labs Plural** (all via official SDKs/APIs, webhook-reconciled)
- Order lifecycle: `Pending → Paid` driven by the gateway outcome
- Money stored in minor units (paise/cents) as integers — no float rounding
- React POS UI: tap to add, charge, and settle a sale
- **Order history + printable receipts** (Orders tab)
- **Catalog admin screen**: add / edit / delete products, show or hide them,
  protected by an admin-key gate
- **Test suite**: xUnit unit + full HTTP integration tests

## Stack

| Layer    | Tech                                      |
|----------|-------------------------------------------|
| Backend  | ASP.NET Core 10 Web API, EF Core (SQLite) |
| Frontend | React 19 + Vite                           |
| Tests    | xUnit + ASP.NET Core `WebApplicationFactory` |

## Project layout

```
PineLabs/
├─ backend/OpenPos.Api/      ASP.NET Core Web API
│  ├─ Models/                Product, Order, OrderItem, Payment
│  ├─ Data/PosDbContext.cs   EF Core context + demo seed
│  ├─ Payments/              IPaymentProvider, sandbox + Razorpay + Plural, registry, reconciler
│  ├─ Auth/                  AdminAuthorize (X-Admin-Key gate)
│  ├─ Dtos/                  request/response contracts
│  └─ Controllers/           Products, Orders, Payments, Webhooks, Admin
├─ backend/OpenPos.Api.Tests/  xUnit unit + integration tests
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

Open http://localhost:5173. On **Sale**, add products, **Create bill**,
**Charge**, then **Simulate success** to settle the sandbox payment. **Orders**
shows history + printable receipts. **Catalog** manages products (unlock with
`dev-admin-key` in Development).

## API

| Method | Route                                  | Purpose                              |
|--------|----------------------------------------|--------------------------------------|
| GET    | `/api/products`                        | List catalog (`?includeInactive=true`) |
| POST   | `/api/products`                        | Create a product                     |
| POST   | `/api/products`                        | Create a product *(admin)*           |
| PUT    | `/api/products/{id}`                   | Update a product *(admin)*           |
| DELETE | `/api/products/{id}`                   | Delete a product *(admin)*           |
| GET    | `/api/orders`                          | List orders (`?status=&skip=&take=`) |
| POST   | `/api/orders`                          | Create an order from product lines   |
| GET    | `/api/orders/{id}`                     | Get an order (with items + payment)  |
| GET    | `/api/payment-providers`               | List registered providers            |
| POST   | `/api/orders/{id}/payment`             | Start a payment for an order         |
| GET    | `/api/payments/{ref}`                  | Reconcile / poll payment status      |
| POST   | `/api/payments/{ref}/simulate`         | **Sandbox only** — settle an intent  |
| POST   | `/api/webhooks/razorpay`               | Razorpay webhook (signature-verified)|
| POST   | `/api/webhooks/plural`                 | Plural webhook (re-fetches real status) |
| GET    | `/api/admin/auth-required`             | Whether an admin key is required     |
| GET    | `/api/admin/ping`                      | Validate an admin key *(admin)*      |

Endpoints marked *(admin)* require the `X-Admin-Key` header when an admin key
is configured. The sandbox `/simulate`, the Razorpay webhook, and the Plural
webhook all funnel through one idempotent reconciler (`PaymentReconciler`), so
order status updates the same way regardless of provider.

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

## Pine Labs Plural (real gateway) — UAT/sandbox

`PluralPaymentProvider` integrates Pine Labs' **official Plural Online APIs**
(the documented merchant integration, not a reverse-engineered one):
OAuth2 client-credentials token → create order (`/api/pay/v1/orders`) →
hosted `checkout_url` → authenticated status fetch (`/api/pay/v1/orders/{id}`).
Dormant until UAT/live credentials are set.

1. Get your **UAT** Client ID/Secret from the Plural dashboard
   (Settings → Credentials) and configure them:

   ```bash
   cd backend/OpenPos.Api
   dotnet user-secrets set "Payments:Plural:ClientId" "your_client_id"
   dotnet user-secrets set "Payments:Plural:ClientSecret" "your_client_secret"
   # BaseUrl defaults to the UAT host https://pluraluat.v2.pinepg.in
   ```

   `plural` then appears in the provider dropdown; charging creates a Plural
   order and opens its hosted checkout.

2. **Webhook** — add `https://<your-host>/api/webhooks/plural` in the
   dashboard. Because Plural's webhook-signature scheme isn't publicly
   documented, this endpoint does **not** trust the webhook body: it extracts
   the order id and re-fetches the authoritative status from Plural over an
   authenticated call before updating anything. A spoofed webhook therefore
   can't mark an order paid. "I've paid — refresh status" does the same fetch
   on demand.

### Adding another provider (Stripe, a UPI PSP…)

Implement `IPaymentProvider` with the provider's official SDK/test keys,
register it in `Program.cs`, and (if it uses webhooks) add an endpoint that
calls `PaymentReconciler`. Set `Payments:DefaultProvider` to pick the default.

No card data, PANs, or credentials are ever stored by this app — hosted/
tokenized gateway flows handle all sensitive data. Going live with card
acceptance also means PCI-DSS scope and a real merchant agreement.

## Admin access

Catalog-mutating endpoints are gated by an `X-Admin-Key` header checked against
`Admin:ApiKey`:

- **Empty key (default in `appsettings.json`)** → gate off; anyone can edit.
- **Key set** → the Catalog tab shows an unlock screen; the key is kept in the
  browser and sent on create/edit/delete. The included Development config sets
  `dev-admin-key` so the gate is on when you run locally.

Set your own for anything real (never commit it):

```bash
dotnet user-secrets set "Admin:ApiKey" "a-long-random-string"
```

This is a pragmatic shared-key gate, not multi-user auth — swap in JWT/OIDC for
real deployments.

## Tests

```bash
dotnet test
```

`backend/OpenPos.Api.Tests` has xUnit **unit** tests (provider status mapping,
the sandbox provider) and **integration** tests that boot the whole app with
`WebApplicationFactory` against a throwaway SQLite DB — covering order-total
math, the full sandbox payment flow, order history, and the admin-key gate.

## License

MIT (see `LICENSE`). Add your own if you prefer a different one.
