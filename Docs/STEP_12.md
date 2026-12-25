# Step 12: Acqua

Quarto personaggio, 900 HP. È un palombaro: casco tondo mezzo pieno d'acqua, cresta che si rompe come un'onda, bombole sulla schiena e tubi fino alle mani.

## Abilità

| Tasto | Abilità | Danno | Come funziona |
|---|---|---|---|
| | **Bagnato** | | Fino a 3 accumuli, 6 secondi. Da soli non fanno nulla: servono a Cascata |
| Shift | Schivata | | Scatto di 5,5 m. La scia d'acqua resta 3 secondi e applica 1 Bagnato a chi la attraversa |
| MS | Attacco Base | 30 | Getto veloce, 26 m |
| MD | Frusta d'Acqua | 65 | Una sola frustata larga 45 gradi e lunga 9,5 m, applica 1 Bagnato. Muri e pilastri coprono |
| E | Cascata | 70 + 35 per Bagnato | La colonna cade dopo 0,5 s, raggio 2,5 m. Consuma tutti i Bagnato, poi ne applica 1. Con 3 accumuli fa 175 |
| F | Mulinello d'Acqua | | Per 5 secondi recuperi il 5% di tutto il danno che infliggi, compresi danni nel tempo e combo |
| Q | Tsunami | 250 | Onda larga 10 m che avanza di 24 m, trascina in avanti fino a 8 m e applica 1 Bagnato |
| MS-MS-MS, E | Legame Idrico | 35 ogni 0,5 s, 105 in tutto | Se il getto colpisce, un raggio d'acqua ti lega al nemico per 1,5 secondi |
| MD-MD-MS, E | Risacca | 110 | Onda larga 3 m che avanza di 10 m e torna, portando il nemico davanti a te. Applica 1 Bagnato |
| MD-MS-MS, E | Bolla Implosiva | 125 | Chiude il nemico in una bolla e lo stordisce per 0,5 secondi, poi implode |

## Come abbiamo letto il kit

- **Stordito**: non ci si muove, non si salta e non si agisce. Il gesto in corso si interrompe; se era una ultimate, la carica è persa.
- **Le onde** corrono sul terreno e colpiscono ogni nemico una volta. Dove trovano un muro o un pilastro si fermano, il resto dell'onda prosegue. Risacca è alta 1,2 m e si può saltare, Tsunami è alta 3 m.
- **Risacca** fa danno la prima volta che tocca il nemico e trascina solo al ritorno. Il nemico si ferma davanti a te.
- **Legame Idrico** non si spezza con la distanza o con i muri: finisce prima solo se uno dei due viene eliminato.
- **Mulinello** cura il 5% come scritto, ed è poco: una combo da 300 danni rende 15 HP.

## Valori scelti da noi, facili da cambiare

| Valore | Ora | Dove |
|---|---|---|
| Velocità di corsa | 6 m/s | `CHR_Acqua` |
| Bagnato: accumuli e durata | 3, 6 s | `STS_Acqua_Bagnato` |
| Scia: durata e raggio | 3 s, 0,9 m | `ABL_Acqua_Schivata` |
| Frusta: lunghezza e apertura | 9,5 m, 45 gradi | `ABL_Acqua_FrustaDAcqua` |
| Cascata: raggio e ritardo | 2,5 m, 0,5 s | `ABL_Acqua_Cascata` |
| Percentuale di cura | 5% | `ABL_Acqua_MulinelloDAcqua`, campo **Heal Percent** |
| Tsunami: distanza, velocità, trascinamento | 24 m, 14 m/s, 8 m | `ABL_Acqua_Tsunami` |
| Risacca: distanza e velocità | 10 m, 13 m/s | `ABL_Acqua_Risacca` |

## Acqua, non vento

L'acqua ha un materiale suo in `ArenaEffect.shader`: masse chiuse e lucide, una rete di luce che scorre, schiuma bianca e contorno a inchiostro. Il vento resta fatto di fili opachi con i buchi. Il test `Water_IsClearlyBlue` controlla il colore; il confronto completo è nello [Step 11](STEP_11.md#vento-non-acqua).

## Cosa è provvisorio

- Le animazioni sono ancora prese da Terra e Fuoco.

## Cose da sapere

- Host e ospiti devono usare entrambi questa versione: il protocollo della stanza è l'8.

## Dove si trova

| Cosa | Dove |
|---|---|
| Onde | `WaveFront` e `AttackSystem.AdvanceWave`, tipo **Wave** |
| Raggio e bolla sul bersaglio | `AttachedEffects`, campo **Attached** dell'abilità |
| Cura | `AttackSystem.HealPercentOf`, `Fighter.Heal` |
| Stordimento | campo **Stuns** di `STS_Acqua_Stordimento`, `Fighter.IsStunned` |
| Aspetto | `Tools/Blender/acqua.py`, `CHR_Acqua_v001.blend` |
| Parti comuni ai modelli di Aria e Acqua | `Tools/Blender/personaggio.py` |
| Forme degli effetti | `Tools/Blender/effetti.py`, `VFX_FormeAcqua_v001.blend` |
| Suoni e icone | `Tools/Audio/suoni.py`, `Tools/UI/icone.py` |

## Verifiche già fatte fuori da Unity

- Il codice di gioco compila su una versione ridotta delle funzioni di Unity e tutti i test passano.
- Partita simulata tra host e ospite: ogni abilità di Acqua usata da entrambi i lati contro Terra e Fuoco, con gli stessi danni e senza scarti di posizione.
- Le nove abilità guardate in movimento in un visualizzatore esterno, con l'arena, il modello, i prefab e una copia dello shader del gioco. I video del Roster vengono da lì. In Unity non sono ancora state viste.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: tutto verde
- [ ] Ogni abilità di Acqua provata nell'area di addestramento
- [ ] Una partita online tra due computer con questa versione
