# Arena 2.0: istruzioni per Claude

Le regole del progetto sono nei documenti elencati in [README.md](README.md). Prima di toccare la grafica si leggono [STILE.md](Docs/STILE.md) e [PIPELINE_ASSET.md](Docs/PIPELINE_ASSET.md).

## Strumenti grafici

Effekseer, meshoptimizer e Material Maker sono a disposizione: si aprono, si usano e si modificano quando servono al lavoro, senza aspettare che vengano nominati.

```bash
python3 Tools/strumenti.py
```

Scarica ciò che manca e stampa i percorsi da usare. Su Windows il comando è `python`. L'uso di ogni strumento è in [STRUMENTI_GRAFICI.md](Docs/STRUMENTI_GRAFICI.md).

| Serve | Strumento | Su Linux, senza il PC |
|---|---|---|
| Creare o cambiare una texture | `.ptex` in `ArtSource/Textures/`, poi `Tools/Texture/material_maker.py` | Sì |
| Togliere triangoli a un `.glb` | `Tools/Meshy/alleggerisci.py` | Sì |
| Leggere un effetto particellare | `Tools/Effekseer/effetti.py list` | Sì |
| Cambiare un effetto particellare | `Tools/Effekseer/effetti.py set` | No, l'editor esiste solo per Windows |
| Controllare le animazioni con dati misurati | skill `blender-motion-state-inspection`, `Tools/Blender/misura_animazioni.py` | Sì |
| Vedere il risultato nel gioco | Unity | No |

- I `.glb` e le immagini sono in Git LFS: se un file risulta di poche righe, `git lfs pull -I <percorso>`.
- Le prove si fanno in una copia del progetto. Nel gioco entra solo ciò che è stato chiesto.
- Il codice degli strumenti si può leggere e cambiare: i repository sono [Effekseer](https://github.com/effekseer/Effekseer), [meshoptimizer](https://github.com/zeux/meshoptimizer) e [Material Maker](https://github.com/RodZill4/material-maker). Il plugin di Effekseer per Unity è già in `Packages/org.effekseer.effekseerforunity`.

## Idee nuove

Per un'abilità, una modalità o un altro cambiamento grande ancora da definire si usa la skill `grill-me`: domande con una risposta consigliata, prima di costruire. Per correzioni e richieste già chiare si lavora subito.
