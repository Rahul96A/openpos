import { useState } from "react";
import PosView from "./PosView";
import AdminView from "./AdminView";
import OrdersView from "./OrdersView";
import "./App.css";

const TABS = [
  { id: "pos", label: "Sale" },
  { id: "orders", label: "Orders" },
  { id: "admin", label: "Catalog" },
];

export default function App() {
  const [view, setView] = useState("pos");
  const [error, setError] = useState(null);

  const go = (id) => { setView(id); setError(null); };

  return (
    <div className="app">
      <header className="topbar">
        <h1>OpenPOS</h1>
        <span className="tag">open-source point of sale</span>
        <nav className="tabs">
          {TABS.map((t) => (
            <button key={t.id} className={view === t.id ? "tab active" : "tab"} onClick={() => go(t.id)}>{t.label}</button>
          ))}
        </nav>
      </header>

      {error && <div className="banner error">{error}</div>}

      {view === "pos" && <PosView onError={setError} />}
      {view === "orders" && <OrdersView onError={setError} />}
      {view === "admin" && <AdminView onError={setError} />}

      <footer className="foot">
        Demo build — the <strong>sandbox</strong> provider moves no real money. Add Razorpay
        test keys (<code>Payments:Razorpay</code>) to charge through a real hosted checkout.
      </footer>
    </div>
  );
}
