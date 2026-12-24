# Arena 2.0

Arena PvP 3D elementale, visuale over-the-shoulder, distanza di ingaggio 12–28 m. Solo build desktop native: WebGL non è supportato.

**Stato:** Step 1 di 6 (fondamenta e dati). Non c'è ancora una scena giocabile.

## Requisiti

- Unity **6000.3 LTS** con il modulo *Windows Build Support*. Il progetto indica la 6000.3.31f1: con un'altra patch 6000.3 accetta il cambio di versione che Unity Hub propone
- Git con **Git LFS**
- Blender 4.2 o successivo, solo per la pipeline degli asset

## Primo avvio

```bash
git lfs install
git clone https://github.com/Zippo-App/arena.git
```

1. In Unity Hub scegli **Add > Add project from disk** e seleziona la cartella `arena`.
2. Aperto il progetto, lancia **Arena > Configura progetto desktop**.
3. Lancia **Arena > Valida dati**: devono risultare 0 errori.

## Documentazione

- [Architettura](Docs/ARCHITETTURA.md): moduli, dati e come aggiungere contenuti
- [Pipeline degli asset](Docs/PIPELINE_ASSET.md): Meshy, Blender, Unity, nomi e versioni
- [Step 1](Docs/STEP_01.md): cosa contiene, come verificarlo, valori da confermare
