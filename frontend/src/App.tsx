import { useCallback, useEffect, useState } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation } from 'react-router-dom'
import { api, setUnauthorizedHandler, type Config } from './api'
import Login from './pages/Login'
import Live from './pages/Live'
import Daily from './pages/Daily'
import History from './pages/History'
import Compare from './pages/Compare'
import Balance from './pages/Balance'
import Account from './pages/Account'

export const Logo = () => (
  <svg viewBox="0 0 32 32" aria-hidden><rect width="32" height="32" rx="8" fill="#1e293b" /><path d="M18 4 8 18h7l-2 10 11-15h-7z" fill="#fbbf24" /></svg>
)

const NAV: { head: string; links: [string, string][] }[] = [
  { head: 'Monitoraggio', links: [['/', 'Tempo reale'], ['/giornaliero', 'Grafico giornaliero']] },
  { head: 'Storico', links: [['/storico/settimana', 'Settimanale'], ['/storico/mese', 'Mensile'], ['/storico/anno', 'Annuale'], ['/confronto', 'Confronto periodi']] },
  { head: 'Bilancio', links: [['/bilancio', 'Bilancio energetico']] },
  { head: 'Account', links: [['/account', 'Profilo e password']] },
]

export default function App() {
  const [user, setUser] = useState<string | null | undefined>(undefined)
  const [config, setConfig] = useState<Config | null>(null)
  const [menuOpen, setMenuOpen] = useState(false)
  const location = useLocation()

  const refresh = useCallback(() => {
    api<{ username: string }>('/api/auth/me').then(r => setUser(r.username)).catch(() => setUser(null))
  }, [])

  useEffect(() => { setUnauthorizedHandler(() => setUser(null)); refresh() }, [refresh])
  useEffect(() => { if (user) api<Config>('/api/config').then(setConfig).catch(() => {}) }, [user])
  useEffect(() => setMenuOpen(false), [location.pathname])

  if (user === undefined) return null
  if (user === null) return <Login onLogin={setUser} />

  const logout = async () => { await api('/api/auth/logout', { method: 'POST' }).catch(() => {}); setUser(null) }

  return (
    <div className="layout">
      <header className="topbar">
        <button aria-label="Menu" onClick={() => setMenuOpen(o => !o)}>☰</button>
        <strong>Energia di Casa</strong>
      </header>
      <aside className={`sidebar${menuOpen ? ' open' : ''}`}>
        <div className="brand"><Logo />Energia di Casa</div>
        <nav className="nav">
          {NAV.map(s => (
            <div key={s.head}>
              <div className="nav-head">{s.head}</div>
              {s.links.map(([to, label]) => <NavLink key={to} to={to} end>{label}</NavLink>)}
            </div>
          ))}
        </nav>
        <div className="user">Utente: <strong>{user}</strong><br /><a href="#" onClick={e => { e.preventDefault(); logout() }}>Esci</a></div>
      </aside>
      <main className="main">
        <Routes>
          <Route path="/" element={<Live config={config} />} />
          <Route path="/giornaliero" element={<Daily />} />
          <Route path="/storico/:period" element={<History />} />
          <Route path="/confronto" element={<Compare config={config} />} />
          <Route path="/bilancio" element={<Balance config={config} />} />
          <Route path="/account" element={<Account user={user} onLogout={logout} />} />
          <Route path="*" element={<Navigate to="/" />} />
        </Routes>
      </main>
    </div>
  )
}
