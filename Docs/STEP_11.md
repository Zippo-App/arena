# Step 11: Aria

Terzo personaggio, 900 HP. Ha un aspetto tutto suo, con il cappello largo fatto di pale di ventilatore, ed effetti di vento.

## Abilità

| Tasto | Abilità | Danno | Come funziona |
|---|---|---|---|
| | **Corrente** | | Chi è **sollevato o in volo** è In Aria fino a terra, Aria compresa. Un nemico sollevato da un'abilità scende più lento del 40% |
| Shift | Schivata | | Da terra scatto di 6 m. In volo scatto di 4 m che resta alla stessa altezza e finisce con un salto potenziato (2,4 m) con capriola |
| MS | Attacco Base | 28 | Colpo d'aria veloce, 24 m |
| MD | Attacco Pesante | 60 | Cono lungo 12 m, spinge di 1 m. Muri e pilastri coprono |
| E | Turbolenza | 80 o 115 | Solleva. Chi è già In Aria viene schiantato a terra e subisce 115 |
| F | Deviatore | | Per 1,5 s i proiettili di MS e MD nemici tornano a chi li ha lanciati, e gli fanno danno |
| Q | Tornado | 40 ogni 0,5 s | Raggio 4 m, 4 secondi, insegue il nemico più vicino: 8 colpi, 320 danni se resta dentro |
| MS-MS-MS, E | Doppio Taglio | 35 × 3 | Ogni fendente rimbalza fino a 2 volte su un altro nemico entro 6 m |
| MD-MD-MS, E | Fionda Barometrica | 110 | Solleva di 5 m |
| MD-MS-MS, E | Occhio del Ciclone | 70 + 95 | Vortice di 3 m, alto 1 m. Attira chi colpisce e dopo 2 secondi esplode e solleva |

## Come abbiamo letto il kit

- **Sollevano** Turbolenza, Tornado, Fionda Barometrica e l'esplosione dell'Occhio del Ciclone. Anche un nemico che salta o cade è In Aria, quindi Turbolenza lo schianta: se il bersaglio è a terra si vede il getto centrale che sale, se è In Aria la parete di vento che gira e scende. Se nel raggio c'è almeno un nemico In Aria si vede quella che scende. La discesa lenta vale solo per chi è stato sollevato da un'abilità.
- **Danni del Tornado**: Faglia Tettonica fa 300, Meteora 340 se si resta nel fuoco. Con 8 colpi da 40 il Tornado arriva a 320, ma solo a chi non ne esce.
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

La durata del Tornado nell'asset è 4,1 s, perché l'ottavo colpo arriva a 4 secondi esatti.

## Vento, non acqua

Aria e [Acqua](STEP_12.md) non si devono confondere:

| | Aria | Acqua |
|---|---|---|
| Colori | Bianco, grigio, ocra | Azzurro, blu, turchese |
| Forma | Fili sottili che corrono, si strappano e lasciano buchi | Masse piene e continue |
| Cosa trascina | Polvere, foglie | Gocce, schiuma |
| Superficie | Opaca | Lucida, con riflessi |

I fili sono un materiale nuovo di `ArenaEffect.shader`. I test `Wind_IsNeverBlue` e `Wind_IsAlmostGrey` controllano che il colore di Aria resti quasi grigio e fuori dal blu.

Anche giallo, viola e verde sono riservati a elementi futuri: la tabella dei colori è in [STILE.md](STILE.md).

## Cosa è provvisorio

- Le animazioni sono ancora prese da Terra e Fuoco.

## Cose da sapere

- Host e ospiti devono usare entrambi questa versione: il protocollo della stanza, 7 in questo step, è ora l'8.
- `VFX_Aria.mat` è la polvere nell'aria dell'arena, non c'entra con il personaggio.

## Dove si trova

| Cosa | Dove |
|---|---|
| Chi è In Aria e discesa lenta | `HostMatch.TickAir`, campi **In volo** di `STS_Aria_InAria` |
| Bolla, inseguimento, rimbalzi | `AttackSystem` |
| Cono e altezza delle aree | `GroundShape` |
| Schianto, attrazione, doppio salto | `FighterBody` |
| Aspetto | `Tools/Blender/aria.py`, `CHR_Aria_v001.blend` |
| Forme degli effetti | `Tools/Blender/effetti.py`, `VFX_FormeAria_v004.blend` |
| Scia dello scatto | `GroundMarks`, campo **Follows Dash** della scia |
| Fili che seguono il moto | `EffectParticles`, campo **Follows Motion** |
| Suoni e icone | `Tools/Audio/suoni.py`, `Tools/UI/icone.py` |

## Verifiche già fatte fuori da Unity

- Il codice di gioco compila su una versione ridotta delle funzioni di Unity. `EffectParticles` è cambiato (nuova opzione `followsMotion`) ma non è compreso, come l'interfaccia e l'editor: va controllato alla prima apertura in Unity.
- Tutti i test superati, compresi quello dei video del Roster e i nuovi sul colore del vento.
- Partita simulata tra host e ospite: ogni abilità di Aria usata da entrambi i lati contro Terra e Fuoco, con gli stessi danni e senza scarti di posizione.
- Le nove abilità guardate in movimento in un visualizzatore esterno, con l'arena, il modello, i prefab e una copia dello shader del gioco. I video del Roster vengono da lì. In Unity non sono ancora state viste.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: tutto verde
- [ ] Ogni abilità di Aria provata nell'area di addestramento
- [ ] Una partita online tra due computer con questa versione
