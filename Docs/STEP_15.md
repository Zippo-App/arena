# Step 15 - Colpi alla testa, nemici più leggibili, modelli nuovi

## Colpi alla testa

- Un proiettile che colpisce la testa fa il 25% di danno in più. Valori in `RUL_Hits`: `headDamageBonusPercent` e `headHeightMeters` (1,45 m dai piedi).
- Conta il punto sotto il mirino, non la misura del proiettile.
- Non contano esplosioni, aree, onde e danni nel tempo.
- Decide chi ospita. Il messaggio `HitLanded` dice se il colpo è alla testa, quindi `RoomProtocol.Version` è 10.
- Chi colpisce vede "TESTA" sopra il numero, un segno arancione nel mirino e sente il suono dei colpi forti.

## Nemici

- Linea rossa attorno alla figura: shader `Arena/Toon Nemico`, colore e spessore in `FEL_Default`. Non si vede attraverso i muri.
- `EnemyOutlines` dà lo shader a copie dei materiali, solo sul PC di chi gioca.
- Barra della Fatica sopra la testa (`OverheadBars`): si riempie dal centro ed è rossa in Burnout. Sparisce quando il nemico è coperto, sottoterra o eliminato.

## HUD

La barra della Q non c'è più. La percentuale è dentro l'icona, il riempimento blu è lo stesso.

## Modelli

- Tre ossa in più per lato: rotazione dell'avambraccio, dita, pollice. Le aggiunge `Tools/Blender/scheletro.py`, le muove `mani.py`.
- Ogni personaggio ha il suo script: `terra.py`, `fuoco.py`, `aria.py`, `acqua.py`.
- Terra e Fuoco tengono l'elmo della prima versione, in `PRP_ElmoTerra_v001.blend` e `PRP_ElmoFuoco_v001.blend`.

## Prova prima di pubblicare la 0.9.4

Una release arriva subito a tutti i giocatori. La 0.9.4 contiene anche le prestazioni dello [Step 14](STEP_14.md).

1. Scarica `main`, apri il progetto in Unity e controlla che la Console non abbia errori rossi.
2. Lancia **Arena > Crea build Windows**.
3. Manda lo stesso zip agli altri giocatori. La 0.9.3 non può entrare nelle stanze della 0.9.4.
4. Uno ospita, l'altro entra con il codice, e si finisce un match.

Se la prova va bene, si pubblica proprio quello zip con il tag `v0.9.4`. Se serve una correzione, chi ha provato la prima 0.9.4 deve riscaricarla a mano: il gioco si aggiorna solo a un numero maggiore.

## Definition of Done

- [ ] Nessun errore rosso in Console, nessuno shader rosa
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] Mirando alla testa di un nemico il danno cresce di un quarto e compare "TESTA"
- [ ] Il contorno rosso è solo sui nemici, non sugli alleati
- [ ] La barra sopra un nemico sparisce quando passa dietro un muro
