# Step 4A: combattimento contro avversari simulati

## Contenuto

- **Regole** (`Arena.Combat`): Fatica, Burnout, 3 combo per personaggio, chiusura con E, Ultimate, con test automatici
- **Match** (`Arena.Gameplay`): movimento, camera sopra la spalla, proiettili, aree, scatti, avversari simulati
- **HUD**: vita, Fatica, Ultimate, combo in corso, mirino scelto nelle Impostazioni, vita degli altri giocatori
- **Menu Esc** e schermata di fine match

## Comandi

| Comando | Azione |
|---|---|
| WASD, mouse | Movimento, visuale |
| Barra spaziatrice | Salto, uguale per tutti i personaggi |
| Clic sinistro, clic destro | MS, MD. Tenendo premuto l'attacco si ripete |
| E, F, Q | Abilità, utilità, Ultimate |
| Shift | Schivata nella direzione di movimento |
| Esc | Menu con Impostazioni. Il match non si ferma |

Si cambiano in `Data/Gameplay/CTL_Default`. Altezza e gravità del salto sono in `RUL_Movement`.

## Regole attive

| Regola | Valore |
|---|---|
| Combo | Tre per personaggio: MS-MS-MS, MD-MD-MS, MD-MS-MS. Parte se il primo colpo va a segno, valida con 3 su 3 |
| Chiusura con E | Dopo ogni combo valida, entro 1 s, anche se nel frattempo riparte un MS o MD |
| Colpi di fila | Il terzo MS o MD a segno di fila recupera 15 Fatica, ogni altro 5, anche senza combo. Un colpo a vuoto o più di 1,5 s tra due attacchi fanno ripartire il conto |
| Recupero passivo | 2 Fatica al secondo dopo 2 s senza MD, E, F o danni subiti. MS e Shift non lo interrompono |
| Salto | Nessun costo in Fatica, permesso anche in Burnout |
| Combo a vuoto | Nessuna penalità: si pagano solo i colpi |
| Shift | 30 Fatica, 60 se ripetuto entro 5 s |
| Burnout | 3 s, solo MS, più lento, Fatica da 100 a 0 in modo graduale |
| Fine match | Vince l'ultima squadra in piedi, senza rinascita |

## Provvisorio

- Danni, tempi, velocità, raggi e carica della Ultimate non sono nella specifica: sono valori di partenza da bilanciare negli asset.
- Gli effetti di stato non agiscono ancora e **F di Terra** consuma Fatica senza effetto. **F di Fuoco** è uno scatto. Le abilità complete arrivano nello Step 5.
- La schivata sposta ma non rende invulnerabili.
- Modelli, proiettili e aree sono segnaposto. Mancano animazioni e suoni.

## Definition of Done

Dalla scena `Boot`, in Play: **Gioca > 1v1**, aggiungi un giocatore simulato, scegli e conferma il personaggio, **Pronto**.

- [ ] Dopo la conferma il bottone è verde con scritto **Cambia Personaggio** e permette di scegliere di nuovo
- [ ] La camera è dietro la spalla destra, WASD muove e il mouse gira la visuale
- [ ] La barra spaziatrice fa saltare
- [ ] Tenendo premuto MS o MD l'attacco si ripete
- [ ] MS e MD colpiscono dove punta il mirino e i muri li fermano
- [ ] Tre MS a segno mostrano "Colpi di fila: Fatica -15" e accendono E per un secondo
- [ ] Premendo E in quel momento parte la variante della combo
- [ ] Shift ripetuto porta al Burnout: movimento lento, solo MS, barra che scende in 3 secondi
- [ ] Esc apre il menu, libera il mouse e **Riprendi** torna al gioco
- [ ] Da Esc si aprono le **Impostazioni**: FOV, sensibilità e mirino cambiano subito e alla chiusura si torna al menu
- [ ] Alla fine compare Vittoria o Sconfitta e **Torna in lobby** funziona
- [ ] FOV, sensibilità, forma e colore del mirino scelti nelle Impostazioni si vedono nel match
- [ ] Un match 3v3 e uno Tutti contro tutti arrivano alla fine

In Editor:

- [ ] **Test Runner > EditMode > Run All**: 89 test superati
- [ ] **Arena > Valida dati**: 0 errori, 44 contenuti da completare

## Commit e push

Il codice è già su GitHub. Se Unity modifica dei file all'apertura:

```bash
git add Assets Packages ProjectSettings
git commit -m "Step 4A: file aggiornati da Unity"
git push
```
