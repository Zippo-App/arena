# Pipeline degli asset: Meshy, Blender, Unity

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
| `VID` | Video anteprima del Roster | `Previews` |
| `TEX` | Texture | accanto al modello |

Le texture finiscono con la mappa: `_BaseColor`, `_Normal`, `_Metallic`, `_Roughness`, `_Mask`, `_Emission`.

## Versioni

- **Sorgenti in `ArtSource/`: con versione.** `CHR_Terra_v001.glb`, `CHR_Terra_v002.blend`. Una versione salvata non si sovrascrive.
- **File in `Assets/`: senza versione.** `CHR_Terra.fbx` viene sostituito a ogni export. Il file `.meta` resta lo stesso, quindi prefab e scene continuano a funzionare.

## Passaggi

1. **Meshy.** Genera il modello e salvalo in `ArtSource/Meshy/` come `CHR_Terra_v001.glb`.
2. **Registro.** Aggiungi una voce in `Tools/Meshy/generations.json`.
3. **Blender, importazione.** Porta il modello all'altezza corretta, mette l'origine a terra tra i piedi e crea un `.blend` con la versione successiva:

   ```bash
   blender -b --factory-startup -P Tools/Blender/arena_pipeline.py -- import --source ArtSource/Meshy/CHR_Terra_v001.glb
   ```

4. **Blender, rifinitura.** Pulizia, rig e animazioni nel `.blend`.
5. **Blender, export.** Controlla triangoli, altezza e rig, poi scrive l'FBX nella cartella giusta. Se un controllo fallisce non esporta nulla:

   ```bash
   blender -b ArtSource/Blender/CHR_Terra_v001.blend -P Tools/Blender/arena_pipeline.py -- export
   ```

6. **Unity.** Al primo import applica da solo rig Humanoid, tipo di texture e materiali, e segnala i nomi non conformi.

Altezza e triangoli massimi si cambiano in `Tools/Blender/pipeline_config.json`.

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
