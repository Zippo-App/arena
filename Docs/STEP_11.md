# Step 11: Aria

Terzo personaggio, 900 HP. Le meccaniche sono complete. L'aspetto è **provvisorio**, in attesa della nuova direzione artistica.

## Abilità

| Tasto | Abilità | Danno | Come funziona |
|---|---|---|---|
| | **Corrente** | | Chi è sollevato o in volo è In Aria, Aria compresa. Vale anche per un salto normale. I nemici In Aria scendono più lenti del 20% |
| Shift | Schivata | | Scatto di 6 m che resta alla stessa altezza. Se parte In Aria, alla fine c'è un secondo salto con capriola |
| MS | Attacco Base | 28 | Colpo d'aria veloce, 24 m |
| MD | Attacco Pesante | 60 | Cono lungo 12 m, spinge di 1 m. Muri e pilastri coprono |
| E | Turbolenza | 80 o 115 | Solleva. Chi è già In Aria viene schiantato a terra e subisce 115 |
| F | Deviatore | | Per 1,5 s i proiettili di MS e MD nemici tornano a chi li ha lanciati, e gli fanno danno |
| Q | Tornado | 55 ogni 0,5 s | Raggio 4 m, 2 secondi, insegue il nemico più vicino: 4 colpi, 220 danni se resta dentro |
| MS-MS-MS, E | Doppio Taglio | 35 × 3 | Ogni fendente rimbalza fino a 2 volte su un altro nemico entro 6 m |
| MD-MD-MS, E | Fionda Barometrica | 110 | Lancia in alto di 5 m |
| MD-MS-MS, E | Occhio del Ciclone | 70 + 95 | Vortice di 3 m, alto 1 m. Attira chi colpisce e dopo 2 secondi esplode e solleva |

## Come abbiamo letto il kit

- **Proiettili semplici** sono quelli di MS e MD. Le abilità speciali e le strutture scagliate da Terra attraversano la bolla.
- L'Occhio del Ciclone attira solo chi era dentro quando è comparso. L'esplosione colpisce chiunque sia nel raggio.
- Nell'1v1 Doppio Taglio non ha su chi rimbalzare: ogni fendente colpisce una volta.

## Valori scelti da noi, facili da cambiare

| Valore | Ora | Dove |
|---|---|---|
| Velocità di corsa | 6 m/s, come Fuoco | `CHR_Aria` |
| Gittata e velocità del colpo base | 24 m, 60 m/s | `ABL_Aria_AttaccoBase` |
| Lunghezza e apertura del cono | 12 m, 40 gradi | `ABL_Aria_AttaccoPesante` |
| Turbolenza: raggio, ritardo, altezza | 2,5 m, 0,35 s, 2,5 m | `ABL_Aria_Turbolenza` |
| Raggio della bolla | 1,5 m | `ABL_Aria_Deviatore` |
| Tornado: velocità, gittata, altezza | 5 m/s, 20 m, 1,5 m | `ABL_Aria_Tornado` |
| Distanza dei rimbalzi | 6 m | `ABL_Aria_DoppioTaglio` |
| Altezza della Fionda | 5 m | `ABL_Aria_FiondaBarometrica` |
| Forza con cui il vortice attira | 5 m/s | `ABL_Aria_OcchioDelCiclone` |

La durata del Tornado nell'asset è 2,1 s, perché il quarto colpo arriva a 2 secondi esatti.

## Cosa è provvisorio

- Il corpo è quello di Fuoco con altri colori. Anche il ritratto è quello di Fuoco ricolorato.
- Le animazioni sono prese da Terra e Fuoco.
- **Mancano i 9 video del Roster.** Al loro posto compare il messaggio di video mancante, e il test `EveryMoveOfTheRoster_HasItsOwnVideo` fallisce finché non ci sono. Conviene farli con l'aspetto definitivo.

Effetti, icone e suoni sono nuovi e fatti per Aria.

## Cose da sapere

- Host e ospiti devono usare entrambi questa versione: il protocollo della stanza è il 6.
- `VFX_Aria.mat` è la polvere nell'aria dell'arena, non c'entra con il personaggio.

## Dove si trova

| Cosa | Dove |
|---|---|
| Chi è In Aria e discesa lenta | `MatchRunner.TickAir`, `FighterBody.IsAirborne`, campi **In volo** di `STS_Aria_InAria` |
| Bolla, inseguimento, rimbalzi | `AttackSystem` |
| Cono e altezza delle aree | `GroundShape` |
| Schianto, attrazione, doppio salto | `FighterBody` |
| Forme degli effetti | `Tools/Blender/effetti.py`, `VFX_FormeAria_v001.blend` |
| Suoni e icone | `Tools/Audio/suoni.py`, `Tools/UI/icone.py` |

## Verifiche già fatte fuori da Unity

- Il codice di gioco compila su una versione ridotta delle funzioni di Unity. `EffectParticles`, l'interfaccia e l'editor non sono compresi e non sono cambiati.
- 247 test superati su 248. Quello che fallisce è quello dei video.
- Partita simulata tra host e ospite: ogni abilità di Aria usata da entrambi i lati contro Terra e Fuoco, con gli stessi danni e senza scarti di posizione.
- Forme degli effetti guardate in Blender. Nel gioco, in movimento e con lo shader vero, non sono ancora state viste.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori, avvisi solo per i video di Aria
- [ ] **Test Runner > EditMode > Run All**: fallisce solo `EveryMoveOfTheRoster_HasItsOwnVideo`
- [ ] Ogni abilità di Aria provata nell'area di addestramento
- [ ] Una partita online tra due computer con questa versione
