const inr = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR', minimumFractionDigits: 2, maximumFractionDigits: 2 })
const num = new Intl.NumberFormat('en-IN', { maximumFractionDigits: 2 })

// ₹1,51,200.00
export const money = (v) => (v === null || v === undefined || v === '' ? '—' : inr.format(Number(v)))
export const number = (v) => (v === null || v === undefined ? '—' : num.format(Number(v)))

// "2026-12-14" -> "14 Dec 2026"; ISO date-times -> "14 Dec 2026, 10:42"
export function date(v) {
  if (!v) return '—'
  const d = typeof v === 'string' && v.length === 10 ? new Date(v + 'T00:00:00') : new Date(v)
  return d.toLocaleDateString('en-IN', { day: '2-digit', month: 'short', year: 'numeric' })
}
export function dateTime(v) {
  if (!v) return '—'
  const d = new Date(v.endsWith?.('Z') || /[+-]\d\d:\d\d$/.test(v) ? v : v + 'Z')   // API times are UTC
  return d.toLocaleString('en-IN', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' })
}

// Local calendar dates for <input type="date">
export function isoDate(d = new Date()) {
  const p = (n) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}`
}
export const addDays = (iso, n) => { const d = new Date(iso + 'T00:00:00'); d.setDate(d.getDate() + n); return isoDate(d) }
export const thisMonth = () => isoDate().slice(0, 7)

// "PartiallyPaid" -> "Partially paid"
export const words = (s) => (s ? s.replace(/([a-z])([A-Z])/g, '$1 $2').replace(/^./, (c) => c.toUpperCase()).replace(/ (\w)/g, (m) => m.toLowerCase()) : '')
