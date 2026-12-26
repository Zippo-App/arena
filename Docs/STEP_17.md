# Step 17 - Più leggero e versione 1.0.0

Aspetto e regole non cambiano. Le novità della 1.0.0 per chi gioca sono in [NOTE_1.0.0.md](NOTE_1.0.0.md), quelle tecniche nello [Step 16](STEP_16.md).

## Che cosa è più leggero

| Dove | Prima | Ora |
|---|---|---|
| Video del Roster | 40 video, 91 MB | 46 MB, stessa risoluzione e stessi fotogrammi |
| Effetti di stato | A ogni domanda "è stordito?" di chi è ospite si ricostruiva l'elenco di tutti gli effetti | Si cerca direttamente quello giusto |
| Partita, BOT e HUD | Liste e testi creati di nuovo a ogni fotogramma | Si creano solo quando qualcosa cambia, quindi meno pause per liberare memoria |
| Texture dei personaggi | Sempre lette a 2048 pixel, anche da lontano | Versioni più piccole per la distanza (mipmap): meno lavoro per la scheda video e meno sfarfallio |
| Particelle degli effetti | Ogni pezzo proiettava un'ombra | Nessuna ombra |
| Roster aperto | L'arena veniva disegnata anche se coperta | Non viene disegnata |
| Immagini delle arene nel caricamento | Non compresse | Compresse in alta qualità |

Le mipmap occupano circa un terzo di memoria in più per le sole texture dei personaggi.

I video nuovi vanno compressi allo stesso modo:

```bash
ffmpeg -i originale.mp4 -c:v libx264 -preset slow -crf 24 -pix_fmt yuv420p -an -movflags +faststart VID_Nome.mp4
```

## Che cosa non è stato toccato

- **Musica:** resta in memoria, perché i suoi strati devono partire insieme.
- **IL2CPP:** potrebbe alleggerire il processore, ma chiede un modulo in più di Unity e una prova completa del gioco.
- **Personaggi animati dalla scheda video:** va misurato in Unity prima di deciderlo.

Per scegliere il prossimo passo serve la riga `[Arena] Statistiche della partita` di `Player.log`, scritta alla fine di ogni partita.

## Verifiche

- 223 test su 237 superati fuori da Unity, con gli stessi limiti di prima. I 14 rimasti richiedono parti di Unity che lì mancano.
- Video confrontati con gli originali: somiglianza (SSIM) tra 0,978 e 0,99.
- Il guadagno in fps non è stato misurato: serve il gioco aperto su un PC.

## Pubblicare la 1.0.0

Prima della release:

- [ ] Aperto il progetto in Unity e aspettata la reimportazione, nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] Friends attivo per il progetto su [dashboard.unity3d.com/friends](https://dashboard.unity3d.com/friends)
- [ ] `Packages/packages-lock.json` aggiornato da Unity e salvato nel repository
- [ ] I personaggi si vedono bene da vicino e da lontano
- [ ] Chiudendo il Roster l'arena torna subito, dalla Home e dall'addestramento
- [ ] **Arena > Crea build Windows** crea `Builds/Arena2.0-v1.0.0-Windows.zip`
- [ ] Estratto lo zip in una cartella nuova, `Arena2.0.exe` apre il gioco e la Home mostra 1.0.0
- [ ] Partita completa tra due PC, una volta con l'invito e una con il codice
- [ ] Pull request unita a `main`

Poi, su [releases/new](https://github.com/Zippo-App/arena/releases/new):

1. Tag `v1.0.0` su `main`, titolo `Arena 2.0 v1.0.0`.
2. Testo: quello di [NOTE_1.0.0.md](NOTE_1.0.0.md).
3. Allega lo zip senza cambiargli nome.
4. Lascia attivo **Set as the latest release** e pubblica.

Appena pubblicata arriva a tutti. Subito dopo va aperta una copia della 0.9.4: deve passare alla 1.0.0 da sola.

Se qualcosa non va, togli la release da "latest" o cancellala: chi non ha ancora aggiornato resta alla versione di prima. Chi ha già aggiornato riceve la correzione solo con un numero più alto, per esempio `v1.0.1`.
