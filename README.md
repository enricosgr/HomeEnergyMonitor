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

I parametri di collegamento (IP, porta, registri) vanno in `meter.env`, che Docker passa al container:
`cp meter.env.example meter.env`. Il file di esempio è già compilato per il contatore di casa.

### Collegare il Lovato DME D310 (Modbus via Ethernet)

Nel quadro c'è un **Lovato DME D310 T2** con il modulo **EXM10 13** (interfaccia Ethernet), quindi non serve
nessun adattatore: il Raspberry legge il contatore dalla rete di casa. Canali: **L1 = scambio**, **L2 = fotovoltaico**,
L3 = interrato (per ora non usato).

1. **Trova l'IP del contatore**: dal menu del DME D310 (impostazioni comunicazione, parametro P07.06) oppure
   nella lista dei dispositivi del router. Annota anche la porta (P07.08, di fabbrica 1001) e il protocollo (P07.05).
2. **Configura**: in `.env` metti `ENERGY_SOURCE=modbus` e copia `meter.env.example` in `meter.env`.
   È già impostato per il contatore di casa (IP 192.168.1.250, porta 1001, protocollo Modbus RTU →
   `Energy__Modbus__Mode=rtuovertcp`); se cambi IP o protocollo aggiorna quei valori.
3. **Cancella lo storico simulato** (gli utenti restano):
   `docker compose exec app dotnet EnergyMonitor.Api.dll data clear`
4. **Riavvia**: `docker compose up -d`. Nei log (`docker compose logs -f app`) non devono comparire errori Modbus.
5. **Controlla il segno**: di notte (FV a zero) la potenza di rete nel sito deve essere positiva (prelievo).
   Se è negativa, metti `Energy__Modbus__GridPower__Sign=-1` in `meter.env`.

Se MyMonitor sta già leggendo il contatore, conviene verificare che l'EXM10 13 accetti una seconda connessione;
in caso contrario le letture falliscono a intermittenza e lo si vede nei log.

> **Come capire come MyMonitor riceve i dati oggi:** dal browser (F12 → Rete) si vede solo come la pagina
> legge dal server di MyMonitor, non come il contatore invia i dati al server. Per quello bisogna cercare nel quadro
> un datalogger/gateway collegato al DME310 (spesso via RS485) e annotarne marca e modello, o guardare nella lista dei dispositivi del router.
> Se il gateway espone Modbus TCP, si può leggere con `Energy:Source=modbus`, `Mode=tcp`, senza toccare MyMonitor.

## Sviluppo

Requisiti: .NET 10 SDK, Node 22.

```bash
cd frontend && npm install && npm run build && cd ..
cd src/EnergyMonitor.Api
dotnet run -- user add renzo          # crea l'utente (chiede la password)
dotnet run --urls http://127.0.0.1:5080
```

Apri http://127.0.0.1:5080. Per lavorare sul frontend con hot reload: `cd frontend && npm run dev`
(fa da proxy verso il backend sulla porta 5080).

Test: `dotnet test`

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
