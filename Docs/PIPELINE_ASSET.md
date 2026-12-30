# Pipeline degli asset: Meshy, Blender, Unity

L'aspetto di ogni asset nuovo segue l'[Art Bible](../ART_BIBLE.md).

## Nomi

`CATEGORIA_Soggetto_Parte`, con soggetto e parte in PascalCase e senza accenti.

| Prefisso | Contenuto | Cartella in `Art/` |
|---|---|---|
| `CHR` | Personaggi | `Characters/<Soggetto>` |
| `ANM` | Animazioni | `Characters/<Soggetto>` |
| `ENV` | Arene | `Arenas` |
| `PRP` | Oggetti di scena | `Props` |
| `VFX` | Effetti e proiettili | `VFX` |
| `POR` | Ritratti | `Portraits` |
| `ICN` | Icone | `Icons` |
| `VID` | Video anteprima del Roster | `Assets/StreamingAssets/Previews`, fuori da `Art` |
| `TEX` | Texture | accanto al modello |
| `SFX` | Effetti sonori | `Audio/SFX`, fuori da `Art` |
| `MUS` | Musica | `Audio/Music`, fuori da `Art` |

Le texture finiscono con la mappa: `_BaseColor`, `_Normal`, `_Metallic`, `_Roughness`, `_Mask`, `_Occlusion`, `_Height`, `_Emission`.

## Versioni

- **Sorgenti in `ArtSource/`: con versione.** `CHR_Terra_v001.glb`, `CHR_Terra_v002.blend`. Una versione salvata non si sovrascrive.
- **File in `Assets/`: senza versione.** `CHR_Terra.fbx` viene sostituito a ogni export. Il file `.meta` resta lo stesso, quindi prefab e scene continuano a funzionare.

## Passaggi

1. **Meshy.** Genera il modello e salvalo in `ArtSource/Meshy/` come `CHR_Terra_v001.glb`.
2. **Registro.** Aggiungi una voce in `Tools/Meshy/generations.json`.
   Se il modello ha troppi triangoli, prima di Blender si alleggerisce con [meshoptimizer](STRUMENTI_GRAFICI.md#meshoptimizer).

3. **Blender, importazione.** Porta il modello all'altezza corretta, mette l'origine a terra tra i piedi e crea un `.blend` con la versione successiva:

   ```bash
   blender -b --factory-startup -P Tools/Blender/arena_pipeline.py -- import --source ArtSource/Meshy/CHR_Terra_v001.glb
   ```

4. **Blender, rifinitura.** Pulizia, rig e animazioni nel `.blend`.
5. **Blender, export.** Controlla triangoli, altezza e rig, poi scrive l'FBX nella cartella giusta. Se un controllo fallisce non esporta nulla:

   ```bash
   blender -b ArtSource/Blender/CHR_Terra_v001.blend -P Tools/Blender/arena_pipeline.py -- export
   ```

6. **Unity.** Al primo import applica da solo tipo di rig, animazioni e texture, e segnala i nomi non conformi. I materiali si fanno a mano, accanto al modello.

I file `.meta` devono contenere le impostazioni complete. Con il solo `guid` Unity li legge come una versione vecchissima e importa immagini e modelli in modo sbagliato.

Altezza e triangoli massimi si cambiano in `Tools/Blender/pipeline_config.json`.

## Personaggi

- **Quattro maghi.** I sorgenti sono `ArtSource/Blender/CHR_<Mago>_v004.blend`. Sono alti 1,80 m senza cappuccio, uguali per collider e regole. Limite: 80.000 triangoli da vicino, 4 livelli di dettaglio, 3 materiali, due gruppi di texture 4K.
- **Scheletro.** Le ossa `mixamorig:` di prima, più cinque dita, torsione di braccia e cosce e ossa `Cloth_*` per la stoffa.
- **Stoffa.** `CharacterCloth` e `ClothSolver` muovono cappuccio, mantella e veste dopo le animazioni. È solo grafica: nessun collider, nessun effetto sui colpi. Quando una gamba quasi ferma finisce davanti alla veste, la stoffa le torna sopra.
- **Costo.** Con sei maghi in campo il disegno non deve costare più che con i modelli di prima. La deformazione dei corpi è fatta dalla scheda video (`GPU Skinning`), e il livello più dettagliato si usa solo da vicino.
- **Rig Generic.** Le animazioni trovano le ossa per nome. I nomi `mixamorig:` e l'oggetto `Rig` non vanno cambiati.
- **Animazioni.** Un file per animazione, `ANM_<Soggetto>_<Gesto>.fbx`. `ANM_Comune_*` vale per tutti. Nei gesti di attacco il colpo sta al 40% della durata.
- **Clip per mago.** Sono in `Characters/<Mago>/Scheletro2`, rifatte sulle sue proporzioni con gli stessi tempi e gesti. Le clip dietro i menu sono in `menu`, in fondo a `MOT_<Mago>`: il gioco sceglie quella con lo stesso nome della clip comune.
- **Effetti dalle mani.** Con `startsFromPalms` in `MOT_<Mago>` un proiettile si vede uscire dal palmo più avanti e raggiunge la sua traiettoria entro 3 m. Mira e colpi partono sempre da `Muzzle`. La Terra lo tiene spento: comanda la roccia, non la crea.
- **Clip dei personaggi.** Si generano tutte con `Tools/Blender/animazioni.py`, dai movimenti in `ArtSource/Meshy/ANM_Libreria_v001.npz`. L'osso `HeadTop_End` non muove la pelle: contiene la rotazione dei fianchi, che serve a tenere il busto verso il mirino. Quali clip usa un personaggio si sceglie in `MOT_<Nome>`.
- **Controllo delle clip.** `Tools/Blender/misura_animazioni.py` misura piedi, direzione e ossa di ogni `.fbx` e segnala i fotogrammi da guardare.
- **Materiali.** Shader `Arena/Mago`: i passaggi di `Universal Render Pipeline/Lit`, più il lampo quando viene colpito e il contorno dei nemici. Contorno e lampo sono passaggi spenti nei materiali: li accendono `EnemyOutlines` e `HitFlash`, in copie dei materiali. Il manichino usa ancora `Arena/Toon`

### Aggiungere un elemento

1. Parti da un concept approvato, coerente con [ART_BIBLE.md](../ART_BIBLE.md).
2. Costruisci corpo, vesti e pesi sullo scheletro di `CHR_Terra_v004.blend`, poi esporta modello e clip.
3. In Unity duplica il prefab `CHR_Terra`, assegna il nuovo modello e i materiali, poi collegalo a `modelPrefab` nei dati del personaggio.

## Effetti e arena

- I colori sono nei vertici, senza texture. L'alfa del colore indica quanto la superficie brilla.
- **Arena:** shader `Arena/Flat`. `_Wear` regola graffi e macchie. Le piante hanno il loro materiale, con `_Wear` a 0.
- **Effetti:** shader `Arena/Effect`. La coordinata UV y sceglie la materia: 0 roccia, 0,5 fumo, 1 fuoco. La x è l'altezza nella fiamma o la quantità di vene accese.
- **Fuoco realistico:** i fotogrammi vengono da una simulazione, `Tools/Texture/fiamme.py`, e il colore lo dà `ArenaHeat` in `ArenaFire.hlsl`. Ci sono tre shader:
  - `Arena/FireCards` per le fiamme che restano e per i proiettili: molti cartelli in una sola mesh, da `Tools/Blender/fiamme.py`.
  - `Arena/FireParticles` per esplosioni, scie e scintille, con il componente `EffectFlames`.
  - `Arena/Scorch` per il terreno bruciato. Il suo bordo è quello vero dell'area.
- **Acqua realistica:** il colore lo dà `ArenaWaterColor` in `ArenaWater.hlsl`, che piega ciò che c'è dietro. Per questo in `URP_Desktop` è attiva la Opaque Texture. Ci sono due shader:
  - `Arena/WaterSurface` per onde, colonne, fruste e bolle. Le forme vengono da `Tools/Blender/onde.py`: la versione valida è `VFX_FormeAcqua_v003.blend`.
  - `Arena/WaterParticles` per gli spruzzi, con il componente `EffectFlames`. I fotogrammi vengono da `Tools/Texture/acqua.py`.
- **Vento realistico:** l'aria non si vede, si vedono la polvere e la foschia che trasporta. La luce la dà `ArenaWind.hlsl`. Ci sono due shader:
  - `Arena/WindSurface` per vortici, colpi, fendenti e fili d'aria. Le forme vengono da `Tools/Blender/correnti.py`: la versione valida è `VFX_FormeAria_v006.blend`.
  - `Arena/WindParticles` per polvere e foglie, con il componente `EffectFlames`. I fotogrammi e la corrente vengono da `Tools/Texture/vento.py`.
- **Roccia realistica:** `Arena/Rock` usa le texture della roccia dell'arena, con poche crepe d'ambra dove il colore dei vertici le permette. Le forme vengono da `Tools/Blender/rocce.py`: la versione valida è `VFX_FormeTerra_v007.blend`. Le rocce salgono da sotto terra con `startOffset` di `EffectMotion`, così non si deformano. Le schegge sono di `EffectParticles`.
- Le forme si generano con gli script in `Tools/Blender`: `effetti.py`, `arena_elementale.py`, `arena_addestramento.py` e `manichino.py`. I comandi sono in testa a ogni file. Muri, piante e ripari in comune stanno in `scenografia.py`, acqua, stoffe, cavi e uccelli in `dettagli.py`.
- **Blocchi:** l'export di un `ENV` taglia l'arena in quadrati da 12 m e li scrive anche nella scena `ARN` corrispondente. Nel `.blend` gli oggetti restano interi. Se ne occupa `Tools/Blender/blocchi.py`.
- **Costo:** negli shader i segni casuali si leggono con `ArenaNoise`, dalla texture di `NoiseField`. Non vanno ricalcolati per ogni pixel.
- L'arena si vede ma non ferma nessuno: i muri veri sono i collider della scena. Spostando un riparo vanno cambiati entrambi. Per `ARN_Addestramento` le misure sono nel `.json` scritto insieme al `.blend`.

### Antiche Rovine

| Mappa | Modello | Misure | Scena |
|---|---|---|---|
| Squadre | `ENV_Rovine_v001.blend` | `ENV_Rovine_v001.json` | `ARN_Elementale` |
| Sei porte | `ENV_RovinePorte_v001.blend` | `ENV_RovinePorte_v001.json` | `ARN_RovinePorte` |

- **Misure:** il `.json` contiene collider, punti di partenza e fiamme, nelle coordinate della scena.
- **Oggetti `COL_*`:** sono le collisioni di colline, terreno, ponti e testa. Non si vedono.
- **Materiali:** `ENV_Rovine_*`, comuni alle due mappe. Usano `Universal Render Pipeline/Lit`, tranne acqua (`Arena/River`), cascata (`Arena/Fall`) e fuoco (`Arena/Flame`).
- **Modalità:** ogni `ARN_` elenca in `modes` quelle per cui è fatto. Vuoto vuol dire tutte.
- **BOT:** la strada la trova `WalkableGround`, che legge i collider all'inizio della partita. Non c'è nulla da rigenerare.
- **Dopo una modifica:** nessuna pietra sospesa, nessun punto in cui si resta incastrati, nessuna visuale diretta tra due partenze.
- `ENV_Elementale` è l'arena precedente. Il modello non è più in `Assets/`: resta il sorgente `ArtSource/Blender/ENV_Elementale_v005.blend`. I suoi materiali servono ancora ad `ARN_Addestramento`.

## Icone e suoni

- **Icone delle abilità:** le disegna `Tools/UI/icone.py`. Ogni abilità ha la sua, collegata in `icon`.
- **Suoni e musica:** li genera `Tools/Audio/suoni.py`, senza campioni di terzi. Più versioni dello stesso suono finiscono con `_1`, `_2`, `_3` e il gioco le alterna.
- **Prove veloci di un suono:** Earshot, descritto in [STRUMENTI_GRAFICI.md](STRUMENTI_GRAFICI.md#earshot).
- Un suono registrato si può mettere al posto di uno generato: stesso nome file, stesso `.meta`.

## Registro Meshy

Ogni elemento di `generations` ha questi campi:

```json
{
  "asset": "CHR_Terra",
  "version": 1,
  "task_id": "id del task Meshy",
  "date": "2026-12-24",
  "kind": "text_to_3d",
  "model": "modello Meshy usato",
  "prompt": "testo usato",
  "file": "ArtSource/Meshy/CHR_Terra_v001.glb",
  "notes": ""
}
```

Chiavi API e altri segreti non vanno mai nel repository.
