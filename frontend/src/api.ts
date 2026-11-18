export type LiveSnapshot = {
  timestampUtc: string; gridW: number; pvW: number; loadW: number; band: string; online: boolean; source: string
  todayImportWh: number; todayExportWh: number; todayPvWh: number; todayLoadWh: number; todaySelfConsumedWh: number
}
export type SeriesPoint = {
  start: string; label: string; avgGridW: number; avgPvW: number; avgLoadW: number; maxLoadW: number
  importWh: number; exportWh: number; pvWh: number; loadWh: number; selfConsumedWh: number
}
export type Summary = {
  from: string; to: string; importKwh: number; exportKwh: number; pvKwh: number; loadKwh: number; selfConsumedKwh: number
  selfConsumptionPct: number; autarkyPct: number; pvKwhPerKwp: number; costEur: number; revenueEur: number; netCostEur: number; maxLoadW: number
}
export type Config = { plantKwp: number; contractW: number; priceImportEurKwh: number; priceExportEurKwh: number; timeZone: string; source: string }
export type Res = 'minute' | 'hour' | 'day' | 'month'

export class UnauthorizedError extends Error {}
let onUnauthorized: () => void = () => {}
export const setUnauthorizedHandler = (fn: () => void) => { onUnauthorized = fn }

export async function api<T>(path: string, init: RequestInit = {}): Promise<T> {
  const res = await fetch(path, {
    ...init,
    credentials: 'same-origin',
    headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'hem', ...(init.headers ?? {}) },
  })
  if (res.status === 401) { onUnauthorized(); throw new UnauthorizedError() }
  if (!res.ok) {
    let msg = `Errore ${res.status}`
    try { const b = await res.json(); msg = b.errors?.join(' ') ?? b.error ?? msg } catch { /* empty */ }
    throw new Error(msg)
  }
  if (res.status === 204) return undefined as T
  return res.json()
}

export const getSeries = (from: string, to: string, res: Res) =>
  api<SeriesPoint[]>(`/api/series?from=${from}&to=${to}&res=${res}`)
export const getSummary = (from: string, to: string) => api<Summary>(`/api/summary?from=${from}&to=${to}`)
