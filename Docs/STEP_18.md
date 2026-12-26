# Step 18 - Round e tempo limite

Dalla prossima versione. Chi crea la stanza sceglie, nella finestra **Gioca**, quanti round si giocano e quanto possono durare. Gli ospiti ricevono la scelta e la leggono nella lobby, sotto il nome della modalità.

## Formato

| Scelta | Come finisce |
|---|---|
| Bo1 | Un solo round, come prima. È la scelta iniziale |
| Bo3 | Vince chi arriva a 2 round |
| Bo5 | Vince chi arriva a 3 round |
| Infinita | Non finisce: si gioca finché chi ospita torna in lobby o i giocatori escono |

- In Tutti contro tutti valgono gli stessi numeri: con Bo3 vince il primo che arriva a 2 round, quindi i round possono essere più di 3.
- Tra un round e l'altro passano 3 secondi, poi riparte il conto alla rovescia.
- A ogni round tutti tornano al punto di partenza con Vita piena. Fatica e Ultimate tornano ai valori iniziali della modalità.
- Un round pari non dà punti e si rigioca. In Bo1 la partita finisce in pareggio, come prima.
- Chi lascia la stanza non rientra nei round successivi.

## Tempo per round

- Spento all'inizio. Quando si accende vale 1:00.
- Si cambia di 10 secondi con - e +, oppure si scrive: `1:30` o `90`. Va da 0:10 a 10:00.
- Il tempo parte dopo il conto alla rovescia.
- Allo scadere vince la squadra con la percentuale di Vita più alta. Gli eliminati contano zero. A parità il round è pari.

## Dove si trova

| Cosa | File |
|---|---|
| Formato, punteggio, lettura del tempo | `Core/Lobby/MatchFormat.cs` |
| Chi vince allo scadere | `Combat/RoundJudge.cs` |
| Fine e inizio dei round | `HostMatch.EndRound`, `HostMatch.BeginNextRound`, `MatchRunner.BeginRound` |
| Scelta nel menu | `UI/MatchFormatPanel.cs` |

Decide solo chi ospita. Il messaggio `Round` riporta tutti alla partenza, e posizioni, comandi e stati portano il numero del round: quelli del round precedente vengono ignorati. `RoomProtocol.Version` passa a 12, quindi chi ha la 1.0.0 non entra nelle stanze della versione nuova.

## Verifiche già fatte fuori da Unity

- Il codice di interfaccia, lobby, combattimento e partita compila con le librerie di Unity 2021.3.
- 329 test superati su 371 con una versione ridotta delle funzioni di Unity. I 42 rimasti falliscono allo stesso modo senza queste modifiche, perché lì mancano fisica e materiali.
- Partite simulate tra chi ospita e un ospite, con ritardo di rete: Bo3 completa, tempo scaduto, pareggio, Infinita con giocatori che escono, BOT.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] La finestra Gioca mostra Formato e Tempo per round, e il tempo si può scrivere
- [ ] Bo3 contro un BOT: punteggio, ripartenza e schermata finale giusti
- [ ] Con il limite attivo il tempo scende e allo scadere il round finisce
- [ ] Infinita continua finché si torna in lobby
- [ ] Bo3 completa tra due PC: entrambi ripartono dal proprio posto e vedono lo stesso punteggio
