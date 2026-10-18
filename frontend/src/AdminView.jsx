import { useEffect, useState } from "react";
import { api } from "./api";
import { formatMoney } from "./money";

const blank = { sku: "", name: "", description: "", priceRupees: "", currency: "INR", stockQty: 0, isActive: true };
const KEY_STORE = "openpos.adminKey";

function toForm(p) {
  return {
    sku: p.sku, name: p.name, description: p.description ?? "",
    priceRupees: (p.priceMinor / 100).toString(), currency: p.currency,
    stockQty: p.stockQty, isActive: p.isActive,
  };
}

function readStoredKey() {
  try { return localStorage.getItem(KEY_STORE) ?? ""; } catch { return ""; }
}

export default function AdminView({ onError }) {
  const [gate, setGate] = useState("checking"); // checking | locked | open
  const [adminKey, setAdminKey] = useState(readStoredKey());
  const [keyInput, setKeyInput] = useState("");

  const [products, setProducts] = useState([]);
  const [editingId, setEditingId] = useState(null);
  const [form, setForm] = useState(blank);
  const [busy, setBusy] = useState(false);

  // Decide whether a key is needed, and validate any stored one.
  useEffect(() => {
    (async () => {
      try {
        const { required } = await api.adminAuthRequired();
        if (!required) { setGate("open"); return; }
        const stored = readStoredKey();
        if (stored) {
          try { await api.adminPing(stored); setAdminKey(stored); setGate("open"); return; }
          catch { /* fall through to locked */ }
        }
        setGate("locked");
      } catch (e) {
        onError(e.message);
        setGate("locked");
      }
    })();
  }, []);

  useEffect(() => { if (gate === "open") reload(); }, [gate]);

  function reload() {
    api.listProducts(true).then(setProducts).catch((e) => onError(e.message));
  }

  async function unlock(e) {
    e.preventDefault();
    onError(null);
    try {
      await api.adminPing(keyInput);
      try { localStorage.setItem(KEY_STORE, keyInput); } catch { /* ignore */ }
      setAdminKey(keyInput);
      setGate("open");
    } catch {
      onError("Invalid admin key.");
    }
  }

  function lock() {
    try { localStorage.removeItem(KEY_STORE); } catch { /* ignore */ }
    setAdminKey("");
    setKeyInput("");
    setGate("locked");
  }

  function startNew() { setEditingId("new"); setForm(blank); onError(null); }
  function startEdit(p) { setEditingId(p.id); setForm(toForm(p)); onError(null); }
  function cancel() { setEditingId(null); setForm(blank); }

  const set = (k) => (e) => {
    const v = e.target.type === "checkbox" ? e.target.checked : e.target.value;
    setForm((f) => ({ ...f, [k]: v }));
  };

  async function save() {
    const price = Number(form.priceRupees);
    if (!form.sku.trim() || !form.name.trim()) return onError("SKU and Name are required.");
    if (Number.isNaN(price) || price < 0) return onError("Price must be a non-negative number.");
    const body = {
      sku: form.sku.trim(),
      name: form.name.trim(),
      description: form.description.trim() || null,
      priceMinor: Math.round(price * 100),
      currency: form.currency || "INR",
      stockQty: Number(form.stockQty) || 0,
      isActive: !!form.isActive,
    };
    onError(null);
    setBusy(true);
    try {
      if (editingId === "new") await api.createProduct(body, adminKey);
      else await api.updateProduct(editingId, body, adminKey);
      cancel();
      reload();
    } catch (e) {
      onError(e.status === 401 ? "Admin key rejected — please unlock again." : e.message);
    } finally {
      setBusy(false);
    }
  }

  async function remove(p) {
    if (!window.confirm(`Delete "${p.name}"? Past bills keep their own snapshot.`)) return;
    onError(null);
    setBusy(true);
    try { await api.deleteProduct(p.id, adminKey); reload(); }
    catch (e) { onError(e.status === 401 ? "Admin key rejected — please unlock again." : e.message); }
    finally { setBusy(false); }
  }

  if (gate === "checking") return <main className="admin"><p className="muted">Checking access…</p></main>;

  if (gate === "locked") {
    return (
      <main className="admin">
        <h2>Catalog — admin access</h2>
        <form className="unlock" onSubmit={unlock}>
          <p className="muted">This catalog is protected. Enter the admin key to manage products.</p>
          <input type="password" placeholder="Admin key" value={keyInput}
            onChange={(e) => setKeyInput(e.target.value)} autoFocus />
          <button className="primary compact" type="submit">Unlock</button>
        </form>
      </main>
    );
  }

  return (
    <main className="admin">
      <div className="admin-head">
        <h2>Catalog management</h2>
        <div className="admin-actions">
          <button className="primary compact" onClick={startNew}>+ Add product</button>
          {adminKey && <button className="link" onClick={lock}>Lock</button>}
        </div>
      </div>

      {editingId && (
        <div className="editor">
          <h3>{editingId === "new" ? "New product" : "Edit product"}</h3>
          <div className="form-grid">
            <label>SKU<input value={form.sku} onChange={set("sku")} placeholder="COF-001" /></label>
            <label>Name<input value={form.name} onChange={set("name")} placeholder="Filter Coffee" /></label>
            <label className="wide">Description<input value={form.description} onChange={set("description")} /></label>
            <label>Price ({form.currency})<input type="number" min="0" step="0.01" value={form.priceRupees} onChange={set("priceRupees")} /></label>
            <label>Currency<input value={form.currency} onChange={set("currency")} /></label>
            <label>Stock<input type="number" min="0" value={form.stockQty} onChange={set("stockQty")} /></label>
            <label className="check"><input type="checkbox" checked={form.isActive} onChange={set("isActive")} /> Active</label>
          </div>
          <div className="editor-btns">
            <button className="primary compact" disabled={busy} onClick={save}>{busy ? "Saving…" : "Save"}</button>
            <button className="secondary compact" disabled={busy} onClick={cancel}>Cancel</button>
          </div>
        </div>
      )}

      <table className="ptable">
        <thead>
          <tr><th>SKU</th><th>Name</th><th className="num">Price</th><th className="num">Stock</th><th>Status</th><th></th></tr>
        </thead>
        <tbody>
          {products.map((p) => (
            <tr key={p.id} className={p.isActive ? "" : "inactive"}>
              <td><code>{p.sku}</code></td>
              <td>{p.name}</td>
              <td className="num">{formatMoney(p.priceMinor, p.currency)}</td>
              <td className="num">{p.stockQty}</td>
              <td>{p.isActive ? <span className="pill on">active</span> : <span className="pill off">hidden</span>}</td>
              <td className="actions">
                <button className="mini" onClick={() => startEdit(p)}>Edit</button>
                <button className="mini danger" onClick={() => remove(p)}>Delete</button>
              </td>
            </tr>
          ))}
          {products.length === 0 && (
            <tr><td colSpan="6" className="muted">No products yet. Add one above.</td></tr>
          )}
        </tbody>
      </table>
    </main>
  );
}
