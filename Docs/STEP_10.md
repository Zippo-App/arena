# Step 10: nuove abilità di Terra e Fuoco

Versione 0.9.2, su `main`.

## Cosa cambia

| Abilità | Come funziona ora |
|---|---|
| **Crepa** | Resta a terra per 2 secondi dove arriva il colpo. Chi ci sta sopra subisce il 10% di danni in più. Sulle pareti verticali non si crea |
| Terra, Shift | Si tuffa nel terreno per 5 m. Sotto terra i colpi non lo raggiungono |
| Terra, lancio della struttura | Non lascia più Crepe. La struttura che MD può scagliare si illumina leggermente mentre la miri. La vedi solo tu |
| Terra, Q Faglia Tettonica | Due pareti lunghe 10 m a 6 m dal mirino, una per lato. Dopo 1,5 secondi si schiantano |
| Terra, Eruzione | 1 Crepa invece di 2 |
| Terra, Frantuma-Rotta | 3 rocce in fila, 110 danni in tutto |
| **Bruciatura** | Fino a 3 accumuli da 8 danni al secondo. Ogni colpo ne aggiunge uno, ogni secondo se ne toglie uno |
| Fuoco, Shift | Più rapida. Lascia per 2 secondi una scia: chi la calpesta prende 1 Bruciatura |
| Fuoco, F Detonazione | Stesse regole, nuovo effetto da eruzione solare |
| Fuoco, Q Meteora | Sostituisce Pioggia Solare: salto, 1 secondo di carica, picchiata sul mirino, area di 5 m che brucia per 3 secondi |
| Fuoco, Combustione | 3 fiamme che per 2 secondi inseguono il nemico più vicino, 40 danni ciascuna |
| Fuoco, Muro di Fuoco | Due muri a X, ognuno largo 7 m. 1 Bruciatura al primo contatto |

## Roster

- Al posto delle 6 combo ci sono le 3 che si chiudono con E. Il video mostra tutta la sequenza e l'abilità che ne esce.
- I 18 video sono tutti nuovi, 9 per personaggio, nell'Arena Elementale.
- Sono ricostruiti fuori da Unity: tempi, posizioni e colpi vengono dal codice del gioco, modelli, animazioni ed effetti dai suoi file. Rispetto al gioco possono cambiare piccoli dettagli.

## Valori scelti da noi, facili da cambiare

| Valore | Ora | Dove |
|---|---|---|
| Raggio della Crepa | 2 m | `STS_Terra_Crepa`, Ground Radius Meters |
| Colpi che non raggiungono Terra sotto terra | sì | `ABL_Terra_Schivata`, Is Underground |
| Altezza e spessore delle pareti | 4 m e 1 m | `ABL_Terra_FagliaTettonica`, Closing Walls |
| Pausa tra le 3 rocce | 0,12 s | `ABL_Terra_FrantumaRotta`, Salvo |
| Raggio e durata della scia | 0,6 m e 2 s | `ABL_Fuoco_Schivata`, Trail |
| Altezza del salto e velocità della picchiata | 6 m e 32 m/s | `ABL_Fuoco_Meteora` |
| Quanto curvano le fiamme | 220 gradi al secondo | `ABL_Fuoco_Combustione`, Homing Degrees Per Second |

## Cose da sapere

- Host e ospiti devono usare entrambi questa versione: il protocollo della stanza è il 5 e il gioco rifiuta le versioni diverse.
- Se cambi l'aspetto o i tempi di un'abilità, il suo video in `Assets/StreamingAssets/Previews` va rifatto. Basta sostituire il file con lo stesso nome.

## Dove si trova

| Cosa | Dove |
|---|---|
| Crepe e scie | `GroundMarks`, `GroundContact` |
| Pareti della Faglia | `ClosingWalls` |
| Colpi in serie | `SalvoQueue` |
| Tuffo e picchiata | `FighterBody`, `AttackSystem` |
| Luce sulla struttura mirata | `StructureHighlight`, colore in `VFX_Effetti`, Colore dell'evidenziazione |
| Forme degli effetti | `Tools/Blender/effetti.py`, `VFX_Forme_v004.blend` |
| Suoni e icone | `Tools/Audio/suoni.py`, `Tools/UI/icone.py` |

## Verifiche già fatte fuori da Unity

- Il codice cambiato compila.
- 212 test superati su una versione ridotta delle funzioni di Unity, esclusi quelli dell'aggiornamento, che non è cambiato.
- Partita simulata tra host e ospite: ogni abilità usata da entrambi i lati, con gli stessi danni e senza scarti di posizione.
- Effetti guardati uno per uno in un'anteprima che copia lo shader del gioco.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: 226 test superati
- [ ] Nel **Roster** ogni abilità e ognuna delle 3 combo mostra il suo video
- [ ] Con Terra, mirando un proprio pilastro o muro, la struttura si illumina e si spegne quando sposti il mirino
- [ ] Ogni abilità provata nell'area di addestramento
- [ ] Una partita online tra due computer con questa versione
