import { useMemo, useState } from 'react'
import type { EChartsOption } from 'echarts'
import type { Config, SeriesPoint } from '../api'
import { Chart, baseOption, css } from '../components/Chart'
import { useSeries } from '../components/usePeriodData'
import { endOfMonth, iso, monthName, num, shortMonth, today } from '../dates'

type Mode = 'anno' | 'mese'
type Metric = 'loadWh' | 'pvWh' | 'importWh' | 'exportWh' | 'pvNorm'
const METRICS: [Metric, string][] = [['loadWh', 'Consumo'], ['pvWh', 'Produzione FV'], ['pvNorm', 'Produzione normalizzata (kWh/kWp)'], ['importWh', 'Prelievo rete'], ['exportWh', 'Immissione']]

export default function Compare({ config }: { config: Config | null }) {
  const t = today()
  const [mode, setMode] = useState<Mode>('anno')
  const [metric, setMetric] = useState<Metric>('loadWh')
  const [yearA, setYearA] = useState(t.getFullYear())
  const [yearB, setYearB] = useState(t.getFullYear() - 1)
  const [monthA, setMonthA] = useState(iso(t).slice(0, 7))
  const [monthB, setMonthB] = useState(`${t.getFullYear() - 1}-${iso(t).slice(5, 7)}`)

  const rangeOf = (key: string | number) => {
    if (mode === 'anno') return { from: `${key}-01-01`, to: `${key}-12-31`, res: 'month' as const }
    const [y, m] = String(key).split('-').map(Number)
    return { from: `${key}-01`, to: iso(endOfMonth(new Date(y, m - 1, 1))), res: 'day' as const }
  }
  const ra = rangeOf(mode === 'anno' ? yearA : monthA), rb = rangeOf(mode === 'anno' ? yearB : monthB)
  const a = useSeries(ra.from, ra.to, ra.res), b = useSeries(rb.from, rb.to, rb.res)

  const kwp = config?.plantKwp ?? 1
  const value = (p: SeriesPoint) => metric === 'pvNorm' ? p.pvWh / 1000 / kwp : p[metric] / 1000
  const nameA = mode === 'anno' ? String(yearA) : monthName(new Date(monthA + '-01'))
  const nameB = mode === 'anno' ? String(yearB) : monthName(new Date(monthB + '-01'))
  const unit = metric === 'pvNorm' ? 'kWh/kWp' : 'kWh'

  const option = useMemo<EChartsOption>(() => {
    const base = baseOption()
    const slots = mode === 'anno' ? 12 : 31
    const cats = Array.from({ length: slots }, (_, i) => mode === 'anno' ? shortMonth(i) : String(i + 1))
    const idx = (p: SeriesPoint) => mode === 'anno' ? Number(p.label.slice(5, 7)) - 1 : Number(p.label.slice(8, 10)) - 1
    const toSlots = (pts: SeriesPoint[] | null) => {
      const arr: (number | null)[] = Array(slots).fill(null)
      for (const p of pts ?? []) arr[idx(p)] = +value(p).toFixed(2)
      return arr
    }
    const bar = (name: string, color: string, data: (number | null)[]) => ({
      name, type: 'bar' as const, data, barMaxWidth: 22, barGap: '10%', itemStyle: { color, borderRadius: [4, 4, 0, 0] },
    })
    return {
      ...base,
      tooltip: { ...(base.tooltip as object), axisPointer: { type: 'shadow' }, valueFormatter: v => v == null ? '—' : `${num(Number(v), 2)} ${unit}` },
      xAxis: { ...(base.xAxis as object), type: 'category', data: cats },
      yAxis: { ...(base.yAxis as object), type: 'value' },
      // Current period in accent color, reference period in neutral gray.
      series: [bar(nameA, css('--accent'), toSlots(a.data)), bar(nameB, css('--muted'), toSlots(b.data))],
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [a.data, b.data, metric, mode, kwp])

  const sum = (pts: SeriesPoint[] | null) => (pts ?? []).reduce((s, p) => s + value(p), 0)
  const sa = sum(a.data), sb = sum(b.data)
  const years = Array.from({ length: 8 }, (_, i) => t.getFullYear() - i)

  return (
    <>
      <h1>Confronto periodi</h1>
      <p className="subtitle">Sovrapponi due anni (mese per mese) o due mesi (giorno per giorno)</p>
      <div className="toolbar">
        <div className="seg">
          <button className={mode === 'anno' ? 'on' : ''} onClick={() => setMode('anno')}>Anno vs anno</button>
          <button className={mode === 'mese' ? 'on' : ''} onClick={() => setMode('mese')}>Mese vs mese</button>
        </div>
        {mode === 'anno' ? <>
          <select value={yearA} onChange={e => setYearA(+e.target.value)} aria-label="Primo anno">{years.map(y => <option key={y}>{y}</option>)}</select>
          <span>vs</span>
          <select value={yearB} onChange={e => setYearB(+e.target.value)} aria-label="Secondo anno">{years.map(y => <option key={y}>{y}</option>)}</select>
        </> : <>
          <input type="month" value={monthA} onChange={e => e.target.value && setMonthA(e.target.value)} aria-label="Primo mese" />
          <span>vs</span>
          <input type="month" value={monthB} onChange={e => e.target.value && setMonthB(e.target.value)} aria-label="Secondo mese" />
        </>}
        <select value={metric} onChange={e => setMetric(e.target.value as Metric)} aria-label="Grandezza">
          {METRICS.map(([k, l]) => <option key={k} value={k}>{l}</option>)}
        </select>
      </div>
      {(a.error || b.error) && <p className="error">{a.error || b.error}</p>}
      <div className="grid cols-3" style={{ marginBottom: 16 }}>
        <div className="card stat"><div className="label"><span className="dot" style={{ background: css('--accent') }} />{nameA}</div><div className="value">{num(sa, 1)}<small>{unit}</small></div></div>
        <div className="card stat"><div className="label"><span className="dot" style={{ background: css('--muted') }} />{nameB}</div><div className="value">{num(sb, 1)}<small>{unit}</small></div></div>
        <div className="card stat"><div className="label">Differenza</div>
          <div className="value">{sb > 0 ? `${sa >= sb ? '+' : ''}${num((sa - sb) / sb * 100, 1)}%` : '—'}</div>
          <div className="hint">{num(sa - sb, 1)} {unit}</div></div>
      </div>
      <div className="card"><h2>{METRICS.find(m => m[0] === metric)![1]} ({unit})</h2><Chart option={option} height={380} /></div>
    </>
  )
}
