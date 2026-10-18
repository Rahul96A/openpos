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
- Pluggable payment providers resolved by name (`sandbox` included)
- Order lifecycle: `Pending → Paid` driven by the gateway outcome
- Money stored in minor units (paise/cents) as integers — no float rounding
- React POS UI: tap to add, charge, and settle a sale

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
│  ├─ Payments/              IPaymentProvider, sandbox provider, registry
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
| GET    | `/api/products`                        | List catalog                         |
| POST   | `/api/products`                        | Create a product                     |
| POST   | `/api/orders`                          | Create an order from product lines   |
| GET    | `/api/orders/{id}`                     | Get an order (with items + payment)  |
| GET    | `/api/payment-providers`               | List registered providers            |
| POST   | `/api/orders/{id}/payment`             | Start a payment for an order         |
| GET    | `/api/payments/{ref}`                  | Reconcile / poll payment status      |
| POST   | `/api/payments/{ref}/simulate`         | **Sandbox only** — settle an intent  |

In production, `/simulate` is replaced by the gateway's **webhook**, which
calls the same reconciliation logic (`ApplyOutcomeAsync`).

## Adding a real payment provider

1. Implement `IPaymentProvider` (e.g. `RazorpayPaymentProvider`) using the
   provider's **official SDK and test keys**. `InitiateAsync` creates the
   gateway order/intent and returns its reference + hosted checkout URL.
2. Register it in `Program.cs` alongside the sandbox and set
   `Payments:DefaultProvider` in `appsettings.json`.
3. Add a webhook controller that verifies the provider's signature and calls
   the existing reconciliation to flip the order to `Paid`.

No card data, PANs, or credentials are ever stored by this app — hosted/
tokenized gateway flows handle all sensitive data. Going live with card
acceptance also means PCI-DSS scope and a real merchant agreement.

## License

MIT (see `LICENSE`). Add your own if you prefer a different one.
