# Step 3: Roster e Impostazioni

## Contenuto

- **Roster:** immagine a tutta altezza (1/4), abilità base e poi le 3 combo che si chiudono con E (1/4), video anteprima (2/4), selettore dei personaggi in basso al centro. Costi e regole mostrati sono letti dagli asset
- **Impostazioni:** Schermo, Risoluzione, Sensibilità visuale, FOV, Mirino e Colore mirino con anteprima, Audio
- **Chiudi senza salvare** riporta ai valori dell'ultimo salvataggio
- Salvataggio in `settings.json` con numero di versione

## Cosa ha effetto adesso

| Voce | Effetto |
|---|---|
| Schermo, Risoluzione | Subito, ma **solo nella build**: l'Editor le ignora |
| Volume generale | Collegato, si sentirà quando il gioco avrà suoni |
| Mirino, Colore mirino | Anteprima. Compare in partita dallo Step 4 |
| Sensibilità, FOV | Salvati. Agiscono con la camera di gioco dello Step 4 |
| Musica, Effetti | Salvati. Agiscono quando il gioco avrà suoni |

Ritratti, video e descrizioni delle abilità arrivano nello Step 5: per ora ci sono i segnaposto.

## Definition of Done

Dalla scena `Boot`, in Play:

- [ ] **Roster** mostra Terra con le tre colonne e il selettore in basso
- [ ] Cliccando Fuoco cambiano immagine, abilità e varianti di E
- [ ] Cliccando un'abilità o una combo cambiano titolo e regole a destra
- [ ] **Impostazioni** mostra tutte le voci e nell'anteprima cambiano forma e colore del mirino
- [ ] Cambia il FOV, premi **Salva e chiudi**, ferma e riavvia Play: il valore è rimasto
- [ ] Cambia di nuovo il FOV e premi **Chiudi senza salvare**: riaprendo le Impostazioni trovi il valore di prima
- [ ] **Ripristina predefinite** riporta FOV 75 e Borderless

In Editor:

- [ ] **Test Runner > EditMode > Run All**: 57 test superati
- [ ] **Arena > Valida dati**: 0 errori, 43 contenuti da completare

Nella build desktop:

- [ ] **Schermo** e **Risoluzione** cambiano davvero la finestra e restano dopo il riavvio

## Commit e push

Il codice è già su GitHub. Se Unity modifica dei file all'apertura:

```bash
git add Assets Packages ProjectSettings
git commit -m "Step 3: file aggiornati da Unity"
git push
```

Il file dei salvataggi è in `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Arena 2.0\settings.json`.
