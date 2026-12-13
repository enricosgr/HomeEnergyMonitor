# Home Energy Monitor

Sito web per monitorare in tempo reale e nel lungo periodo i consumi elettrici di casa
(rete, fotovoltaico, consumi), pensato per girare su un **Raspberry Pi** in casa ed essere
raggiungibile da ovunque in HTTPS.

- **Backend**: C# / ASP.NET Core (.NET 10), EF Core, SignalR per il tempo reale
- **Frontend**: React + TypeScript + Vite, grafici ECharts, responsive (telefono e PC), tema chiaro/scuro
- **Database**: PostgreSQL in produzione, SQLite per lo sviluppo
- **Accesso remoto**: Cloudflare Tunnel (nessuna porta aperta sul router)

## Funzioni

| Pagina | Contenuto |
|---|---|
| Tempo reale | Flussi Rete ↔ Casa ↔ FV animati, gauge, fascia F1/F2/F3, totali di oggi, aggiornamento ogni secondo |
| Grafico giornaliero | Curva di potenza al minuto di consumo e produzione, navigazione per giorno |
| Settimanale / Mensile / Annuale | Produzione vs consumo, provenienza dell'energia (autoconsumo / rete), tabella, export CSV |
| Confronto periodi | Anno vs anno o mese vs mese, anche produzione normalizzata kWh/kWp |
| Bilancio | Autoconsumo %, autosufficienza %, costi e ricavi stimati |
| Profilo | Cambio password |

## Sicurezza

- Password con hashing ASP.NET Core Identity (PBKDF2-HMAC-SHA512, 100k iterazioni, salt per utente), minimo 12 caratteri
- Blocco account per 15 minuti dopo 5 tentativi errati + rate limit sul login per IP
- Cookie di sessione `HttpOnly`, `Secure`, `SameSite=Strict`; header anti-CSRF obbligatorio sulle richieste di modifica
- Header di sicurezza (CSP, X-Frame-Options, HSTS, ...)
- Nessuna registrazione pubblica: gli utenti si creano da riga di comando
- Il cambio password invalida le altre sessioni

## Da dove arrivano i dati

Il collector legge i dati circa ogni secondo da una sorgente configurabile (`Energy:Source`):

| Sorgente | Hardware | Note |
|---|---|---|
| `simulator` | nessuno | Dati realistici finti, genera anche lo storico. Per provare il sito |
| `modbus` | contatore Modbus (es. il **DME310** già nel quadro) + adattatore USB-RS485 (~15 €) oppure gateway Modbus TCP | Indirizzi dei registri configurabili in `Energy:Modbus` (vanno presi dal manuale del contatore) |
| `shelly` | **Shelly Pro EM** con pinze amperometriche (rete + FV) | API locale, nessun cloud |

Si aggiunge una nuova sorgente implementando `IMeterSource` (`src/EnergyMonitor.Api/Sources`).

> **Come capire come MyMonitor riceve i dati oggi:** dal browser (F12 → Rete) si vede solo come la pagina
> legge dal server di MyMonitor, non come il contatore invia i dati al server. Per quello bisogna cercare nel quadro
> un datalogger/gateway collegato al DME310 (spesso via RS485) e annotarne marca e modello, o guardare nella lista dei dispositivi del router.
> Se il gateway espone Modbus TCP, si può leggere con `Energy:Source=modbus`, `Mode=tcp`, senza toccare MyMonitor.

## Sviluppo

Requisiti: .NET 10 SDK, Node 22. Su Windows segui la sezione [Avvio su Windows](#avvio-su-windows).

```bash
cd frontend && npm install && npm run build && cd ..
cd src/EnergyMonitor.Api
dotnet run -- user add renzo          # crea l'utente (chiede la password)
dotnet run --urls http://127.0.0.1:5080
```

Apri http://127.0.0.1:5080. Per lavorare sul frontend con hot reload: `cd frontend && npm run dev`
(fa da proxy verso il backend sulla porta 5080).

Test: `dotnet test`

### Avvio su Windows

Guida passo passo per provare il sito sul PC Windows con il simulatore (nessun hardware necessario).
I comandi sono per **PowerShell** (va bene sia Windows PowerShell 5.1 sia PowerShell 7).

**1. Installa i requisiti** (una volta sola). Con winget:

```powershell
winget install Microsoft.DotNet.SDK.10
winget install OpenJS.NodeJS.22
winget install Git.Git
```

In alternativa scarica gli installer da [dot.net](https://dotnet.microsoft.com/download/dotnet/10.0) e
[nodejs.org](https://nodejs.org/) (versione 22). Poi **chiudi e riapri PowerShell** e controlla:

```powershell
dotnet --version   # 10.x
node --version     # v22.x
```

> Se `npm` risponde *"l'esecuzione di script è disabilitata nel sistema"*, abilita gli script firmati
> solo per il tuo utente: `Set-ExecutionPolicy -Scope CurrentUser RemoteSigned`
> (oppure usa `npm.cmd` al posto di `npm`).

**2. Scarica il progetto e compila il frontend:**

```powershell
git clone https://github.com/enricosgr/HomeEnergyMonitor.git
cd HomeEnergyMonitor\frontend
npm install
npm run build          # genera src\EnergyMonitor.Api\wwwroot
cd ..\src\EnergyMonitor.Api
```

**3. Crea l'utente demo.** Non ci sono utenti predefiniti né password scritte nel codice: l'utente si crea
da riga di comando. Il comando chiede la password a schermo **senza mostrarla** (minimo 12 caratteri):

```powershell
dotnet run -- user add demo
```

Non passare la password come argomento e non metterla in `$env:HEM_PASSWORD` dal prompt:
resterebbe in chiaro nella cronologia di PowerShell. Se la dimentichi: `dotnet run -- user passwd demo`;
se l'account si blocca dopo 5 tentativi errati: `dotnet run -- user unlock demo`.

**4. Avvia il backend:**

```powershell
dotnet run --urls http://127.0.0.1:5080
```

Apri http://127.0.0.1:5080 e accedi con `demo` e la password scelta. In sviluppo l'app usa SQLite
(`src\EnergyMonitor.Api\energy.db`) e la sorgente `simulator`: al primo avvio genera circa 400 giorni
di storico finto, quindi può impiegare qualche decina di secondi prima di rispondere.
Per fermarla: `Ctrl+C`. Per ripartire da zero: ferma l'app e cancella `energy.db` (poi ricrea l'utente).

**Frontend con hot reload (opzionale).** Lascia il backend acceso e in un secondo PowerShell:

```powershell
cd HomeEnergyMonitor\frontend
npm run dev
```

Apri l'indirizzo mostrato da Vite (di solito http://localhost:5173): le chiamate `/api` e `/hubs`
vengono girate al backend sulla porta 5080.

**Test** (dalla cartella principale del repository): `dotnet test`

## Installazione sul Raspberry Pi

Serve un Raspberry Pi 4/5 con sistema a 64 bit e Docker.

```bash
git clone https://github.com/enricosgr/HomeEnergyMonitor.git && cd HomeEnergyMonitor
cp .env.example .env && nano .env          # password DB, sorgente dati, kWp, tariffe
docker compose up -d --build
docker compose exec app dotnet EnergyMonitor.Api.dll user add renzo
```

Gestione utenti: `user add|passwd|unlock|delete <nome>`, `user list`.

### Accesso da fuori casa (Cloudflare Tunnel)

1. Con un dominio su Cloudflare, vai in *Zero Trust → Networks → Tunnels* e crea un tunnel.
2. Aggiungi un *public hostname* (es. `energia.tuodominio.it`) che punta a `http://app:8080`.
3. Copia il token in `CLOUDFLARE_TUNNEL_TOKEN` nel file `.env` e avvia: `docker compose --profile tunnel up -d`.

In alternativa puoi usare Tailscale (accesso solo dai tuoi dispositivi).

### Backup

`deploy/backup.sh` fa il dump del database (da mettere in cron, conserva 30 giorni).

## Dati e aggregazione

Le letture al secondo vanno solo al tempo reale. Nel database si salvano aggregati
al minuto (conservati 90 giorni, `Energy:MinuteRetentionDays`), all'ora e al giorno (per sempre).
I giorni usano la mezzanotte locale (`Energy:TimeZone`, default `Europe/Rome`).
Convenzione: potenza di rete positiva = prelievo, negativa = immissione; consumo = rete + FV.
