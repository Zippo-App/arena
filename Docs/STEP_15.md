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

## Definition of Done

- [ ] Nessun errore rosso in Console, nessuno shader rosa
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] Mirando alla testa di un nemico il danno cresce di un quarto e compare "TESTA"
- [ ] Il contorno rosso è solo sui nemici, non sugli alleati
- [ ] La barra sopra un nemico sparisce quando passa dietro un muro
