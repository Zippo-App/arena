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
| `ArtSource` | Sorgenti Meshy e Blender, fuori da `Assets` così Unity non li importa |
| `Tools` | Script Blender e registro Meshy |

## Moduli

Ogni modulo è un assembly separato, quindi una dipendenza vietata non compila.

```
Arena.Core  <-  Arena.Data  <-  Arena.UI, Arena.Lobby, Arena.Settings  <-  Arena.App
                            <-  Arena.Combat  <-  Arena.Gameplay       <-  Arena.App
                            <-  Arena.Editor
```

| Modulo | Compito |
|---|---|
| `Arena.UI` | Schermate UI Toolkit. Layout in `Assets/_Arena/UI/*.uxml`, stile in `Arena.uss` |
| `Arena.Lobby` | Regole della stanza, blind pick, barriera di caricamento |
| `Arena.Settings` | Valori delle impostazioni, controllo e salvataggio |
| `Arena.Combat` | Regole di un combattente: Fatica, combo, Burnout, tempi delle mosse. Senza fisica |
| `Arena.Gameplay` | Il match nel mondo: movimento, camera, proiettili, aree, avversari simulati |
| `Arena.App` | Crea e collega gli altri moduli, carica le scene, posiziona i giocatori |

VFX/Audio e Rig si aggiungono allo stesso livello di UI e Lobby.

- I moduli dipendono solo da `Core` e `Data`. L'unica eccezione è `Gameplay`, che usa le regole di `Combat`.
- Comunicano con eventi su `IEventBus`. Per esempio, il Combat pubblica la combo valida e l'HUD la mostra senza conoscere il Combat. Vita, Fatica e Ultimate si leggono da `IFighterView`.
- `Arena.App` è l'unico modulo che conosce tutti gli altri.
- Un evento è una `readonly struct` che implementa `IGameEvent` e sta in `Core`.

## Lobby e rete

`LobbyRoom` contiene le regole e gira solo su chi ospita la stanza. Ogni giocatore riceve uno `LobbySnapshot` filtrato per lui: la scelta degli altri non viene nascosta dall'interfaccia, non viene proprio inviata fino al caricamento.

L'interfaccia parla solo con `ILobbyService`. Oggi lo implementa `LocalLobbyService`, con giocatori simulati. Per l'online si aggiunge un'altra implementazione e si cambia una riga in `GameApp`.

## Combattimento

1. Un `FighterController` decide: `PlayerController` legge tastiera e mouse, `BotController` simula un avversario. Un giocatore remoto sarà un'altra implementazione.
2. `Fighter` applica le regole. Se la mossa è permessa ne paga il costo e, finita la preparazione, pubblica `Released`.
3. `MatchRunner` la porta nel mondo secondo `delivery`: `Dash`, `Projectile` o `Area`.
4. `AttackSystem` trova chi viene colpito e comunica l'esito a `Fighter.ResolveAttack`. Ogni MS o MD ha un solo esito, a segno o a vuoto.
5. `ComboTracker` valuta gli esiti nell'ordine in cui i colpi sono partiti, anche se arrivano in ordine diverso.

I valori stanno in `RUL_Fatigue`, `RUL_Combo`, `RUL_Ultimate`, `RUL_Movement`, negli asset delle abilità e in `Data/Gameplay` (comandi, camera, avversari).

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
| Personaggio | Crea l'asset, assegna elemento, 6 abilità e una variante di E per ogni combo cancellabile, poi aggiungilo a `CAT_Game` |
| Variante di E-cancel | Crea un'abilità con comando `Signature` e collegala alla combo nel personaggio |
| Combo | Aggiungi una voce in `RUL_Combo` |
| Modalità | Crea l'asset e aggiungilo a `CAT_Game`: compare da sola nella finestra Gioca |
| Arena | Crea scena e asset, poi aggiungi l'asset a `CAT_Game` |
| Effetto di un'abilità | Trascina il prefab in `effectPrefab`. Se manca si usa il segnaposto di `GPL_Assets` |
| Effetti da precaricare | Trascina i prefab in `preloadPrefabs` dell'abilità |
| Impostazione | Aggiungi una voce in `SET_Default` |

Un'abilità con un comportamento mai visto, o un'impostazione che agisce su un sistema nuovo, richiederà comunque una classe dedicata: i dati la descrivono, il codice la esegue. Il core resta invariato.

Dopo ogni modifica lancia **Arena > Valida dati**. Gli errori sono dati rotti; gli avvisi sono contenuti ancora da produrre.
