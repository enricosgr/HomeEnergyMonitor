import { useState, type FormEvent } from 'react'
import { Logo } from '../App'

export default function Login({ onLogin }: { onLogin: (u: string) => void }) {
  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [remember, setRemember] = useState(true)
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    setBusy(true); setError('')
    try {
      const res = await fetch('/api/auth/login', {
        method: 'POST', credentials: 'same-origin',
        headers: { 'Content-Type': 'application/json', 'X-Requested-With': 'hem' },
        body: JSON.stringify({ username, password, rememberMe: remember }),
      })
      if (res.ok) { onLogin((await res.json()).username); return }
      if (res.status === 429) setError('Troppi tentativi. Riprova tra qualche minuto.')
      else {
        const b = await res.json().catch(() => ({}))
        setError(b.error === 'locked' ? 'Account bloccato temporaneamente per troppi tentativi falliti (15 min).' : 'Nome utente o password non validi.')
      }
    } catch { setError('Server non raggiungibile.') }
    finally { setBusy(false); setPassword('') }
  }

  return (
    <div className="login-wrap">
      <form className="login" onSubmit={submit}>
        <h1><span style={{ width: 32, display: 'inline-flex' }}><Logo /></span>Energia di Casa</h1>
        <div className="field">
          <label htmlFor="u">Nome utente</label>
          <input id="u" autoComplete="username" value={username} onChange={e => setUsername(e.target.value)} required autoFocus />
        </div>
        <div className="field">
          <label htmlFor="p">Password</label>
          <input id="p" type="password" autoComplete="current-password" value={password} onChange={e => setPassword(e.target.value)} required />
        </div>
        <label className="check"><input type="checkbox" checked={remember} onChange={e => setRemember(e.target.checked)} />Ricordami su questo dispositivo</label>
        {error && <p className="error" role="alert">{error}</p>}
        <button className="btn primary" disabled={busy}>{busy ? 'Accesso…' : 'Accedi'}</button>
      </form>
    </div>
  )
}
