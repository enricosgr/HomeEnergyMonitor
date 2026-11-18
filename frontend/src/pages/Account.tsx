import { useState, type FormEvent } from 'react'
import { api } from '../api'

export default function Account({ user, onLogout }: { user: string; onLogout: () => void }) {
  const [cur, setCur] = useState(''); const [next, setNext] = useState(''); const [rep, setRep] = useState('')
  const [msg, setMsg] = useState<{ ok: boolean; text: string } | null>(null)

  const submit = async (e: FormEvent) => {
    e.preventDefault()
    if (next !== rep) { setMsg({ ok: false, text: 'Le due password non coincidono.' }); return }
    try {
      await api('/api/auth/change-password', { method: 'POST', body: JSON.stringify({ currentPassword: cur, newPassword: next }) })
      setMsg({ ok: true, text: 'Password aggiornata. Le altre sessioni verranno disconnesse.' })
      setCur(''); setNext(''); setRep('')
    } catch (err) { setMsg({ ok: false, text: (err as Error).message }) }
  }

  return (
    <>
      <h1>Profilo</h1>
      <p className="subtitle">Connesso come <strong>{user}</strong></p>
      <div className="grid cols-2">
        <form className="card" onSubmit={submit}>
          <h2>Cambio password</h2>
          <div className="field"><label>Password attuale</label><input type="password" autoComplete="current-password" value={cur} onChange={e => setCur(e.target.value)} required /></div>
          <div className="field"><label>Nuova password (min. 12 caratteri)</label><input type="password" autoComplete="new-password" minLength={12} value={next} onChange={e => setNext(e.target.value)} required /></div>
          <div className="field"><label>Ripeti nuova password</label><input type="password" autoComplete="new-password" value={rep} onChange={e => setRep(e.target.value)} required /></div>
          {msg && <p className={msg.ok ? '' : 'error'} role="status">{msg.text}</p>}
          <button className="btn primary">Aggiorna password</button>
        </form>
        <div className="card">
          <h2>Sessione</h2>
          <p className="muted">Gli utenti si creano dal server con <code>user add</code>: non esiste registrazione pubblica.</p>
          <button className="btn" onClick={onLogout}>Esci</button>
        </div>
      </div>
    </>
  )
}
