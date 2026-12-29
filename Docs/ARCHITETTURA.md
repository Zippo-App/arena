# Architettura

## Cartelle

| Percorso | Contenuto |
|---|---|
| `Assets/_Arena/Scripts/Core` | Tipi condivisi ed eventi. Non dipende da Unity. |
| `Assets/_Arena/Scripts/Data` | Classi `ScriptableObject` |
| `Assets/_Arena/Scripts/Editor` | Configurazione, validazione, regole di importazione |
| `Assets/_Arena/Data` | Gli asset con i valori di gioco |
| `Assets/_Arena/Art`, `Audio`, `Prefabs`, `Scenes`, `UI` | Contenuti |
| `Assets/_Arena/Tests` | Test automatici |
| `Assets/StreamingAssets/Previews` | Video del Roster, copiati nella build come file separati |
| `Launcher` | Programma che aggiorna e apre il gioco. Fuori da Unity: lo compila **Arena > Crea build Windows** |
| `ArtSource` | Sorgenti Meshy e Blender, fuori da `Assets` così Unity non li importa |
| `Tools` | Script Blender e registro Meshy |

## Moduli

Ogni modulo è un assembly separato, quindi una dipendenza vietata non compila.

```
Arena.Core  <-  Arena.Online                                       <-  Arena.App
Arena.Core  <-  Arena.Data  <-  Arena.UI, Arena.Lobby, Arena.Settings  <-  Arena.App
                            <-  Arena.Combat  <-  Arena.Gameplay       <-  Arena.App
                            <-  Arena.Visuals, Arena.Audio         <-  Arena.App
                            <-  Arena.Editor
```

| Modulo | Compito |
|---|---|
| `Arena.UI` | Schermate UI Toolkit. Layout in `Assets/_Arena/UI/*.uxml`, stile in `Arena.uss` |
| `Arena.Lobby` | Regole della stanza, blind pick, barriera di caricamento, amici e inviti |
| `Arena.Online` | Connessione tramite Unity Relay e lista di Unity Friends. È l'unico modulo che usa i pacchetti di rete di Unity |
| `Arena.Settings` | Valori delle impostazioni, controllo e salvataggio |
| `Arena.Combat` | Regole di un combattente: Fatica, combo, Burnout, tempi delle mosse. Senza fisica |
| `Arena.Gameplay` | Il match nel mondo: movimento, camera, proiettili, aree, avversari simulati |
| `Arena.Visuals` | Luci, cielo, foschia, polvere, qualità grafica, ritmo dei fotogrammi e statistiche del PC |
| `Arena.Audio` | Musica ed effetti sonori |
| `Arena.App` | Crea e collega gli altri moduli, carica le scene, posiziona i giocatori |

- I moduli dipendono solo da `Core` e `Data`. L'unica eccezione è `Gameplay`, che usa le regole di `Combat`.
- Comunicano con eventi su `IEventBus`. Per esempio, il Combat pubblica la combo valida e l'HUD la mostra senza conoscere il Combat. Vita, Fatica e Ultimate si leggono da `IFighterView`.
- `Arena.App` è l'unico modulo che conosce tutti gli altri.
- Un evento è una `readonly struct` che implementa `IGameEvent` e sta in `Core`.

## Lobby e rete

`LobbyRoom` contiene le regole e gira solo su chi ospita la stanza. Ogni giocatore riceve uno `LobbySnapshot` filtrato per lui: la scelta degli altri non viene nascosta dall'interfaccia, non viene proprio inviata fino al caricamento.

L'interfaccia parla solo con `ILobbyService`, implementato da `LobbyService`. Dentro, `HostSession` applica le regole e `GuestSession` invia le richieste a chi ospita.

- **Trasporto:** lobby e match usano `INetworkLink` e `IRoomConnector`, senza conoscere Unity Relay. Per cambiare servizio si scrive un altro `IRoomConnector` e si cambia una riga in `GameApp`. I test usano una rete simulata in memoria.
- **Amici:** `FriendsService` tiene lista e inviti e parla con il servizio solo tramite `IFriendsBackend`, implementato da `UnityFriends`. Un invito contiene il codice stanza, quindi si entra dalla stessa strada di chi lo scrive.
- **Chi decide:** nel match chi ospita (`HostMatch`) stabilisce colpi, danni, Fatica e combo. Un ospite (`GuestMatch`) muove subito il proprio personaggio e chi ospita ne controlla la velocità con `MovementBudget`.
- **Ritardo:** gli altri personaggi si vedono con un piccolo ritardo costante, gestito da `PoseBuffer`, così il movimento resta fluido.
- **Round:** `MatchFormat` dice quanti round si giocano e quanto durano. Lo sceglie chi crea la stanza e viaggia nello `LobbySnapshot`. Vedi lo [Step 18](STEP_18.md).
- **Versioni:** entra solo chi ha la stessa `RoomProtocol.Version` e la stessa `dataVersion` di `CAT_Game`. La prima va aumentata quando cambiano i messaggi, la seconda quando cambiano i dati.

## Combattimento

1. Un `FighterController` decide: `PlayerController` legge tastiera e mouse, `BotController` simula un avversario. `NetworkController` riporta i comandi di un giocatore remoto.
2. `Fighter` applica le regole. Se la mossa è permessa ne paga il costo e, finita la preparazione, pubblica `Released`.
3. `HostMatch` la porta nel mondo secondo `delivery`: `Dash`, `Projectile`, `Area`, `Structure`, `Dive` o `Wave`.
4. `AttackSystem` trova chi viene colpito e comunica l'esito a `Fighter.ResolveAttack`. Ogni MS o MD ha un solo esito, a segno o a vuoto.
5. `ComboTracker` valuta gli esiti nell'ordine in cui i colpi sono partiti, anche se arrivano in ordine diverso. Conta anche i colpi a segno di fila, che recuperano Fatica con o senza combo.

### Lancio delle strutture

- Un personaggio con `structureThrow` può scagliare i propri pilastri e muri. L'abilità collegata ha comando MD e `delivery` `Structure`.
- Quando MD comincia, `AttackSystem.Grab` cerca la struttura sotto il mirino. Se c'è, alla fine della preparazione parte `structureThrow` al posto dell'attacco pesante. La Fatica e il posto nella combo sono quelli di MD.
- Mentre il giocatore locale mira una propria struttura, `StructureHighlight` la illumina. È solo un segnale visivo e non passa in rete.
- Il lancio parte dalla struttura e va verso il punto guardato in quel momento.
- Il mirino è una linea da `AimOrigin` ad `AimPoint`. Un ospite invia entrambi, così chi ospita trova la stessa struttura.

### Segni a terra, serie e picchiate

- Crepe e scie sono in `GroundMarks`: ogni macchina le disegna, ma solo l'host applica l'effetto (`OnStepped`). Uno stato con **Ground Seconds** maggiore di 0 resta a terra e non passa dal colpo.
- Un'abilità con **Salvo** parte una volta sola e `SalvoQueue` lancia i colpi successivi. Agli ospiti ogni colpo arriva come un messaggio a sé.
- Con `Dive` il salto comincia con la preparazione, in `FighterBody.Play`. Dove finisce la picchiata lo decide `AttackSystem` guardando solo le posizioni, perché il corpo di un ospite si muove sulla sua macchina.

### Accumuli

- Con **Loses One Stack At A Time** gli accumuli di uno stato si tolgono uno alla volta, ogni `durationSeconds`, e uno nuovo non fa ripartire il tempo. Lo usano Bruciatura e Bagnato, in `StatusMeter`.
- L'effetto di uno stato con più accumuli ha `StackedEffect`: un pezzo per ogni accumulo, acceso da `StatusVisuals`.

### In aria

- Uno stato con **Marks Airborne** resta su chi è stato sollevato finché non tocca terra. Lo tiene solo l'host, in `HostMatch.TickAir`, che lo dà anche al suo proprietario quando è in volo. La discesa lenta viaggia con il messaggio `Push`, perché ognuno cade sulla propria macchina.
- Ogni colpo dice cosa fa al corpo con `HitMotion`: spinta, schianto, attrazione o trascinamento. Se il bersaglio è un ospite, l'host gli manda `Push`, `Slam` o `Pull` e allarga il suo `MovementBudget`.
- Un proiettile riflesso cambia proprietario. Per chi l'ha lanciato la combo conta un colpo mancato.

### Onde, effetti sul bersaglio e cura

- Con `Wave` corre sul terreno un fronte largo **Length Meters**, diviso in strisce da 1 m (`WaveFront`): ognuna si ferma al primo ostacolo. Con **Returns** l'onda torna indietro e trascina solo al ritorno. Chi è trascinato riceve `Push` con la velocità dell'onda.
- **Attached** è ciò che un proiettile lascia su chi colpisce, come un raggio o una bolla. Lo gestisce `AttachedEffects`. L'host decide chi è colpito e manda `Attach`; il disegno lo fa ogni macchina.
- Uno stato con **Stuns** ferma il corpo e il gesto in corso. Viaggia con gli altri stati.
- **Heal Percent** di un'area cura chi l'ha creata per ogni danno inflitto finché dura. La calcola solo l'host, in `HostMatch.Damage`.

### Eventi solo per lo spettacolo

Gli eventi di `ShowEvents.cs` dicono dove appare un effetto, un impatto o un passo. Li ascoltano `Arena.Visuals`, `Arena.Audio` e l'interfaccia. Non cambiano le regole e non passano dalla rete.

### Addestramento

- `TrainingSession` apre l'area senza passare dalla lobby e avvia `TrainingMatch`, che eredita da `HostMatch`: colpi, danni e combo sono quelli di una partita.
- Cambia solo ciò che serve: i manichini usano `DummyController`, si rialzano e nessuno vince. Il giocatore non può essere eliminato.
- `TrainingAid` elenca le regole che il menu può sospendere. `TrainingMatch` le ricorda e le applica di nuovo quando cambia il personaggio.
- Il menu conosce solo `ITrainingControls`, che riceve con `MatchStarted`. Nelle partite normali è nullo e i controlli di prova non compaiono, quindi online non si possono usare.
- `ComboCheck` ascolta gli eventi del combattente e non ripete le regole.

### Aspetto dei personaggi

- `Fighter` e `HostMatch` non conoscono modelli e animazioni. `FighterBody` crea il `modelPrefab` del personaggio e parla solo con `IFighterAnimation`.
- `FighterAnimation` sceglie le animazioni: corsa e salto dal movimento, i gesti dalle abilità. Le gambe seguono la direzione della corsa e il busto resta sul mirino.
- `GestureTiming` adatta il gesto a preparazione e recupero dell'abilità: il colpo parte sempre al 40% dell'animazione.
- Gli effetti sono prefab collegati ai dati. `EffectMotion` ed `EffectParticles` ne muovono le parti.

I valori stanno in `RUL_Fatigue`, `RUL_Combo`, `RUL_Ultimate`, `RUL_Movement`, negli asset delle abilità e in `Data/Gameplay` (comandi, camera, avversari, addestramento).

## Luci, impatto e suoni

| Asset | Cosa contiene |
|---|---|
| `LOK_<Arena>` | Sole, ombre, foschia, nuvole e polvere di un'arena. Si collega in `look` |
| `FEL_Default` | Scosse della camera, fermo sul colpo, lampi, numeri dei danni |
| `QLT_Default` | I livelli di qualità grafica, dal più leggero al più ricco. Vedi lo [Step 14](STEP_14.md) |
| `SND_Default` | Musica e suoni di ogni abilità, passo ed evento |

Il fermo sul colpo blocca per un istante solo l'animazione di chi viene colpito: comandi, regole e rete non si fermano. Il tempo rallenta soltanto a partita già decisa.

## Impostazioni

- `SET_Default` elenca le voci. La schermata si costruisce da sola a partire da quell'elenco.
- I valori del giocatore stanno in `settings.json`, salvati per `id`. Aggiungere o togliere una voce non rovina i file esistenti.
- Se cambia la struttura del file si aumenta `saveFormatVersion` e si aggiunge la conversione in `GameSettingsService.Load`. Un file non riconosciuto viene conservato come `settings.json.bak`.
- Chi deve reagire a una voce ascolta `SettingChanged`, come fanno `DisplaySettings` e `AudioSettingsApplier`.
- Un nuovo mirino richiede un'opzione in `SET_Default` e la classe `.crosshair--id` in `Arena.uss`. Un nuovo colore, un'opzione e la classe `.crosshair-color--id`.

## Scene

- `Boot` contiene il gioco, la camera e l'interfaccia. Resta sempre caricata.
- Ogni arena è una scena a parte, caricata accanto a `Boot`. Contiene geometria, luci e un componente `ArenaSpawnPoints`, senza camere né interfaccia.
- I punti di spawn vanno elencati in ordine lungo il perimetro e devono essere almeno quanti i giocatori massimi dell'arena.
- La scena va aggiunta in **File > Build Profiles > Scene List** e il suo nome scritto in `sceneName`.

## Dati

`CAT_Game` è il punto di ingresso: elenca regole, impostazioni, personaggi, arene e modalità.

Ogni asset ha:

- `id`: usato da salvataggi e rete. Non va mai cambiato dopo la pubblicazione.
- `displayName`: il nome mostrato, modificabile.
- `dataVersion`: da aumentare a ogni modifica di bilanciamento.

Per rinominare un campo C# già usato negli asset serve `[FormerlySerializedAs("vecchioNome")]`, altrimenti i valori salvati si perdono. Ai valori di un `enum` non si cambia mai il numero.

## Aggiungere contenuti

| Cosa | Come |
|---|---|
| Elemento | **Create > Arena > Personaggi > Elemento** |
| Personaggio | Crea l'asset, assegna elemento, 6 abilità e le sue combo, ognuna con la sua abilità di E, poi aggiungilo a `CAT_Game` |
| Combo | Crea un'abilità con comando `Signature`, poi aggiungi una voce in **Combos** del personaggio. In `RUL_Combo` ci sono solo i tempi, uguali per tutti |
| Modalità | Crea l'asset e aggiungilo a `CAT_Game`: compare da sola nella finestra Gioca |
| Arena | Crea scena e asset, poi aggiungi l'asset a `CAT_Game` |
| Effetto di un'abilità | Trascina il prefab in `effectPrefab`. Se manca si usa il segnaposto di `GPL_Assets`. `impactPrefab` è l'impatto, `lingeringPrefab` ciò che resta a terra |
| Effetti da precaricare | Trascina i prefab in `preloadPrefabs` dell'abilità |
| Suoni di un'abilità | Aggiungi una voce in `SND_Default` |
| Aspetto di un'arena | Crea un `LOK_`, collegalo in `look` e assegna il materiale del cielo alla scena |
| Impostazione | Aggiungi una voce in `SET_Default` |

Un'abilità con un comportamento mai visto, o un'impostazione che agisce su un sistema nuovo, richiederà comunque una classe dedicata: i dati la descrivono, il codice la esegue. Il core resta invariato.

Dopo ogni modifica lancia **Arena > Valida dati**. Gli errori sono dati rotti; gli avvisi sono contenuti ancora da produrre.
