# Strumenti grafici e audio: Effekseer, meshoptimizer, Material Maker, Earshot

Quattro strumenti gratuiti, licenza MIT. Ognuno copre un passaggio della [pipeline degli asset](PIPELINE_ASSET.md).

| Strumento | A cosa serve | Dove sta |
|---|---|---|
| Effekseer 1.80.8 | Disegnare effetti particellari per le abilità | Plugin in `Packages/org.effekseer.effekseerforunity`, editor da scaricare |
| meshoptimizer 1.3 (`gltfpack`) | Togliere triangoli ai modelli `.glb` | `Tools/Meshy/alleggerisci.py`, si scarica da solo |
| Material Maker 1.8 | Creare texture di pietra, metallo, legno | Programma da scaricare, poi `Tools/Texture/material_maker.py` |
| Earshot 1.0.0 | Creare effetti sonori da una richiesta in inglese | Lo prepara `Tools/strumenti.py` |

Per prepararli tutti insieme, su Windows o Linux:

```bash
python Tools/strumenti.py
```

Scarica le versioni ufficiali fuori dal progetto, ne controlla l'impronta e stampa i percorsi da usare. Prepara anche le guide di marketing della skill `marketing`.

## Effekseer

Il plugin è già collegato al renderer del gioco: `URP_Desktop_Renderer` contiene la funzione *Effekseer*. Le impostazioni sono in `Assets/_Arena/Rendering/Resources/EffekseerSettings.asset`. Il plugin richiede il modulo `com.unity.modules.xr`, anche se il gioco non usa la realtà virtuale. Il disegno passa da Unity (`RendererType: 1`), che funziona sia con DirectX 11 sia con DirectX 12.

1. Scarica l'editor: [Effekseer1.80.8Win.zip](https://github.com/effekseer/Effekseer/releases/download/1808/Effekseer1.80.8Win.zip). Estrailo e apri `Tool/Effekseer.exe`. La versione deve essere la stessa del plugin.
2. Apri un esempio dalla cartella `Sample`, modificalo o parti da zero.
3. Salva il file `.efkefc` e le sue texture in `Assets/_Arena/Art/VFX/Effekseer/`, con nome `VFX_<Soggetto>`. Unity crea accanto un file `.asset`: è quello che si usa nel gioco.
4. Per vederlo: oggetto vuoto nella scena, **Add Component > Effekseer Emitter**, assegna il file in **Effect Asset**, attiva **Play On Start** e premi **Play**. Se è minuscolo, alza **Scale** nel file `.asset`.

**Senza aprire l'editor.** `Tools/Effekseer/effetti.py` legge e cambia i valori di un effetto, poi lo fa ricompilare a Effekseer. Il file di partenza resta com'è:

```bash
python Tools/Effekseer/effetti.py list VFX_Laser.efkefc --filter ColorAll
python Tools/Effekseer/effetti.py set VFX_Laser.efkefc --output VFX_LaserFuoco.efkefc --program <cartella>/Tool/bin/Effekseer.exe LaserCore/DrawingValues/ColorAll/Fixed/R=255
```

Un effetto si giudica solo in movimento, in Unity: aprirsi senza errori non basta.

Da codice si avvia con `EffekseerSystem.PlayEffect(effetto, posizione)`. L'assembly che lo usa deve avere `Effekseer` tra i riferimenti.

Gli esempi di `Sample` hanno licenze proprie, scritte nei `readme.txt`: vanno lette prima di metterli nel gioco. Le [regole di stile](STILE.md) valgono anche per questi effetti.

## meshoptimizer

Si usa su un `.glb` prima dell'importazione in Blender:

```bash
python Tools/Meshy/alleggerisci.py --source ArtSource/Meshy/CHR_Terra_v001.glb --ratio 0.5
```

- `--ratio 0.5` tiene metà dei triangoli. `--error 0.01` è quanto può cambiare la forma: 1%.
- Il risultato è la versione successiva, per esempio `CHR_Terra_v002.glb`. L'originale resta.
- Se si perdono ossa o animazioni non salva nulla.
- Senza Python installato si usa quello di Blender: il comando è in testa al file.

Non serve su ciò che è già dentro i limiti di `pipeline_config.json`. Gli FBX in `Assets/` non si toccano: si riparte sempre dal `.glb`.

## Material Maker

1. Scarica [material_maker_1_8_windows.zip](https://github.com/RodZill4/material-maker/releases/download/1.8/material_maker_1_8_windows.zip), estrailo e apri `material_maker.exe`. Non si installa.
2. Apri un materiale dalla cartella `examples` o creane uno.
3. Salva il progetto `.ptex` in `ArtSource/Textures/`, con versione: `TEX_Pietra_v001.ptex`.
4. **File > Export material > Unity > URP**, in una cartella fuori dal progetto.
5. Porta le immagini nel gioco con i nomi giusti:

   ```bash
   python Tools/Texture/material_maker.py --source <cartella esportata> --name TEX_Pietra --target Arenas
   ```

**Senza aprire il programma.** Un `.ptex` è testo JSON: nodi e parametri si cambiano lì. Lo stesso script lo esporta e porta le mappe nel gioco, con il Python di Blender:

```bash
blender -b --factory-startup -P Tools/Texture/material_maker.py -- --source ArtSource/Textures/TEX_Pietra_v001.ptex --name TEX_Pietra --target Arenas --program <cartella>/material_maker.exe
```

Usa il profilo Blender e converte le mappe, perché nella versione 1.8 l'export per Unity da riga di comando si blocca sempre. Su Windows si blocca spesso anche con il profilo Blender: lo script riprova 3 volte, e se non basta si esporta a mano con i passaggi qui sopra. Su Linux è più affidabile. Lì non serve Blender, basta il Python preparato da `Tools/strumenti.py`:

```bash
xvfb-run -a <Python con Blender> Tools/Texture/material_maker.py --source ArtSource/Textures/TEX_Pietra_v001.ptex --name TEX_Pietra --target Arenas --program <MATERIAL_MAKER>
```

| Mappa | Contenuto | Casella nel materiale URP/Lit |
|---|---|---|
| `_BaseColor` | Colore | Base Map |
| `_Normal` | Rilievo | Normal Map |
| `_Mask` | Metallo, e lucentezza nell'alfa | Metallic Map |
| `_Occlusion` | Ombre negli incavi | Occlusion Map |
| `_Emission` | Parti che brillano | Emission Map |
| `_Height` | Profondità | Height Map |

`Arena/Toon` legge solo `_BaseColor` e `_Emission`. `Arena/Flat` e `Arena/Effect` usano i colori nei vertici e non leggono queste immagini.

## Earshot

Serve per provare in fretta un suono nuovo. I suoni del gioco restano quelli di `Tools/Audio/suoni.py`. `<EARSHOT>` è il percorso stampato da `Tools/strumenti.py`:

```bash
<EARSHOT> make "a big whoosh of wind" --mono --n 3 -o prova/SFX_Aria_Raffica.wav
<EARSHOT> sounds
```

- La richiesta si scrive in inglese. `sounds` elenca i 922 suoni che conosce.
- Il programma dice quale suono ha scelto. Se scrive `the pick is a guess` o `not in this sound` non aveva quello richiesto e ha preso il più vicino: si cambiano le parole o si parte da un suono dell'elenco con `--sound`.
- `--mono` serve sempre per gli effetti, perché Unity li posiziona nell'arena.
- I suoni si possono usare nel gioco senza citare nessuno. Una parte nasce da registrazioni di pubblico dominio.
- Le regole sul suono sono in [STILE.md](STILE.md), i nomi dei file in [PIPELINE_ASSET.md](PIPELINE_ASSET.md).

**Ascoltare i suoni.** `python Tools/strumenti.py --ascolto` aggiunge ciò che serve, circa 7 GB:

```bash
<EARSHOT> describe Assets/_Arena/Audio/SFX/SFX_Acqua_Bolla_1.wav
<EARSHOT> rank "a heavy stone impact" Assets/_Arena/Audio/SFX/*.wav --top 5
```

Il giudizio è un indizio: dice a cosa somiglia un suono, non se sta bene nel gioco.

## Unity MCP

[MCP for Unity](https://github.com/CoplayDev/unity-mcp) 10.4.0, licenza MIT, comanda l'editor di Unity: legge la console e la scena, apre le scene, avvia e ferma il gioco, fa schermate. Si usa solo in una copia del progetto e il pacchetto non va in `main`.

1. Nella copia, aggiungi a `Packages/manifest.json`:

   ```json
   "com.coplaydev.unity-mcp": "https://github.com/CoplayDev/unity-mcp.git?path=/MCPForUnity#v10.4.0",
   ```

2. Imposta `DISABLE_TELEMETRY=true` prima di avviare Unity e il server, altrimenti il programma invia statistiche anonime.
3. Avvia Unity con `-projectPath <copia> -executeMethod MCPForUnity.Editor.McpCiBoot.StartStdioForCi`: si collega senza premere nulla.
4. Avvia il server con `mcp-for-unity --transport stdio`. Sul PC del proprietario è in `%LOCALAPPDATA%\ArenaTools\unity-mcp\Scripts`. Altrove si installa con `pip install mcpforunityserver==10.4.0`.

- Ogni tanto risponde `No Unity Editor instances found` anche con Unity aperto. Dopo ogni comando si controlla il risultato e, se serve, si ripete: anche l'uscita da Play può fallire.
- Prima di un commit si scartano le modifiche a `Packages/manifest.json`, `Packages/packages-lock.json` e `ProjectSettings/QualitySettings.asset`, che cambiano durante la prova.
