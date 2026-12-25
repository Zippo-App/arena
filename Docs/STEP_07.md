# Step 7: luci, suoni, impatto e lancio delle strutture

Versione 0.7.0, sul ramo `claude/project-thread-4liiq1`. Non è pubblicata: nessun tag e nessuna release.

## Contenuto

- **Luce e cielo:** sole basso, ombre morbide a distanza, cielo dipinto, ombre delle nuvole, foschia, polvere nell'aria, angoli più scuri
- **Pavimento corretto:** nelle due arene le superfici orizzontali erano rovesciate e restavano sempre in ombra
- **Impatto:** scosse della camera, reazione di chi viene colpito, lampi, luci di fiamme ed esplosioni, polvere ai salti, rallentatore a fine partita
- **Suoni e musica:** ogni abilità, passo, colpo e pulsante ha il suo suono. La musica cresce con lo scontro
- **Interfaccia in partita:** icone delle abilità con ricarica, numeri dei danni, direzione di chi colpisce, conto alla rovescia, riepilogo finale
- **Menu** con i due personaggi nell'arena
- **Terra scaglia le strutture** con MD
- **Fatica** sopra la Vita, visibile anche per gli avversari

## Lancio delle strutture

1. Alza un pilastro con **E** o un muro con **F**.
2. Metti il mirino sulla struttura: la casella MD diventa verde con il nome **Scaglia Struttura**.
3. Premi **MD**. Costa la Fatica di MD e vale come MD nelle combo.

| Regola | Valore |
|---|---|
| Danno | 110, contro 70 dell'attacco pesante |
| Velocità e portata | 30 m/s, 28 m |
| Effetti | Spinta e 1 Crepa |
| Si rompe | Sul primo nemico, su un ostacolo o a fine portata |

- Si scagliano solo le proprie strutture, dal momento in cui sono solide fino a quando spariscono, dopo 4 secondi.
- La direzione è quella in cui si guarda alla fine della preparazione, quindi si può correggere la mira.
- Senza una struttura sotto il mirino MD resta l'attacco pesante normale.
- I valori sono in `ABL_Terra_LancioStruttura`.

## Barra della Fatica

Sta sopra la Vita ed è lunga come la Vita piena. A 0 è vuota, poi cresce dal centro verso i due lati e a 100 è completa. Nel riquadro di ogni avversario c'è la stessa barra, sopra la sua Vita.

## Equilibrio

| Abilità di Fuoco | Prima | Ora |
|---|---|---|
| Bruciatura, danno al secondo | 6 | 8 |
| Combustione, raggio | 2,5 m | 3 m |
| Braciere Instabile, danno e raggio | 50, 2,5 m | 65, 3 m |

Partite tra avversari simulati, con le regole e gli ostacoli veri: in 1v1 Terra vince 234 volte su 500, in 2v2 102 su 200. Prima delle modifiche vinceva 286 volte su 500 e 128 su 200. Gli avversari simulati non sostituiscono le prove tra persone.

## Nuove impostazioni

Qualità grafica, limite di fotogrammi, scosse della camera, lampi ridotti.

## File principali

| Cosa | Dove |
|---|---|
| Aspetto di un'arena | `Data/Arenas/LOK_*` |
| Impatto, qualità, suoni | `FEL_Default`, `QLT_Default`, `SND_Default` in `Data/Gameplay` |
| Lancio delle strutture | `AttackSystem`, `MatchRunner`, `ABL_Terra_LancioStruttura` |
| Icone e suoni | `Tools/UI/icone.py`, `Tools/Audio/suoni.py` |

## Verifiche già fatte fuori da Unity

- Il codice del gioco compila, tranne i moduli Editor e Online, che richiedono Unity.
- 144 test superati su una versione ridotta delle funzioni di Unity
- Gli shader compilano con definizioni minime di URP, non con la libreria vera.

Unity non è mai stato aperto e nessuno ha ancora ascoltato i suoni.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: 144 test superati
- [ ] Da `Boot.unity` il menu mostra i due personaggi nell'arena, con la musica
- [ ] Il pavimento è al sole, con ombre nette
- [ ] Un pilastro e un muro si scagliano con MD, in ogni direzione, e colpiscono
- [ ] La Fatica cresce dal centro, sopra la Vita, anche nel riquadro degli avversari
- [ ] Passi, abilità, colpi e musica si sentono e i volumi delle Impostazioni funzionano
- [ ] Scosse a 0 e lampi ridotti si notano subito
- [ ] I fotogrammi al secondo restano stabili con qualità Alta
- [ ] In due con il codice stanza, il lancio delle strutture funziona anche per chi si unisce
