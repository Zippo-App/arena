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
Arena.Core  <-  Arena.Data  <-  Arena.Editor
     ^              ^
     |              |
  UI, Lobby/Netcode, Combat, VFX/Audio, Rig   (dagli step successivi)
```

- I moduli di gioco dipendono solo da `Core` e `Data`, mai l'uno dall'altro.
- Comunicano con eventi su `IEventBus`. Per esempio, il Combat pubblicherà il cambio di Fatica e l'HUD lo ascolterà senza conoscere il Combat.
- Un evento è una `readonly struct` che implementa `IGameEvent` e sta in `Core`.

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
| Arena o modalità | Crea l'asset e aggiungilo a `CAT_Game` |
| Impostazione | Aggiungi una voce in `SET_Default` |

Un'abilità con un comportamento mai visto, o un'impostazione che agisce su un sistema nuovo, richiederà comunque una classe dedicata: i dati la descrivono, il codice la esegue. Il core resta invariato.

Dopo ogni modifica lancia **Arena > Valida dati**. Gli errori sono dati rotti; gli avvisi sono contenuti ancora da produrre.
