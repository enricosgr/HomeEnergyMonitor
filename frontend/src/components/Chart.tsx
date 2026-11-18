import { useEffect, useRef } from 'react'
import * as echarts from 'echarts'

export const css = (name: string) => getComputedStyle(document.documentElement).getPropertyValue(name).trim()

/** Series colors follow the entity (never rank). */
export const seriesColor = {
  load: () => css('--s-load'), import: () => css('--s-import'), pv: () => css('--s-pv'), export: () => css('--s-export'),
}

/** Base options shared by all charts: recessive axes/grid, theme tokens, tooltip. */
export function baseOption(): echarts.EChartsOption {
  const text2 = css('--text-2'), grid = css('--grid')
  return {
    animation: false,
    textStyle: { color: text2, fontFamily: 'system-ui, sans-serif' },
    grid: { left: 8, right: 16, top: 40, bottom: 8, containLabel: true },
    legend: { top: 0, left: 0, icon: 'roundRect', itemWidth: 12, itemHeight: 12, textStyle: { color: css('--text') } },
    tooltip: {
      trigger: 'axis', backgroundColor: css('--surface'), borderColor: css('--border'),
      textStyle: { color: css('--text') }, axisPointer: { type: 'line', lineStyle: { color: css('--muted') } },
    },
    xAxis: { axisLine: { lineStyle: { color: grid } }, axisTick: { show: false }, axisLabel: { color: text2 } },
    yAxis: { splitLine: { lineStyle: { color: grid } }, axisLabel: { color: text2 } },
  }
}

export function Chart({ option, height }: { option: echarts.EChartsOption; height?: number }) {
  const ref = useRef<HTMLDivElement>(null)
  const inst = useRef<echarts.ECharts>()

  useEffect(() => {
    inst.current = echarts.init(ref.current!, undefined, { renderer: 'canvas' })
    const ro = new ResizeObserver(() => inst.current?.resize())
    ro.observe(ref.current!)
    return () => { ro.disconnect(); inst.current?.dispose() }
  }, [])

  useEffect(() => { inst.current?.setOption(option, true) }, [option])

  return <div ref={ref} className="chart" style={height ? { height } : undefined} />
}
