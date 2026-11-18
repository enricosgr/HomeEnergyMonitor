import type { ReactNode } from 'react'

export function Stat({ label, value, unit, hint, color }: { label: string; value: ReactNode; unit?: string; hint?: ReactNode; color?: string }) {
  return (
    <div className="card stat">
      <div className="label">{color && <span className="dot" style={{ background: color }} />}{label}</div>
      <div className="value">{value}{unit && <small>{unit}</small>}</div>
      {hint && <div className="hint">{hint}</div>}
    </div>
  )
}
