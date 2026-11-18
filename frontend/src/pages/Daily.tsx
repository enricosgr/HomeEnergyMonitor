import { useMemo, useState } from 'react'
import type { EChartsOption } from 'echarts'
import { Chart, baseOption, css, seriesColor } from '../components/Chart'
import { Stat } from '../components/Stat'
import { useSeries } from '../components/usePeriodData'
import { addDays, iso, kwh, longDay, num, parse, today } from '../dates'

export default function Daily() {
  const [day, setDay] = useState(iso(today()))
  const d = parse(day)
  // Minute data is kept for 90 days; older days fall back to hourly resolution.
  const res = (today().getTime() - d.getTime()) / 864e5 > 85 ? 'hour' : 'minute'
  const { data, error } = useSeries(day, day, res)

  const option = useMemo<EChartsOption>(() => {
    const b = baseOption()
    const pts = data ?? []
    const line = (name: string, color: string, vals: number[]) => ({
      name, type: 'line' as const, showSymbol: false, smooth: false, step: res === 'hour' ? 'end' as const : undefined,
      lineStyle: { width: 2, color }, itemStyle: { color }, areaStyle: { color, opacity: 0.12 },
      data: pts.map((p, i) => [p.start, Math.round(vals[i])]),
    })
    const start = parse(day), end = addDays(start, 1)
    return {
      ...b,
      tooltip: { ...(b.tooltip as object), valueFormatter: v => `${num(Number(v))} W` },
      xAxis: { ...(b.xAxis as object), type: 'time', min: start.getTime(), max: end.getTime(), axisLabel: { color: css('--text-2'), formatter: '{HH}:{mm}' } },
      yAxis: { ...(b.yAxis as object), type: 'value' },
      series: [
        line('Consumo', seriesColor.load(), pts.map(p => p.avgLoadW)),
        line('Produzione FV', seriesColor.pv(), pts.map(p => p.avgPvW)),
      ],
    }
  }, [data, day, res])

  const t = (data ?? []).reduce((a, p) => ({ l: a.l + p.loadWh, v: a.v + p.pvWh, i: a.i + p.importWh, e: a.e + p.exportWh, s: a.s + p.selfConsumedWh, m: Math.max(a.m, p.maxLoadW) }), { l: 0, v: 0, i: 0, e: 0, s: 0, m: 0 })
  const isToday = day === iso(today())

  return (
    <>
      <h1>Grafico giornaliero</h1>
      <p className="subtitle">Potenza media al minuto di consumo e produzione</p>
      <div className="toolbar">
        <button className="btn" onClick={() => setDay(iso(addDays(d, -1)))} aria-label="Giorno precedente">‹</button>
        <span className="period">{longDay(d)}</span>
        <button className="btn" onClick={() => setDay(iso(addDays(d, 1)))} disabled={isToday} aria-label="Giorno successivo">›</button>
        <input type="date" value={day} max={iso(today())} onChange={e => e.target.value && setDay(e.target.value)} />
        {!isToday && <button className="btn" onClick={() => setDay(iso(today()))}>Oggi</button>}
        <span className="spacer" />
        <a className="btn" href={`/api/export.csv?from=${day}&to=${day}&res=${res}`}>Esporta CSV</a>
      </div>
      {error && <p className="error">{error}</p>}
      <div className="grid cols-4" style={{ marginBottom: 16 }}>
        <Stat label="Consumo" color={seriesColor.load()} value={kwh(t.l, 2)} unit="kWh" hint={`Picco ${num(t.m)} W`} />
        <Stat label="Produzione" color={seriesColor.pv()} value={kwh(t.v, 2)} unit="kWh" />
        <Stat label="Prelievo rete" color={seriesColor.import()} value={kwh(t.i, 2)} unit="kWh" />
        <Stat label="Immissione" color={seriesColor.export()} value={kwh(t.e, 2)} unit="kWh" hint={t.l > 0 ? `Autosufficienza ${num(t.s / t.l * 100)}%` : undefined} />
      </div>
      <div className="card">
        <h2>Potenza media (W)</h2>
        {data && data.length === 0 ? <p className="muted">Nessun dato per questo giorno.</p> : <Chart option={option} height={380} />}
      </div>
    </>
  )
}
