# Step 16 - Amici, launcher, statistiche del PC e ritocchi ai menu

Esce con la versione 1.0.0, insieme allo [Step 17](STEP_17.md).

## Amici

- Pulsante **Amici** nella Home e **Invita amici** nella lobby.
- Ogni giocatore sceglie un nome. Il servizio aggiunge `#` e un numero: per aggiungere un amico serve il nome completo, per esempio `Zippo#12345`.
- L'invito compare all'amico in alto, su qualsiasi schermata di menu. Durante una partita o l'addestramento aspetta la fine.
- **Entra** porta nella stanza senza scrivere il codice.
- Il codice stanza funziona come prima, anche quando la lista amici non è raggiungibile.

| Limite | Valore |
|---|---|
| Amici | 50 |
| Richieste in attesa | 10 |
| Inviti | solo ad amici con il gioco aperto |

Non c'è un account con password: nome e lista restano legati a questo PC. Cambiando PC si riparte da zero.

La lista usa Unity Friends (`com.unity.services.friends`), con lo stesso accesso anonimo di Relay. Prima della prova va controllato che Friends sia attivo per il progetto, da [dashboard.unity3d.com/friends](https://dashboard.unity3d.com/friends).

`RoomProtocol.Version` è 11, perché il nome scelto passa in rete: la 0.9.4 non può entrare nelle stanze della 1.0.0.

## Launcher

Sostituisce l'aggiornamento dello [Step 9](STEP_09.md). `Arena2.0.exe` ora è un programma piccolo che aggiorna il gioco e poi lo apre, quindi il gioco non si riavvia più.

```
Arena2.0.exe          launcher: è il file da aprire
Gioco/                il gioco, con versione.txt
Arena2.0_Data/        solo un file di testo, serve al passaggio dalla 0.9.4
```

- Scarica solo i file cambiati, leggendoli dentro lo zip della release.
- I video del Roster sono file separati in `Assets/StreamingAssets/Previews`. Prima stavano in un unico file da 80 MB, da riscaricare per intero.
- **Gioca senza aggiornare** apre subito la versione che c'è già.
- Se manca internet, la linea cade o un file è rovinato, resta la versione di prima. Se il PC si spegne durante la sostituzione, al riavvio tornano i file di prima.
- Il passaggio dalla 0.9.4 avviene con il vecchio sistema: scarica tutto e si riapre un'ultima volta.
- Il launcher non è firmato: Windows può mostrare un avviso alla prima apertura.

Il codice è in `Launcher/`, fuori da `Assets`. **Arena > Crea build Windows** lo compila con il compilatore già presente in Windows.

## Pubblicare un aggiornamento

1. Alza il numero in **Project Settings > Player > Version**.
2. Lancia **Arena > Crea build Windows**.
3. In https://github.com/Zippo-App/arena/releases/new crea il tag con lo stesso numero, per esempio `v1.0.0`.
4. Allega lo zip creato in `Builds`, senza cambiargli nome.
5. Lascia attivo **Set as the latest release** e pubblica.

Una release arriva subito a tutti i giocatori: va provata prima.

## Statistiche del PC

**Impostazioni > Visualizza Statistiche PC**, spenta all'inizio. Mostra in alto a destra, in due righe e su ogni schermata, fps, millisecondi, temperatura della CPU e della GPU.

- La temperatura della CPU viene da Windows. Molti PC fissi non la comunicano: in quel caso compare "n.d.".
- **Fotogrammi al secondo** ora vale anche quando la sincronizzazione con il monitor viene ignorata, come nell'Editor o con certe impostazioni della scheda video: dopo un secondo il limite lo tiene il gioco.
- Alla fine di ogni partita la voce scrive un riepilogo in `Player.log`, nella riga che inizia con `[Arena] Statistiche della partita`. Serve a scegliere che cosa ottimizzare.

## Ritocchi a menu, Roster e addestramento

- **Amici:** al centro della parte destra, come Gioca. Si chiude anche cliccando fuori.
- **Lobby:** la mappa si chiama Città Abbandonata, il tasto **Aggiungi BOT**. **Casuale** è il primo personaggio: `LobbyRoom` lo estrae quando comincia il caricamento, quindi prima non lo conosce nessuno.
- **Impostazioni:** l'elenco scorre senza mostrare la barra.
- **Roster:** in testa `tasto | nome | costo`, sotto la descrizione con danni, distanze e tempi. **Effetto** mostra lo stato del personaggio con il suo video. **Prova in Addestramento** porta nell'area con quel personaggio.
- **Addestramento:** una sola finestra al centro e un manichino che spara. Le voci sono nello [Step 6](STEP_06.md).
- **Shift:** il riempimento grigio si svuota nei 5 secondi in cui la Schivata costa il doppio.
- **In Aria** ora funziona anche nell'area di addestramento. Prima gli stati di chi è in volo valevano solo nelle partite.
- **Video:** nuovi i 9 di Acqua e i 4 degli effetti.

### Effetti

| Effetto | Ora |
|---|---|
| Crepa | +10% di danni subiti, nessun rallentamento |
| Bruciatura | Fino a 3 accumuli da 8 danni al secondo. Se ne toglie uno al secondo |
| In Aria | Chi viene sollevato scende più lento del 50% |
| Bagnato | Fino a 3 accumuli, ognuno rallenta del 4%. Se ne toglie uno al secondo |

Attorno al personaggio c'è una fiamma o una goccia per ogni accumulo. Cascata fa 110 danni, applica 2 Bagnato e non li consuma più.

Le descrizioni stanno negli asset e riportano i numeri a mano: cambiando un valore va cambiato anche il testo. Il test `EveryDescription_TellsDamageAndRange` segnala danni e gittate rimasti indietro.

## Verifiche già fatte fuori da Unity

- 223 test su 237 superati su una versione ridotta delle funzioni di Unity. I 14 rimasti richiedono parti di Unity che lì mancano.
- Launcher provato su Linux con Mono: aggiornamento, linea caduta, file rovinato, spegnimento a metà, passaggio dalla 0.9.4.
- Letti e controllati 12 file dalla vera release 0.9.4 su GitHub.

Non provati: apertura in Unity, launcher su Windows vero, amici con il servizio vero, lettura delle temperature.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] I video del Roster si vedono, nell'Editor e nella build
- [ ] Amici, lobby, Roster, menu di addestramento e riempimento di Shift come descritti sopra
- [ ] Bruciatura e Bagnato mostrano una fiamma o una goccia per accumulo, e ne perdono una al secondo
- [ ] Le statistiche compaiono su ogni schermata e spariscono spegnendo la voce
- [ ] **Arena > Crea build Windows** crea lo zip con `Arena2.0.exe` e la cartella `Gioco`
- [ ] Aprendo `Arena2.0.exe` parte il gioco
- [ ] Due PC diventano amici, uno invita l'altro e la partita comincia
- [ ] Si entra in una stanza anche con il codice
- [ ] Una copia della 0.9.4 passa alla 1.0.0
