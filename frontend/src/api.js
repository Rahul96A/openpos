// Thin wrapper over the OpenPos backend API.
// Override the base URL with VITE_API_BASE in a .env file if needed.
const BASE = import.meta.env.VITE_API_BASE ?? "http://localhost:5131/api";

async function request(path, options = {}) {
  const res = await fetch(`${BASE}${path}`, {
    headers: { "Content-Type": "application/json" },
    ...options,
  });
  if (!res.ok) {
    const text = await res.text();
    throw new Error(text || `${res.status} ${res.statusText}`);
  }
  return res.status === 204 ? null : res.json();
}

export const api = {
  // Catalog
  listProducts: (includeInactive = false) =>
    request(`/products${includeInactive ? "?includeInactive=true" : ""}`),
  createProduct: (body) =>
    request("/products", { method: "POST", body: JSON.stringify(body) }),
  updateProduct: (id, body) =>
    request(`/products/${id}`, { method: "PUT", body: JSON.stringify(body) }),
  deleteProduct: (id) => request(`/products/${id}`, { method: "DELETE" }),

  // Orders
  createOrder: (items, taxRateBps) =>
    request("/orders", { method: "POST", body: JSON.stringify({ items, taxRateBps }) }),
  getOrder: (id) => request(`/orders/${id}`),

  // Payments
  paymentProviders: () => request("/payment-providers"),
  startPayment: (orderId, body) =>
    request(`/orders/${orderId}/payment`, { method: "POST", body: JSON.stringify(body) }),
  paymentStatus: (providerRef) => request(`/payments/${providerRef}`),
  simulatePayment: (providerRef, outcome) =>
    request(`/payments/${providerRef}/simulate`, {
      method: "POST",
      body: JSON.stringify({ outcome }),
    }),
};
