import { useEffect, useState } from 'react'
import { getSummary, type Config, type Summary } from '../api'
import { Stat } from '../components/Stat'
import { seriesColor } from '../components/Chart'
import { addDays, iso, num, startOfMonth, today } from '../dates'

const PRESETS: [string, () => [Date, Date]][] = [
  ['Questo mese', () => [startOfMonth(today()), today()]],
  ['Ultimi 30 giorni', () => [addDays(today(), -29), today()]],
  ['Quest\'anno', () => [new Date(today().getFullYear(), 0, 1), today()]],
  ['Ultimi 12 mesi', () => [addDays(today(), -364), today()]],
  ['Anno scorso', () => [new Date(today().getFullYear() - 1, 0, 1), new Date(today().getFullYear() - 1, 11, 31)]],
]

const eur = (v: number) => v.toLocaleString('it-IT', { style: 'currency', currency: 'EUR' })

function Split({ title, parts }: { title: string; parts: { label: string; value: number; color: string }[] }) {
  const total = parts.reduce((s, p) => s + p.value, 0) || 1
  return (
    <div className="card">
      <h2>{title}</h2>
      <div style={{ display: 'flex', gap: 2, height: 22, borderRadius: 6, overflow: 'hidden' }} role="img" aria-label={parts.map(p => `${p.label} ${num(p.value / total * 100)}%`).join(', ')}>
        {parts.map(p => <div key={p.label} style={{ width: `${p.value / total * 100}%`, background: p.color }} />)}
      </div>
      <div style={{ display: 'flex', flexWrap: 'wrap', gap: 16, marginTop: 10, fontSize: 14 }}>
        {parts.map(p => <span key={p.label}><span className="dot" style={{ background: p.color, marginRight: 6 }} />{p.label}: <strong>{num(p.value, 1)} kWh</strong> ({num(p.value / total * 100)}%)</span>)}
      </div>
    </div>
  )
}

export default function Balance({ config }: { config: Config | null }) {
  const [[from, to], setRange] = useState<[string, string]>(() => { const [a, b] = PRESETS[2][1](); return [iso(a), iso(b)] })
  const [s, setS] = useState<Summary | null>(null)
  const [error, setError] = useState('')

  useEffect(() => { setError(''); getSummary(from, to).then(setS).catch(e => setError(e.message)) }, [from, to])

  return (
    <>
      <h1>Bilancio energetico</h1>
      <p className="subtitle">Autoconsumo, autosufficienza e costi stimati{config && ` (prelievo ${eur(config.priceImportEurKwh)}/kWh, immissione ${eur(config.priceExportEurKwh)}/kWh)`}</p>
      <div className="toolbar">
        {PRESETS.map(([label, fn]) => <button key={label} className="btn" onClick={() => { const [a, b] = fn(); setRange([iso(a), iso(b)]) }}>{label}</button>)}
        <span className="spacer" />
        <input type="date" value={from} max={to} onChange={e => e.target.value && setRange([e.target.value, to])} aria-label="Da" />
        <input type="date" value={to} min={from} onChange={e => e.target.value && setRange([from, e.target.value])} aria-label="A" />
      </div>
      {error && <p className="error">{error}</p>}
      {s && <div className="stack">
        <div className="grid cols-4">
          <Stat label="Consumo totale" color={seriesColor.load()} value={num(s.loadKwh, 1)} unit="kWh" hint={`Picco ${num(s.maxLoadW)} W`} />
          <Stat label="Produzione FV" color={seriesColor.pv()} value={num(s.pvKwh, 1)} unit="kWh" hint={`${num(s.pvKwhPerKwp, 0)} kWh/kWp`} />
          <Stat label="Autoconsumo" value={num(s.selfConsumptionPct, 1)} unit="%" hint="quota della produzione usata in casa" />
          <Stat label="Autosufficienza" value={num(s.autarkyPct, 1)} unit="%" hint="quota del consumo coperta dal FV" />
        </div>
        <div className="grid cols-2">
          <Split title="Destinazione della produzione FV" parts={[
            { label: 'Autoconsumata', value: s.selfConsumedKwh, color: seriesColor.pv() },
            { label: 'Immessa in rete', value: s.exportKwh, color: seriesColor.export() }]} />
          <Split title="Provenienza dell'energia consumata" parts={[
            { label: 'Fotovoltaico', value: s.selfConsumedKwh, color: seriesColor.pv() },
            { label: 'Rete', value: s.importKwh, color: seriesColor.import() }]} />
        </div>
        <div className="grid cols-3">
          <Stat label="Costo prelievi" value={eur(s.costEur)} hint={`${num(s.importKwh, 1)} kWh prelevati`} />
          <Stat label="Ricavo immissioni" value={eur(s.revenueEur)} hint={`${num(s.exportKwh, 1)} kWh immessi`} />
          <Stat label="Costo netto stimato" value={eur(s.netCostEur)} hint={`Risparmio da autoconsumo ≈ ${eur(s.selfConsumedKwh * (config?.priceImportEurKwh ?? 0))}`} />
        </div>
      </div>}
    </>
  )
}
