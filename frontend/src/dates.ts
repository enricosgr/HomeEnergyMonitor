const pad = (n: number) => String(n).padStart(2, '0')
export const iso = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
export const parse = (s: string) => { const [y, m, d] = s.split('-').map(Number); return new Date(y, m - 1, d) }
export const addDays = (d: Date, n: number) => new Date(d.getFullYear(), d.getMonth(), d.getDate() + n)
export const startOfWeek = (d: Date) => addDays(d, -((d.getDay() + 6) % 7))
export const startOfMonth = (d: Date) => new Date(d.getFullYear(), d.getMonth(), 1)
export const endOfMonth = (d: Date) => new Date(d.getFullYear(), d.getMonth() + 1, 0)
export const today = () => { const n = new Date(); return new Date(n.getFullYear(), n.getMonth(), n.getDate()) }

const fmtDay = new Intl.DateTimeFormat('it-IT', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' })
const fmtMonth = new Intl.DateTimeFormat('it-IT', { month: 'long', year: 'numeric' })
export const longDay = (d: Date) => fmtDay.format(d)
export const monthName = (d: Date) => fmtMonth.format(d)
export const shortMonth = (m: number) => new Intl.DateTimeFormat('it-IT', { month: 'short' }).format(new Date(2000, m, 1))

export const kwh = (wh: number, digits = 1) => (wh / 1000).toLocaleString('it-IT', { maximumFractionDigits: digits, minimumFractionDigits: digits })
export const num = (v: number, digits = 0) => v.toLocaleString('it-IT', { maximumFractionDigits: digits, minimumFractionDigits: digits })
export const watt = (w: number) => Math.abs(w) >= 1000 ? `${num(w / 1000, 2)} kW` : `${num(w)} W`
