# Step 1: fondamenta, GitHub/LFS e dati

## Contenuto

- Progetto Unity 6 desktop con URP, `.gitignore` e Git LFS
- `Arena.Core`: comandi di combattimento, bus degli eventi, report di validazione
- `Arena.Data`: `FatigueRuleset`, `ComboRuleset`, `CharacterData`, `AbilityData`, `ElementData`, `StatusEffectData`, `ArenaData`, `ModeData`, `SettingsData`, `GameCatalog`
- 34 asset già compilati: regole, Terra, Fuoco, 2 arene, 4 modalità, impostazioni
- Menu **Arena** con configurazione del progetto e validazione dei dati
- Script Blender di importazione ed export, registro Meshy

Lo step contiene i dati, non la logica: Fatica, combo e Burnout iniziano a funzionare in gioco nello Step 4.

## Definition of Done

In Unity Editor:

- [ ] Il progetto si apre con la Console senza errori
- [ ] **Arena > Configura progetto desktop** termina senza errori e crea `Assets/_Arena/Rendering`
- [ ] **Arena > Valida dati** riporta **0 errori**. I 42 avvisi sono normali: indicano modelli, video, ritratti e descrizioni che arrivano negli step successivi
- [ ] **Window > General > Test Runner > EditMode > Run All**: 17 test superati
- [ ] In **File > Build Profiles** la piattaforma attiva è Windows

La build desktop si verifica dallo Step 2, quando esiste la prima scena.

## Commit e push

Dopo la verifica, Unity avrà creato alcuni file di configurazione da salvare:

```bash
git pull
git add Assets Packages ProjectSettings
git status
git commit -m "Step 1: configurazione generata da Unity"
git push
```

Per controllare che i file pesanti passino da LFS: `git lfs ls-files`.

## Valori da confermare

La specifica non li definisce, o li descrive in due modi. Si cambiano tutti negli asset, senza toccare il codice.

| Valore | Scelta attuale | Dove |
|---|---|---|
| Fatica durante il Burnout | Resta a 100 e va a 0 alla fine dei 3 s. L'alternativa è la discesa graduale nei 3 s | `RUL_Fatigue` |
| Rallentamento in Burnout | 60% della velocità normale | `RUL_Fatigue` |
| Costo dell'E usata come cancel | 12, come E normale | `RUL_Fatigue` |
| Tutti contro tutti | Da 3 a 6 giocatori | `MOD_TuttiControTutti` |
| Varianti di E | MS-MS-MS: Eruzione, Combustione. MD-MD-MS: Catapulta, Muro di Fuoco. MD-MS-MS: Frantuma-Rotta, Vampa di Ritorno | `CHR_Terra`, `CHR_Fuoco` |
| E, F e Q | E: Pilastro Tettonico, Braciere Instabile. F: Bastione Magnetico, Propulsione Inversa. Q: Faglia Tettonica, Pioggia Solare | `CHR_Terra`, `CHR_Fuoco` |
| Limiti di FOV e sensibilità | FOV 60–100, predefinito 75. Sensibilità 0,1–10, predefinita 1 | `SET_Default` |
