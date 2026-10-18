import { useEffect, useMemo, useState } from "react";
import { api } from "./api";
import { formatMoney } from "./money";

export default function PosView({ onError }) {
  const [products, setProducts] = useState([]);
  const [cart, setCart] = useState({});
  const [taxPct, setTaxPct] = useState(18);
  const [providers, setProviders] = useState([]);
  const [provider, setProvider] = useState("sandbox");
  const [method, setMethod] = useState("upi");

  const [order, setOrder] = useState(null);
  const [payment, setPayment] = useState(null);
  const [busy, setBusy] = useState(false);

  useEffect(() => {
    reloadProducts();
    api.paymentProviders().then((p) => {
      setProviders(p);
      if (p.length) setProvider(p[0]);
    }).catch(() => {});
  }, []);

  function reloadProducts() {
    api.listProducts().then(setProducts).catch((e) => onError(e.message));
  }

  const byId = useMemo(() => Object.fromEntries(products.map((p) => [p.id, p])), [products]);

  const lines = Object.entries(cart)
    .filter(([, qty]) => qty > 0)
    .map(([id, qty]) => ({ product: byId[id], qty }))
    .filter((l) => l.product);

  const currency = lines[0]?.product.currency ?? "INR";
  const subtotal = lines.reduce((s, l) => s + l.product.priceMinor * l.qty, 0);
  const tax = Math.round((subtotal * taxPct) / 100);
  const total = subtotal + tax;

  const addToCart = (id) => setCart((c) => ({ ...c, [id]: (c[id] ?? 0) + 1 }));
  const setQty = (id, qty) => setCart((c) => ({ ...c, [id]: Math.max(0, qty) }));

  function resetSale() {
    setCart({});
    setOrder(null);
    setPayment(null);
    onError(null);
    reloadProducts();
  }

  async function run(fn) {
    onError(null);
    setBusy(true);
    try { await fn(); } catch (e) { onError(e.message); } finally { setBusy(false); }
  }

  const createBill = () => run(async () => {
    const items = lines.map((l) => ({ productId: l.product.id, quantity: l.qty }));
    setOrder(await api.createOrder(items, Math.round(taxPct * 100)));
  });

  const startPayment = () => run(async () => {
    const returnUrl = `${window.location.origin}`; // where a real gateway redirects back
    setPayment(await api.startPayment(order.id, { provider, method, returnUrl }));
  });

  const simulate = (outcome) => run(async () => {
    await api.simulatePayment(payment.providerRef, outcome);
    const o = await api.getOrder(order.id);
    setOrder(o);
    setPayment((p) => ({ ...p, status: o.payment?.status ?? p.status }));
  });

  const refreshStatus = () => run(async () => {
    const pay = await api.paymentStatus(payment.providerRef);
    const o = await api.getOrder(order.id);
    setOrder(o);
    setPayment((p) => ({ ...p, status: pay.status }));
  });

  const paid = order?.status === "Paid";
  const isSandbox = payment?.provider === "sandbox";

  return (
    <main className="layout">
      <section className="catalog">
        <h2>Catalog</h2>
        <div className="grid">
          {products.map((p) => (
            <button key={p.id} className="card" disabled={!!order}
              onClick={() => addToCart(p.id)} title={p.description ?? ""}>
              <span className="card-name">{p.name}</span>
              <span className="card-price">{formatMoney(p.priceMinor, p.currency)}</span>
              <span className="card-sku">{p.sku} · {p.stockQty} in stock</span>
            </button>
          ))}
        </div>
      </section>

      <aside className="cart">
        <div className="cart-head">
          <h2>{order ? `Bill ${order.orderNumber}` : "Current sale"}</h2>
          {order && <button className="link" onClick={resetSale}>+ New sale</button>}
        </div>

        {lines.length === 0 && !order && <p className="muted">Tap a product to add it.</p>}

        <ul className="lines">
          {(order ? order.items : lines.map((l) => ({
            productId: l.product.id, name: l.product.name,
            unitPriceMinor: l.product.priceMinor, quantity: l.qty,
            lineTotalMinor: l.product.priceMinor * l.qty,
          }))).map((it) => (
            <li key={it.productId} className="line">
              <div className="line-main">
                <span>{it.name}</span>
                <span>{formatMoney(it.lineTotalMinor, currency)}</span>
              </div>
              <div className="line-sub">
                {order ? (
                  <span className="muted">{it.quantity} × {formatMoney(it.unitPriceMinor, currency)}</span>
                ) : (
                  <span className="qty">
                    <button onClick={() => setQty(it.productId, it.quantity - 1)}>−</button>
                    <span>{it.quantity}</span>
                    <button onClick={() => setQty(it.productId, it.quantity + 1)}>+</button>
                    <span className="muted"> × {formatMoney(it.unitPriceMinor, currency)}</span>
                  </span>
                )}
              </div>
            </li>
          ))}
        </ul>

        {(lines.length > 0 || order) && (
          <div className="totals">
            <div className="row">
              <span>Subtotal</span>
              <span>{formatMoney(order ? order.subtotalMinor : subtotal, currency)}</span>
            </div>
            <div className="row">
              <span>
                Tax
                {!order && (
                  <input className="tax-input" type="number" min="0" max="100" step="0.5"
                    value={taxPct} onChange={(e) => setTaxPct(Number(e.target.value))} />
                )}
                {order ? ` (${(order.taxRateBps / 100).toFixed(1)}%)` : "%"}
              </span>
              <span>{formatMoney(order ? order.taxMinor : tax, currency)}</span>
            </div>
            <div className="row grand">
              <span>Total</span>
              <span>{formatMoney(order ? order.totalMinor : total, currency)}</span>
            </div>
          </div>
        )}

        {!order && lines.length > 0 && (
          <button className="primary" disabled={busy} onClick={createBill}>
            {busy ? "Creating…" : "Create bill"}
          </button>
        )}

        {order && !paid && (
          <div className="pay">
            <div className="field">
              <label>Provider</label>
              <select value={provider} disabled={!!payment} onChange={(e) => setProvider(e.target.value)}>
                {providers.map((p) => <option key={p} value={p}>{p}</option>)}
              </select>
            </div>
            <div className="field">
              <label>Method</label>
              <select value={method} disabled={!!payment} onChange={(e) => setMethod(e.target.value)}>
                <option value="upi">UPI</option>
                <option value="card">Card</option>
                <option value="cash">Cash</option>
              </select>
            </div>

            {!payment ? (
              <button className="primary" disabled={busy} onClick={startPayment}>
                {busy ? "Starting…" : `Charge ${formatMoney(order.totalMinor, currency)}`}
              </button>
            ) : (
              <div className="sim">
                <p className="muted">
                  {payment.provider} intent <code>{payment.providerRef}</code> · {payment.status}
                </p>

                {isSandbox && payment.status !== "Succeeded" && (
                  <div className="sim-btns">
                    <button className="ok" disabled={busy} onClick={() => simulate("succeeded")}>Simulate success</button>
                    <button className="warn" disabled={busy} onClick={() => simulate("failed")}>Fail</button>
                    <button disabled={busy} onClick={() => simulate("cancelled")}>Cancel</button>
                  </div>
                )}

                {!isSandbox && payment.checkoutUrl && payment.status !== "Succeeded" && (
                  <div className="gateway">
                    <a className="primary as-link" href={payment.checkoutUrl} target="_blank" rel="noreferrer">
                      Open {payment.provider} checkout ↗
                    </a>
                    <button className="secondary" disabled={busy} onClick={refreshStatus}>
                      {busy ? "Checking…" : "I've paid — refresh status"}
                    </button>
                  </div>
                )}
              </div>
            )}
          </div>
        )}

        {paid && (
          <div className="receipt">
            <div className="paid-badge">✓ PAID</div>
            <p>{formatMoney(order.totalMinor, currency)} via {order.payment.provider} ({order.payment.method})</p>
            <button className="primary" onClick={resetSale}>New sale</button>
          </div>
        )}
      </aside>
    </main>
  );
}
