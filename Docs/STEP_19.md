# Step 19 - Vita, combo e Fatica

Dopo la versione 1.0.1, non ancora pubblicato.

## Vita

| Personaggio | Prima | Ora |
|---|---|---|
| Terra | 1150 | 1100 |
| Fuoco | 950 | 950 |
| Aria | 900 | 950 |
| Acqua | 900 | 1000 |

## Combo

- Ogni personaggio ha le sue 3 combo, nel suo asset, accanto alle abilità. Per ora le sequenze sono uguali per tutti: MS-MS-MS, MD-MD-MS, MD-MS-MS.
- Tutte si chiudono con E. MS-MS-MD, MS-MD-MD e MD-MD-MD non sono più combo.
- Contano sempre gli ultimi tre colpi: dopo MD-MD-MD, un MS a segno completa MD-MD-MS.

## Fatica

| Regola | Prima | Ora |
|---|---|---|
| Terzo MS o MD a segno di fila | -15 solo con una combo valida | -15 con qualsiasi sequenza |
| Ogni altro colpo di fila | -5 dopo una combo valida | -5 |
| Recupero passivo | 1 al secondo dopo 3 s | 2 al secondo dopo 2 s |
| Cosa interrompe la calma | MD, E, F, Shift, danni subiti | MD, E, F, danni subiti |
| Finale MD a vuoto | +16 | Nessuna penalità |

Un colpo a vuoto o più di 1,5 s tra due attacchi fanno ripartire il conto dei colpi di fila.

## Dove si trova

| Cosa | File |
|---|---|
| Combo di un personaggio | `Combos` in `CHR_*`, `Data/CharacterData.cs` |
| Tempi delle combo, uguali per tutti | `RUL_Combo` |
| Recuperi e calma | `RUL_Fatigue` |
| Conto dei colpi di fila e delle combo | `Combat/ComboTracker.cs` |

`RoomProtocol.Version` passa a 13: chi ha la 1.0.1 non entra nelle stanze della versione nuova.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] Il Roster mostra 3 combo per personaggio
- [ ] MS-MS-MD a segno recupera 15 Fatica e non accende E
- [ ] Shift non ferma il recupero passivo
- [ ] Partita online tra due PC: combo, E e Fatica uguali su entrambi
