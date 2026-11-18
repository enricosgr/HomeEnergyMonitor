import { useMemo } from 'react'
import type { EChartsOption } from 'echarts'
import type { SeriesPoint } from '../api'
import { Chart, baseOption, css, seriesColor } from './Chart'
import { kwh, num } from '../dates'

const bar = (name: string, color: string, data: number[], stack?: string, top = true) => ({
  name, type: 'bar' as const, stack, data, barMaxWidth: 28, barGap: '10%',
  itemStyle: { color, borderRadius: top ? [4, 4, 0, 0] : 0, borderColor: 'transparent' },
  emphasis: { focus: 'series' as const },
})

const kwhAxis = (b: EChartsOption) => ({ ...(b.yAxis as object), type: 'value' as const, axisLabel: { ...(b.yAxis as { axisLabel: object }).axisLabel, formatter: (v: number) => num(v) } })

/** Production vs consumption, grouped bars. */
export function ProductionVsLoad({ points, labels }: { points: SeriesPoint[]; labels: string[] }) {
  const option = useMemo<EChartsOption>(() => {
    const b = baseOption()
    return {
      ...b,
      tooltip: { ...(b.tooltip as object), axisPointer: { type: 'shadow' }, valueFormatter: v => `${num(Number(v), 2)} kWh` },
      xAxis: { ...(b.xAxis as object), type: 'category', data: labels },
      yAxis: kwhAxis(b),
      series: [
        bar('Consumo', seriesColor.load(), points.map(p => +(p.loadWh / 1000).toFixed(2))),
        bar('Produzione FV', seriesColor.pv(), points.map(p => +(p.pvWh / 1000).toFixed(2))),
      ],
    }
  }, [points, labels])
  return <Chart option={option} />
}

/** Where consumed energy comes from: self-consumed PV + grid import (stacked). */
export function ConsumptionSources({ points, labels }: { points: SeriesPoint[]; labels: string[] }) {
  const option = useMemo<EChartsOption>(() => {
    const b = baseOption()
    return {
      ...b,
      tooltip: { ...(b.tooltip as object), axisPointer: { type: 'shadow' }, valueFormatter: v => `${num(Number(v), 2)} kWh` },
      xAxis: { ...(b.xAxis as object), type: 'category', data: labels },
      yAxis: kwhAxis(b),
      series: [
        { ...bar('Autoconsumo FV', seriesColor.pv(), points.map(p => +(p.selfConsumedWh / 1000).toFixed(2)), 's', false), itemStyle: { color: seriesColor.pv(), borderColor: css('--surface'), borderWidth: 1 } },
        bar('Prelievo dalla rete', seriesColor.import(), points.map(p => +(p.importWh / 1000).toFixed(2)), 's'),
      ],
    }
  }, [points, labels])
  return <Chart option={option} />
}

export function EnergyTable({ points, labels }: { points: SeriesPoint[]; labels: string[] }) {
  const tot = points.reduce((a, p) => ({ l: a.l + p.loadWh, v: a.v + p.pvWh, i: a.i + p.importWh, e: a.e + p.exportWh, s: a.s + p.selfConsumedWh }), { l: 0, v: 0, i: 0, e: 0, s: 0 })
  return (
    <div className="table-wrap">
      <table>
        <thead><tr><th>Periodo</th><th>Consumo kWh</th><th>Produzione kWh</th><th>Prelievo kWh</th><th>Immissione kWh</th><th>Autoconsumo kWh</th><th>Picco W</th></tr></thead>
        <tbody>
          {points.map((p, i) => (
            <tr key={p.start}><td>{labels[i]}</td><td>{kwh(p.loadWh, 2)}</td><td>{kwh(p.pvWh, 2)}</td><td>{kwh(p.importWh, 2)}</td><td>{kwh(p.exportWh, 2)}</td><td>{kwh(p.selfConsumedWh, 2)}</td><td>{num(p.maxLoadW)}</td></tr>
          ))}
        </tbody>
        <tfoot><tr><th>Totale</th><th>{kwh(tot.l, 2)}</th><th>{kwh(tot.v, 2)}</th><th>{kwh(tot.i, 2)}</th><th>{kwh(tot.e, 2)}</th><th>{kwh(tot.s, 2)}</th><th></th></tr></tfoot>
      </table>
    </div>
  )
}
