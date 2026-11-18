import { useEffect, useState } from 'react'
import { getSeries, type Res, type SeriesPoint } from '../api'

export function useSeries(from: string, to: string, res: Res) {
  const [data, setData] = useState<SeriesPoint[] | null>(null)
  const [error, setError] = useState('')
  useEffect(() => {
    let cancelled = false
    setData(null); setError('')
    getSeries(from, to, res).then(d => { if (!cancelled) setData(d) }).catch(e => { if (!cancelled) setError(e.message) })
    return () => { cancelled = true }
  }, [from, to, res])
  return { data, error }
}
