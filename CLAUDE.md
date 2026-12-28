# Arena 2.0: istruzioni per Claude

Le regole del progetto sono nei documenti elencati in [README.md](README.md). Prima di toccare la grafica si leggono [STILE.md](Docs/STILE.md) e [PIPELINE_ASSET.md](Docs/PIPELINE_ASSET.md).

## Strumenti grafici e audio

Effekseer, meshoptimizer, Material Maker ed Earshot sono a disposizione: si aprono, si usano e si modificano quando servono al lavoro, senza aspettare che vengano nominati.

```bash
python3 Tools/strumenti.py
```

Scarica ciò che manca e stampa i percorsi da usare. Sul PC del proprietario non c'è un Python installato: si usa quello di Blender, `C:\Program Files\Blender Foundation\Blender 5.3\5.3\python\bin\python.exe`. L'uso di ogni strumento è in [STRUMENTI_GRAFICI.md](Docs/STRUMENTI_GRAFICI.md).

| Serve | Strumento | Su Linux, senza il PC |
|---|---|---|
| Creare o cambiare una texture | `.ptex` in `ArtSource/Textures/`, poi `Tools/Texture/material_maker.py` | Sì |
| Togliere triangoli a un `.glb` | `Tools/Meshy/alleggerisci.py` | Sì |
| Leggere un effetto particellare | `Tools/Effekseer/effetti.py list` | Sì |
| Cambiare un effetto particellare | `Tools/Effekseer/effetti.py set` | No, l'editor esiste solo per Windows |
| Creare un effetto sonoro di prova | `EARSHOT` di `Tools/strumenti.py` | Sì |
| Controllare le animazioni con dati misurati | skill `blender-motion-state-inspection`, `Tools/Blender/misura_animazioni.py` | Sì |
| Vedere il risultato nel gioco | Unity | No |

- I `.glb` e le immagini sono in Git LFS: se un file risulta di poche righe, `git lfs pull -I <percorso>`.
- Le prove si fanno in una copia del progetto. Nel gioco entra solo ciò che è stato chiesto.
- Il codice degli strumenti si può leggere e cambiare: i repository sono [Effekseer](https://github.com/effekseer/Effekseer), [meshoptimizer](https://github.com/zeux/meshoptimizer), [Material Maker](https://github.com/RodZill4/material-maker) e [Earshot](https://github.com/Leonxlnx/earshot). Il plugin di Effekseer per Unity è già in `Packages/org.effekseer.effekseerforunity`.

## Programmi e servizi

Anche Meshy, Tripo, Blender, Unity e GitHub sono sempre a disposizione: si sceglie da soli quale serve al lavoro richiesto e lo si usa. Se uno non risponde, si dice quale e cosa manca, e si va avanti con il resto.

| Programma | Come si raggiunge | Senza il PC |
|---|---|---|
| Meshy | Connettore `Meshy`: modelli da testo o immagine, texture, rig, animazioni | Sì |
| Tripo | Connettore `Tripo3d_MCP`: come Meshy, e in più divide un modello in parti e lo completa | Sì |
| Blender | "Python con Blender" di `Tools/strumenti.py`; sul PC il connettore `Blender`, se il programma è aperto con il suo componente MCP avviato | Sì |
| Unity | Remote Control sul PC, cartella `arena` | No |
| GitHub | `gh api` e `git` | Sì |

- **Meshy e Tripo** consumano crediti. Prima di generare si legge il saldo o il prezzo, se il servizio lo mostra, e si dice in una riga quanto costa. Non si comprano crediti e non si cambia abbonamento. Ogni modello tenuto va in `ArtSource/Meshy/` e in `Tools/Meshy/generations.json`, con il servizio usato nel campo `model`.
- **Blender.** Uno script pensato per `blender -b file.blend -P script.py -- argomenti` si avvia così senza Blender installato:

  ```bash
  <Python con Blender> -c "import bpy, runpy, sys; sys.argv = ['blender', '--', 'export']; bpy.ops.wm.open_mainfile(filepath='ArtSource/Blender/CHR_Terra_v002.blend'); runpy.run_path('Tools/Blender/arena_pipeline.py', run_name='__main__')"
  ```

- **Unity.** Si lavora in una copia (`git worktree`), mai nella cartella che il proprietario tiene aperta. Prima di avviarlo si controlla che non ci siano un gioco o un altro Unity in esecuzione. Non si chiudono programmi avviati da altri. Per comandare l'editor aperto (scene, console, Play, schermate) c'è Unity MCP: [come si usa](Docs/STRUMENTI_GRAFICI.md#unity-mcp).
- **GitHub.** Ogni modifica passa da un branch e da una pull request. In `main` si unisce solo con il sì del proprietario.

## Plugin, skill e connettori

Tutto ciò che è installato sull'account si usa quando serve al lavoro richiesto, senza aspettare che venga nominato. Vale anche per ciò che verrà installato in futuro: all'inizio di un lavoro si guarda l'elenco disponibile nella conversazione, che è sempre quello giusto. Se manca qualcosa, si dice cosa.

- **Plugin `gamedev`.** Per ogni lavoro sul gioco si carica prima la skill `router`, poi quella che indica. Per Arena servono soprattutto quelle di Unity, `game-visuals`, `game-feel`, `audio-design`, `shader-programming`, `game-ui-ux`, `performance-optimization` e `fps-shooter`.
- **Skill per i file e i documenti.** Word, Excel, PowerPoint, PDF, documenti e pagine da condividere: si usano quando il risultato richiesto è quello.
- **Browser e computer.** Il browser integrato per leggere pagine e video, Chrome e il controllo dello schermo solo quando il lavoro richiede il PC del proprietario.
- **Pagine web da provare.** Playwright e Chromium sono già nelle conversazioni sul cloud: `require('playwright')` da Node.
- **Skill di questo progetto.** Sono in `.claude/skills`. `humanizer` si usa sui testi destinati ad altri, come note di versione, pagine e post. `marketing` apre 53 guide per far conoscere il gioco.
- **Controllo delle istruzioni.** Quando cambia il modello di Claude, o queste istruzioni non tornano più con il progetto, si usa la skill `claude-api` con `prompt-audit` su questo file e su `.claude/skills`.

Avere uno strumento non vuol dire avere il permesso per tutto. Serve il sì del proprietario per acquisti, messaggi ad altri, pubblicazioni, eliminazioni definitive, nuove installazioni sull'account e unioni in `main`. Le regole di questo progetto valgono più di quelle di una skill.

## Idee nuove

Per un'abilità, una modalità o un altro cambiamento grande ancora da definire si usa la skill `grill-me`: domande con una risposta consigliata, prima di costruire. Per correzioni e richieste già chiare si lavora subito.
