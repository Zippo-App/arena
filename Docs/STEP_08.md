# Step 8: animazioni, arena e Detonazione

Versione 0.8.0, sul ramo `claude/project-thread-4liiq1`. Non è pubblicata: nessun tag e nessuna release.

## Contenuto

- **Animazioni dei personaggi** rifatte: 55 clip al posto di quelle singole
- **Arena:** acqua, cascate, stendardi, cavi e lanterne al vento, facciate, chioma, terreno, uccelli
- **Fuoco, F:** Detonazione al posto di Vampa di Ritorno
- **Visuale** più alta di 30 cm, con il mirino al centro dello schermo

## Animazioni

| Situazione | Che cosa fa il personaggio |
|---|---|
| Corsa | 8 direzioni, con il busto sempre verso il mirino. Il passo segue la velocità |
| Partenze, frenate, curve | Il corpo si inclina |
| Girarsi da fermo | Piccoli passi, i piedi non scivolano |
| Mirare in alto o in basso | Si piega la schiena |
| Combo | Ogni colpo ha una clip diversa, anche in corsa |
| Salto | Segue la velocità verticale, poi atterraggio |
| Colpi ricevuti | Reazione dalla parte giusta, leggera o pesante |
| Eliminazione | Cade nella direzione del colpo |
| Fatica alta | Riposo affannato |
| Fine partita | Chi vince esulta |

Le clip di un personaggio si scelgono in `Data/Characters/<Nome>/MOT_<Nome>`. Regole e danni non dipendono dalle animazioni.

## Detonazione

Esplosione intorno a Fuoco. Ferisce chi è vicino e distrugge i proiettili nemici che entrano nella cupola.

| Regola | Valore |
|---|---|
| Danno | 50 |
| Raggio | 3,5 m |
| Preparazione | 0,08 s |
| Durata della cupola contro i proiettili | 0,5 s |

Sostituisce lo scatto all'indietro, che non c'è più. I valori sono in `ABL_Fuoco_Detonazione`.

## Arena

La disposizione non cambia: le collisioni sono identiche a prima. Tutto ciò che è nuovo sta a terra, contro i muri o sopra le teste. Il sole è un po' più alto, così più terreno è illuminato.

Il movimento di acqua, stoffe, cavi, luci guaste e uccelli è nello shader `Arena/Flat`. Come aggiungerne altri è scritto in `Tools/Blender/dettagli.py`.

## Online

Il protocollo della stanza passa alla versione 4: per giocare insieme serve la stessa versione del gioco.

## Verifiche già fatte fuori da Unity

- Il codice del gioco compila, tranne i moduli Editor e Online, che richiedono Unity.
- 161 test superati su una versione ridotta delle funzioni di Unity
- Il codice vero delle animazioni è stato provato con una versione ridotta del sistema di animazione di Unity.
- Gli shader compilano con definizioni minime di URP, non con la libreria vera.
- 330 partite tra avversari simulati: Fuoco ne vince 175, Terra 155.

Unity non è mai stato aperto.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: 161 test superati
- [ ] La corsa è naturale in tutte le direzioni e i piedi non scivolano
- [ ] Il busto resta verso il mirino mentre si corre di lato e indietro
- [ ] Nelle combo ogni colpo è diverso
- [ ] Colpi ed eliminazioni vanno dalla parte giusta
- [ ] Le pozzanghere riflettono, l'acqua scende, stendardi e lanterne si muovono, gli uccelli volano
- [ ] Nessuno si incastra in cavi, tende o cascate
- [ ] Detonazione ferisce chi è vicino e distrugge massi e sfere
- [ ] I fotogrammi al secondo restano stabili con qualità Alta
- [ ] In due con il codice stanza le animazioni dell'altro sono corrette
