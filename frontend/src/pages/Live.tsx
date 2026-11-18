import { useEffect, useMemo, useRef, useState } from 'react'
import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr'
import type { EChartsOption } from 'echarts'
import { api, type Config, type LiveSnapshot } from '../api'
import { Chart, baseOption, css, seriesColor } from '../components/Chart'
import { Stat } from '../components/Stat'
import { kwh, num, watt } from '../dates'

const HISTORY_SECONDS = 600

export default function Live({ config }: { config: Config | null }) {
  const [snap, setSnap] = useState<LiveSnapshot | null>(null)
  const [conn, setConn] = useState<'on' | 'off' | 'connecting'>('connecting')
  const buf = useRef<LiveSnapshot[]>([])
  const [tick, setTick] = useState(0)

  useEffect(() => {
    api<LiveSnapshot | undefined>('/api/live').then(s => s && setSnap(s)).catch(() => {})
    const hub = new HubConnectionBuilder().withUrl('/hubs/live').withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning).build()
    hub.on('reading', (s: LiveSnapshot) => {
      setSnap(s)
      buf.current.push(s)
      if (buf.current.length > HISTORY_SECONDS) buf.current.shift()
      setTick(t => t + 1)
    })
    hub.onreconnecting(() => setConn('connecting'))
    hub.onreconnected(() => setConn('on'))
    hub.onclose(() => setConn('off'))
    hub.start().then(() => setConn('on')).catch(() => setConn('off'))
    return () => { if (hub.state !== HubConnectionState.Disconnected) hub.stop() }
  }, [])

  const contract = config?.contractW ?? 4500
  const pvMax = (config?.plantKwp ?? 3) * 1000

  const recent = useMemo<EChartsOption>(() => {
    const b = baseOption()
    const pts = buf.current
    const line = (name: string, color: string, get: (s: LiveSnapshot) => number) => ({
      name, type: 'line' as const, showSymbol: false, lineStyle: { width: 2, color }, itemStyle: { color },
      data: pts.map(s => [s.timestampUtc, Math.round(get(s))]),
    })
    return {
      ...b,
      xAxis: { ...(b.xAxis as object), type: 'time' },
      yAxis: { ...(b.yAxis as object), type: 'value' },
      tooltip: { ...(b.tooltip as object), valueFormatter: v => `${num(Number(v))} W` },
      series: [line('Consumo', seriesColor.load(), s => s.loadW), line('Produzione FV', seriesColor.pv(), s => s.pvW)],
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [tick])

  const updated = snap ? new Date(snap.timestampUtc).toLocaleTimeString('it-IT') : '—'
  const online = conn === 'on' && snap?.online

  return (
    <>
      <div className="toolbar">
        <div><h1>Tempo reale</h1><p className="subtitle" style={{ margin: 0 }}>Aggiornato alle {updated}</p></div>
        <span className="spacer" />
        {snap && <span className="badge" title="Fascia oraria ARERA">Fascia {snap.band}</span>}
        <span className={`badge ${online ? 'ok' : 'off'}`}>{online ? 'In linea' : conn === 'connecting' ? 'Connessione…' : 'Non in linea'}</span>
      </div>

      <div className="grid cols-2" style={{ marginBottom: 16 }}>
        <div className="card"><h2>Flussi di energia</h2>{snap ? <Flow s={snap} /> : <p className="muted">In attesa dei dati…</p>}</div>
        <div className="card">
          <h2>Potenze istantanee</h2>
          {snap && <Gauges s={snap} contract={contract} pvMax={pvMax} />}
        </div>
      </div>

      <div className="grid cols-4" style={{ marginBottom: 16 }}>
        <Stat label="Consumo oggi" color={seriesColor.load()} value={snap ? kwh(snap.todayLoadWh, 2) : '—'} unit="kWh" />
        <Stat label="Produzione oggi" color={seriesColor.pv()} value={snap ? kwh(snap.todayPvWh, 2) : '—'} unit="kWh" />
        <Stat label="Prelievo rete oggi" color={seriesColor.import()} value={snap ? kwh(snap.todayImportWh, 2) : '—'} unit="kWh" />
        <Stat label="Immissione oggi" color={seriesColor.export()} value={snap ? kwh(snap.todayExportWh, 2) : '—'} unit="kWh"
          hint={snap && snap.todayLoadWh > 0 ? `Autosufficienza ${num(snap.todaySelfConsumedWh / snap.todayLoadWh * 100)}%` : undefined} />
      </div>

      <div className="card"><h2>Potenza negli ultimi 10 minuti (W)</h2><Chart option={recent} height={280} /></div>
    </>
  )
}

function Gauges({ s, contract, pvMax }: { s: LiveSnapshot; contract: number; pvMax: number }) {
  return (
    <div className="gauges">
      <Gauge name={s.gridW >= 0 ? 'Rete (prelievo)' : 'Rete (immissione)'} value={s.gridW} min={-pvMax} max={contract}
        color={s.gridW >= 0 ? seriesColor.import() : seriesColor.export()} />
      <Gauge name="Fotovoltaico" value={s.pvW} min={0} max={pvMax} color={seriesColor.pv()} />
      <Gauge name="Consumi" value={s.loadW} min={0} max={contract * 1.1} color={s.loadW > contract ? css('--bad') : seriesColor.load()} />
    </div>
  )
}

function Gauge({ name, value, min, max, color }: { name: string; value: number; min: number; max: number; color: string }) {
  const option = useMemo<EChartsOption>(() => {
    const text = css('--text'), text2 = css('--text-2'), track = css('--surface-2')
    const bipolar = min < 0
    const v = Math.max(min, Math.min(max, value))
    return {
      animationDurationUpdate: 600,
      series: [{
        type: 'gauge', center: ['50%', '55%'], radius: '88%', min, max, startAngle: 210, endAngle: -30, splitNumber: 1,
        progress: { show: !bipolar, width: 10, roundCap: true, itemStyle: { color } },
        axisLine: { roundCap: true, lineStyle: { width: 10, color: [[1, track]] } },
        pointer: { show: bipolar, width: 4, length: '55%', itemStyle: { color } },
        anchor: { show: bipolar, size: 8, itemStyle: { color } },
        axisTick: { show: false }, splitLine: { show: false },
        axisLabel: { distance: -32, color: text2, fontSize: 10, formatter: (x: number) => `${num(x / 1000, 1)} kW` },
        title: { offsetCenter: [0, '82%'], color: text2, fontSize: 12 },
        detail: { offsetCenter: [0, '28%'], color: text, fontSize: 17, fontWeight: 650, formatter: () => watt(value) },
        data: [{ value: Math.round(v), name }],
      }],
    }
  }, [name, value, min, max, color])
  return <Chart option={option} height={170} />
}

function Flow({ s }: { s: LiveSnapshot }) {
  // Nodes: grid (left), house (center), PV (top). Animated dashes show direction.
  const importing = s.gridW > 5, exporting = s.gridW < -5, producing = s.pvW > 5
  return (
    <svg className="flow" viewBox="0 0 520 250" role="img" aria-label={`Rete ${watt(s.gridW)}, fotovoltaico ${watt(s.pvW)}, consumo ${watt(s.loadW)}`}>
      <path className="line" d="M95 170 H225" />
      <path className="line" d="M260 85 V135" />
      <path className="line" d="M295 170 H425" />
      {importing && <path className="anim" stroke="var(--s-import)" d="M95 170 H225" />}
      {exporting && <path className="anim" stroke="var(--s-export)" d="M225 170 H95" />}
      {producing && <path className="anim" stroke="var(--s-pv)" d="M260 85 V135" />}
      {s.loadW > 5 && <path className="anim" stroke="var(--s-load)" d="M295 170 H425" />}

      <circle className="node" cx="60" cy="170" r="36" />
      <text x="60" y="166">🔌</text><text className="lbl" x="60" y="186">Rete</text>
      <text className="big" x="160" y="158">{watt(Math.abs(s.gridW))}</text>
      <text className="lbl" x="160" y="196">{importing ? 'prelievo' : exporting ? 'immissione' : '—'}</text>

      <circle className="node" cx="260" cy="50" r="36" />
      <text x="260" y="46">☀️</text><text className="lbl" x="260" y="66">Fotovoltaico</text>
      <text className="big" x="330" y="115">{watt(s.pvW)}</text>

      <circle className="node" cx="260" cy="170" r="36" />
      <text x="260" y="166">🏠</text><text className="lbl" x="260" y="186">Casa</text>

      <circle className="node" cx="460" cy="170" r="36" />
      <text x="460" y="166">⚡</text><text className="lbl" x="460" y="186">Consumi</text>
      <text className="big" x="360" y="158">{watt(s.loadW)}</text>
      <text className="lbl" x="260" y="236">Autoconsumo istantaneo {watt(Math.min(s.pvW, s.loadW))}</text>
    </svg>
  )
}
