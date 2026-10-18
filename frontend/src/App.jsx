import { useState } from "react";
import PosView from "./PosView";
import AdminView from "./AdminView";
import "./App.css";

export default function App() {
  const [view, setView] = useState("pos");
  const [error, setError] = useState(null);

  return (
    <div className="app">
      <header className="topbar">
        <h1>OpenPOS</h1>
        <span className="tag">open-source point of sale</span>
        <nav className="tabs">
          <button className={view === "pos" ? "tab active" : "tab"} onClick={() => { setView("pos"); setError(null); }}>Sale</button>
          <button className={view === "admin" ? "tab active" : "tab"} onClick={() => { setView("admin"); setError(null); }}>Catalog</button>
        </nav>
      </header>

      {error && <div className="banner error">{error}</div>}

      {view === "pos" ? <PosView onError={setError} /> : <AdminView onError={setError} />}

      <footer className="foot">
        Demo build — the <strong>sandbox</strong> provider moves no real money. Add Razorpay
        test keys (<code>Payments:Razorpay</code>) to charge through a real hosted checkout.
      </footer>
    </div>
  );
}
