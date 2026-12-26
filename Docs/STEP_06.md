# Step 6: Addestramento, menu di prova e build Windows

## Contenuto

- **Area di addestramento:** un hangar senza tetto nella stessa città dell'arena, chiuso su ogni lato e separato dalle mappe PvP
- **Accesso diretto** da **Home > Addestramento** con Terra, oppure dal **Roster** con **Prova in Addestramento** e il personaggio scelto
- **Sette manichini** con 1500 di Vita. Uno spara
- **Menu ESC** con i controlli di prova
- **Combo Check** sempre a schermo, in alto a destra
- **Build Windows** con un solo comando dal menu di Unity
- **Esci dal gioco** nella Home, perché la build occupa tutto lo schermo

## Manichini

| Manichino | A cosa serve |
|---|---|
| 12 m e 28 m | I due limiti della distanza di ingaggio. Quello a 28 m sta su una pedana alta 1,1 m |
| 20 m | Distanza media |
| Mobile, 16 m | Si sposta di 3 m a destra e a sinistra: serve per anticipare la mira |
| Coppia, circa 22 m | Due bersagli vicini, per le abilità ad area |
| Che spara, in fondo a destra | Ogni secondo usa l'attacco leggero di Terra verso l'albero. Mettendosi in mezzo si provano difese, cure e proiettili rimandati |

- La Vita di tutti è **Dummy Health** in `TRN_Default`. Il volume degli attacchi del manichino è **Dummy Volume** in `SND_Default`.
- Sul pavimento le linee segnano 12, 16, 20, 24 e 28 m dal punto di partenza.
- Dopo 4 secondi senza colpi un manichino torna intero. Se viene eliminato si ribalta e si rialza dopo 2 secondi.
- Se una spinta lo allontana, torna al suo posto da solo.
- Il giocatore può essere colpito ma non eliminato, e dopo 4 secondi senza colpi torna intero.

## Menu ESC

| Comando | Effetto |
|---|---|
| Riprendi | Chiude il menu |
| Roster | Apre il Roster. **Prova in Addestramento** torna nell'area con il personaggio scelto |
| Terra, Fuoco, Aria, Acqua | Cambia personaggio sul posto. Fatica, Q e combo ripartono da zero e i colpi in volo spariscono |
| Avvia Burnout | Burnout normale di 3 secondi |
| Azzera Fatica | Fatica a 0 e fine immediata del Burnout |
| Senza Fatica | Nessuna mossa costa Fatica |
| Q sempre pronta | L'Ultimate resta carica anche dopo averla usata |
| Combo valida al 1° colpo | Ogni colpo a segno apre la chiusura con E. MS apre MS-MS-MS, MD apre MD-MD-MS, MD e poi MS apre MD-MS-MS |
| Combo Check | Mostra o nasconde il riquadro |
| Impostazioni, Esci alla Home | Come nelle partite |

Le tre voci di prova restano accese cambiando personaggio e si spengono uscendo dall'area.

Mentre il menu è aperto il tempo scorre, come nelle partite: il Burnout si consuma e la Fatica recupera.

## Combo Check

| Verifica | Cosa mostra |
|---|---|
| 1° colpo | Il primo riquadro si accende e compare "Avviata al 1° colpo" |
| 2 su 3 | "In corso, 2 su 3" |
| 3 su 3 | "Valida, 3 su 3: Fatica -15" |
| Colpi successivi, senza interruzioni | Aggiunge "Fatica -5" a ogni colpo |
| E-cancel | "Premi E ora" con il nome della variante, poi "Chiusa con E" oppure "E non usata in tempo". Con un finale MD ricorda che E non è permessa |
| Colpo a vuoto | Il riquadro rosso dice quale colpo ha mancato. Per un finale MD mostra anche "Fatica +16" |

Riconosce anche le combo interrotte per troppo tempo e le sequenze che non sono combo. Sotto restano gli ultimi tre tentativi. Legge gli stessi eventi della partita, quindi verifica le regole vere e non una copia.

## File principali

| Cosa | Dove |
|---|---|
| Manichini, tempi, personaggio iniziale | `Data/Gameplay/TRN_Default` |
| Posti dei manichini | Oggetto `Spawn` nella scena `ARN_Addestramento`, nello stesso ordine dei dati |
| Regole dell'addestramento | `TrainingMatch`, che riusa `HostMatch` |
| Ingresso e uscita | `TrainingSession` |
| Menu e Combo Check | `TrainingPanel`, `ComboCheck`, `ComboCheckView` |
| Build | `BuildCommand` |
| Sorgenti 3D | `ArtSource/Blender/ENV_Addestramento_v001`, `PRP_Manichino_v001` |

Per aggiungere un manichino: una voce in `TRN_Default` e un punto in più nella lista di `Spawn`.

## Creare la build

1. In Unity scegli **Arena > Crea build Windows**. La prima volta serve qualche minuto.
2. Alla fine si apre la cartella `Builds` con il file `Arena2.0-v0.6.0-Windows.zip`.
3. Il gioco da provare è `Builds/Windows/Arena2.0.exe`.

La cartella `Builds` non va su GitHub. Prima di creare la build il comando controlla i dati e, se trova errori, si ferma. Il numero di versione è in **Project Settings > Player > Version**.

Al primo avvio Windows può mostrare un avviso, perché il gioco non è firmato.

## Limiti attuali

- L'area non ha suoni, come il resto del gioco.

## Definition of Done

Nell'editor, da `Boot.unity`:

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori, 2 contenuti da completare
- [ ] **Test Runner > EditMode > Run All**: 129 test superati
- [ ] **Home > Addestramento** porta subito nell'area, senza lobby
- [ ] I colpi tolgono Vita ai manichini. Uno eliminato si ribalta e si rialza
- [ ] Il manichino mobile si sposta e quelli spinti tornano al loro posto
- [ ] Non si esce dall'area
- [ ] Dal menu ESC si passa da Terra a Fuoco e viceversa restando sul posto
- [ ] **Avvia Burnout** lo fa partire e **Azzera Fatica** lo ferma
- [ ] **Senza Fatica**, **Q sempre pronta** e **Combo valida al 1° colpo** si accendono, si spengono e restano cambiando personaggio
- [ ] Il manichino in fondo a destra spara ogni secondo verso l'albero
- [ ] Combo Check segue 1°, 2° e 3° colpo, l'E-cancel e il finale MD a vuoto
- [ ] **Esci alla Home** torna al menu, e da lì una partita normale parte come prima

Nella build:

- [ ] `Arena2.0.exe` si avvia a schermo intero
- [ ] Partita contro avversari simulati, Addestramento, Roster con video e Impostazioni funzionano
- [ ] Le impostazioni restano dopo aver chiuso e riaperto il gioco
- [ ] **Esci dal gioco** chiude il programma

## Release

Dopo la verifica della build si crea il tag `v0.6.0` con la release su GitHub, e si allega lo zip.
