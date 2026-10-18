// Format an amount given in the smallest currency unit (paise/cents).
const symbols = { INR: "₹", USD: "$", EUR: "€", GBP: "£" };

export function formatMoney(minor, currency = "INR") {
  const symbol = symbols[currency] ?? `${currency} `;
  return `${symbol}${(minor / 100).toFixed(2)}`;
}
