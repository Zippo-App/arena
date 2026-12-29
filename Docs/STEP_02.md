# Step 2: menu, lobby, blind pick e caricamento

## Contenuto

- **Home:** arena 3D a tutto schermo e colonna sinistra larga 1/3 con i quattro pulsanti. Tre personaggi diversi, scelti a caso a ogni ritorno: in Antiche Rovine uno sta seduto sul gradino della pedana, uno in guardia, uno cammina sul posto sulla pedana. Posizioni e movimenti si cambiano nella camera della scena `Boot`
- **Gioca:** finestra a destra con le modalità lette da `CAT_Game`. Si chiude cliccando in qualsiasi altro punto
- **Unisciti a Lobby:** campo per il codice di una lobby esistente
- **Lobby:** arena, inviti, blind pick modificabile fino al Pronto, Pronto
- **Loading Match:** ritratti, nomi e barra per ogni giocatore; il match parte quando tutti sono al 100%
- **Spawn:** posizioni opposte a 28 m, 0 Fatica, 0% Ult
- `ARN_Elementale`: arena provvisoria in forme semplici, metà Terra e metà Fuoco

## Cosa è provvisorio

- Gli altri giocatori sono **simulati**. Il gioco online arriva con lo [Step 4B](STEP_04B.md).
- Personaggi e ritratti sono segnaposto fino allo Step 5.
- Durante il match non ci si muove: controlli e camera di gioco arrivano nello Step 4.
- Addestramento arriva con lo [Step 6](STEP_06.md).

## Definition of Done

Apri `Assets/_Arena/Scenes/Boot.unity` e premi **Play**:

- [ ] La Home mostra l'arena che ruota e la colonna a sinistra
- [ ] **Gioca** apre la finestra con 1v1, 2v2, 3v3, Tutti contro tutti e Unisciti a Lobby
- [ ] La finestra si chiude cliccando sull'arena o sulla colonna, non cliccando al suo interno
- [ ] In lobby, degli altri si legge "Personaggio scelto" ma non quale
- [ ] Dopo **Conferma personaggio** la scelta non si può più cambiare
- [ ] Con tutti pronti parte il caricamento, con i personaggi rivelati e una barra ciascuno
- [ ] Il match inizia solo quando tutte le barre sono al 100%, con Fatica 0 e Ult 0%
- [ ] **Termina match** riporta in lobby con la scelta di nuovo libera

In Editor:

- [ ] **Test Runner > EditMode > Run All**: 46 test superati
- [ ] **Arena > Valida dati**: 0 errori, 43 contenuti da completare

Build desktop:

- [ ] **File > Build Profiles > Windows > Build**, in una cartella `Builds` dentro il progetto (Git la ignora). L'eseguibile si apre sulla Home

## Commit e push

Il codice è già su GitHub. Se Unity modifica dei file all'apertura:

```bash
git add Assets Packages ProjectSettings
git commit -m "Step 2: file aggiornati da Unity"
git push
```

## Valori scelti

| Valore | Scelta | Dove |
|---|---|---|
| Durata minima della schermata di caricamento | 3 secondi, per leggere i personaggi rivelati | `MOD_*`, `loadingRevealSeconds` |
| Avvio nelle modalità a squadre | Solo con squadre complete | `MOD_*`, `minPlayers` |
| Personaggi uguali | Permessi, perché nessuno vede le scelte altrui | regola di `LobbyRoom` |
