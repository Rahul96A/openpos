import { useEffect, useState } from "react";
import { api } from "./api";
import { formatMoney } from "./money";

const STATUSES = ["", "Pending", "Paid", "Cancelled", "Refunded"];

function StatusPill({ status }) {
  const cls = status === "Paid" ? "on" : status === "Pending" ? "warn" : "off";
  return <span className={`pill ${cls}`}>{status.toLowerCase()}</span>;
}

export default function OrdersView({ onError }) {
  const [orders, setOrders] = useState([]);
  const [filter, setFilter] = useState("");
  const [receipt, setReceipt] = useState(null);

  useEffect(() => { reload(filter); }, [filter]);

  function reload(status) {
    api.listOrders(status || undefined).then(setOrders).catch((e) => onError(e.message));
  }

  function openReceipt(id) {
    onError(null);
    api.getOrder(id).then(setReceipt).catch((e) => onError(e.message));
  }

  return (
    <main className="orders">
      <div className="orders-head">
        <h2>Order history</h2>
        <select value={filter} onChange={(e) => setFilter(e.target.value)}>
          {STATUSES.map((s) => <option key={s} value={s}>{s || "All statuses"}</option>)}
        </select>
      </div>

      <table className="ptable">
        <thead>
          <tr><th>Order #</th><th>When</th><th className="num">Items</th><th className="num">Total</th><th>Status</th><th>Payment</th><th></th></tr>
        </thead>
        <tbody>
          {orders.map((o) => (
            <tr key={o.id}>
              <td><code>{o.orderNumber}</code></td>
              <td className="muted">{new Date(o.createdAt).toLocaleString()}</td>
              <td className="num">{o.itemCount}</td>
              <td className="num">{formatMoney(o.totalMinor, o.currency)}</td>
              <td><StatusPill status={o.status} /></td>
              <td className="muted">{o.paymentStatus ?? "—"}</td>
              <td className="actions"><button className="mini" onClick={() => openReceipt(o.id)}>Receipt</button></td>
            </tr>
          ))}
          {orders.length === 0 && <tr><td colSpan="7" className="muted">No orders yet.</td></tr>}
        </tbody>
      </table>

      {receipt && (
        <div className="modal-backdrop" onClick={() => setReceipt(null)}>
          <div className="receipt-card" onClick={(e) => e.stopPropagation()}>
            <div className="receipt-top">
              <div>
                <h3>OpenPOS</h3>
                <p className="muted">{receipt.orderNumber}</p>
              </div>
              <StatusPill status={receipt.status} />
            </div>
            <p className="muted small">{new Date(receipt.createdAt).toLocaleString()}</p>

            <ul className="receipt-lines">
              {receipt.items.map((i) => (
                <li key={i.productId}>
                  <span>{i.quantity} × {i.name}</span>
                  <span>{formatMoney(i.lineTotalMinor, receipt.currency)}</span>
                </li>
              ))}
            </ul>

            <div className="receipt-totals">
              <div className="row"><span>Subtotal</span><span>{formatMoney(receipt.subtotalMinor, receipt.currency)}</span></div>
              <div className="row"><span>Tax ({(receipt.taxRateBps / 100).toFixed(1)}%)</span><span>{formatMoney(receipt.taxMinor, receipt.currency)}</span></div>
              <div className="row grand"><span>Total</span><span>{formatMoney(receipt.totalMinor, receipt.currency)}</span></div>
            </div>

            {receipt.payment && (
              <p className="muted small">
                Paid via {receipt.payment.provider} ({receipt.payment.method ?? "—"}) · {receipt.payment.status}
                <br />ref <code>{receipt.payment.providerRef}</code>
              </p>
            )}

            <div className="receipt-btns">
              <button className="secondary compact" onClick={() => window.print()}>Print</button>
              <button className="primary compact" onClick={() => setReceipt(null)}>Close</button>
            </div>
          </div>
        </div>
      )}
    </main>
  );
}
