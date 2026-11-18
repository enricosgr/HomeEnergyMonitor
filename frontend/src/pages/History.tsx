import { useState } from 'react'
import { useParams } from 'react-router-dom'
import type { Res } from '../api'
import { ConsumptionSources, EnergyTable, ProductionVsLoad } from '../components/EnergyCharts'
import { useSeries } from '../components/usePeriodData'
import { addDays, endOfMonth, iso, monthName, parse, shortMonth, startOfMonth, startOfWeek, today } from '../dates'

type Period = 'settimana' | 'mese' | 'anno'

function range(period: Period, anchor: Date): { from: Date; to: Date; res: Res; title: string } {
  if (period === 'settimana') {
    const from = startOfWeek(anchor), to = addDays(from, 6)
    return { from, to, res: 'day', title: `${from.toLocaleDateString('it-IT')} – ${to.toLocaleDateString('it-IT')}` }
  }
  if (period === 'mese') return { from: startOfMonth(anchor), to: endOfMonth(anchor), res: 'day', title: monthName(anchor) }
  return { from: new Date(anchor.getFullYear(), 0, 1), to: new Date(anchor.getFullYear(), 11, 31), res: 'month', title: String(anchor.getFullYear()) }
}

function shift(period: Period, d: Date, n: number) {
  if (period === 'settimana') return addDays(d, 7 * n)
  if (period === 'mese') return new Date(d.getFullYear(), d.getMonth() + n, 1)
  return new Date(d.getFullYear() + n, 0, 1)
}

const TITLES: Record<Period, string> = { settimana: 'Dati settimanali', mese: 'Dati mensili', anno: 'Dati annuali' }

export default function History() {
  const period = (useParams().period ?? 'mese') as Period
  return <HistoryView key={period} period={period} />
}

function HistoryView({ period }: { period: Period }) {
  const [anchor, setAnchor] = useState(today())
  const r = range(period, anchor)
  const { data, error } = useSeries(iso(r.from), iso(r.to), r.res)
  const points = data ?? []
  const labels = points.map(p => {
    if (r.res === 'month') return shortMonth(Number(p.label.slice(5, 7)) - 1)
    const d = parse(p.label)
    return period === 'settimana' ? d.toLocaleDateString('it-IT', { weekday: 'short', day: 'numeric' }) : String(d.getDate())
  })
  const isCurrent = shift(period, anchor, 1) > today()

  return (
    <>
      <h1>{TITLES[period]}</h1>
      <p className="subtitle">Produzione, consumo e scambio con la rete</p>
      <div className="toolbar">
        <button className="btn" onClick={() => setAnchor(shift(period, anchor, -1))} aria-label="Precedente">‹</button>
        <span className="period">{r.title}</span>
        <button className="btn" onClick={() => setAnchor(shift(period, anchor, 1))} disabled={isCurrent} aria-label="Successivo">›</button>
        <span className="spacer" />
        <a className="btn" href={`/api/export.csv?from=${iso(r.from)}&to=${iso(r.to)}&res=${r.res}`}>Esporta CSV</a>
      </div>
      {error && <p className="error">{error}</p>}
      {data && points.length === 0 && <p className="muted">Nessun dato nel periodo.</p>}
      {points.length > 0 && (
        <div className="stack">
          <div className="grid cols-2">
            <div className="card"><h2>Produzione e consumo (kWh)</h2><ProductionVsLoad points={points} labels={labels} /></div>
            <div className="card"><h2>Da dove arriva l'energia consumata (kWh)</h2><ConsumptionSources points={points} labels={labels} /></div>
          </div>
          <div className="card"><h2>Tabella</h2><EnergyTable points={points} labels={labels} /></div>
        </div>
      )}
    </>
  )
}
