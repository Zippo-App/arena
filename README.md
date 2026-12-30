# Arena 2.0

Arena PvP 3D elementale, visuale over-the-shoulder, distanza di ingaggio 12–28 m. Solo build desktop native: WebGL non è supportato.

**Stato:** versione 1.1.0, con la grafica nuova, l'arena Antiche Rovine e la Fatica dello [Step 19](Docs/STEP_19.md), con i round dello [Step 18](Docs/STEP_18.md), con amici, launcher, statistiche del PC e ritocchi ai menu dello [Step 16](Docs/STEP_16.md), le prestazioni degli [Step 14](Docs/STEP_14.md) e [17](Docs/STEP_17.md) e i colpi alla testa e i modelli nuovi dello [Step 15](Docs/STEP_15.md). I sei step sono completi, più luci, suoni e impatto dello [Step 7](Docs/STEP_07.md), animazioni e arena dello [Step 8](Docs/STEP_08.md) e nuove abilità dello [Step 10](Docs/STEP_10.md). Terra, Fuoco, [Aria](Docs/STEP_11.md) e [Acqua](Docs/STEP_12.md) sono giocabili. Si gioca online invitando gli amici o con il codice stanza, contro avversari simulati o nell'area di addestramento.

## Requisiti

- Unity **6000.7.1f1 LTS** con il modulo *Windows Build Support*
- Git con **Git LFS**
- Un progetto Unity Cloud collegato, solo per il gioco online: vedi [Step 4B](Docs/STEP_04B.md)
- Blender 5.3 o successivo, solo per la pipeline degli asset

## Primo avvio

```bash
git lfs install
git clone https://github.com/Zippo-App/arena.git
```

1. In Unity Hub scegli **Add > Add project from disk** e seleziona la cartella `arena`.
2. Aperto il progetto, lancia **Arena > Configura progetto desktop**.
3. Lancia **Arena > Valida dati**: devono risultare 0 errori.
4. Apri `Assets/_Arena/Scenes/Boot.unity` e premi **Play**.

## Documentazione

- [Architettura](Docs/ARCHITETTURA.md): moduli, dati e come aggiungere contenuti
- [Art Bible](ART_BIBLE.md): la nuova direzione artistica, realistica, che guida ogni nuova grafica
- [Regole di stile](Docs/STILE.md): lo stile della versione attuale, in via di sostituzione
- [Pipeline degli asset](Docs/PIPELINE_ASSET.md): Meshy, Blender, Unity, nomi e versioni
- [Strumenti grafici](Docs/STRUMENTI_GRAFICI.md): Effekseer, meshoptimizer, Material Maker ed Earshot
- [Step 1](Docs/STEP_01.md): cosa contiene, come verificarlo, valori da confermare
- [Step 2](Docs/STEP_02.md): menu, lobby, blind pick e caricamento
- [Step 3](Docs/STEP_03.md): Roster e Impostazioni
- [Step 4A](Docs/STEP_04A.md): combattimento contro avversari simulati
- [Step 4B](Docs/STEP_04B.md): online con codice stanza e collegamento a Unity Cloud
- [Step 5](Docs/STEP_05.md): Terra e Fuoco completi, arena e video del Roster
- [Step 6](Docs/STEP_06.md): addestramento, menu di prova e build Windows
- [Step 7](Docs/STEP_07.md): luci, suoni, impatto, nuova interfaccia e lancio delle strutture
- [Step 8](Docs/STEP_08.md): animazioni, arena e Detonazione
- [Step 9](Docs/STEP_09.md): primo sistema di aggiornamento, sostituito nello Step 16
- [Step 10](Docs/STEP_10.md): nuove abilità di Terra e Fuoco, video del Roster
- [Step 11](Docs/STEP_11.md): Aria
- [Step 12](Docs/STEP_12.md): Acqua
- [Step 13](Docs/STEP_13.md): versione 0.9.3
- [Step 14](Docs/STEP_14.md): prestazioni e livelli di qualità
- [Step 15](Docs/STEP_15.md): colpi alla testa, nemici più leggibili, modelli nuovi, versione 0.9.4
- [Step 16](Docs/STEP_16.md): amici, launcher, statistiche del PC e come pubblicare un aggiornamento
- [Step 17](Docs/STEP_17.md): gioco più leggero e pubblicazione della versione 1.0.0
- [Step 18](Docs/STEP_18.md): round, formati Bo1, Bo3, Bo5 e Infinita, tempo limite
- [Step 19](Docs/STEP_19.md): Vita ribilanciata, combo per personaggio, nuovo recupero della Fatica
