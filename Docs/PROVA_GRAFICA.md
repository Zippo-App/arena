# Prova della grafica realistica

Branch `claude/test-grafica-realistica`. Serve per giudicare la direzione artistica dentro Unity. **Non va unito a `main`**: maghi e arena sono studi, non asset finali.

## Come provarla

1. Chiudi Unity.
2. Scarica il branch con Git LFS:

   ```
   git fetch origin
   git switch claude/test-grafica-realistica
   git lfs pull
   ```

3. Apri il progetto con Unity 6000.7.1f1. La prima apertura importa i nuovi file e richiede qualche minuto.
4. Esegui `Arena > Valida dati` e controlla che la Console non mostri errori.
5. Apri `Assets/_Arena/Scenes/Boot.unity`, premi Play e avvia una partita nelle Antiche Rovine.

Per tornare indietro: `git switch main`.

## Che cosa guardare

- La luce del tramonto e le ombre lunghe: si leggono bene i nemici?
- La pietra vicino alla camera e la parete di montagna: si capisce che non si passa?
- I ripari rimasti: sono abbastanza?
- Le mani in attacco: le dita si piegano in modo naturale?
- I maghi in corsa, in attacco e in volo: la veste segue le gambe?
- Il contrasto fra i personaggi e lo sfondo neutro.

## Che cosa cambia

| Parte | Prima | Nella prova |
|---|---|---|
| Quattro personaggi | Modelli stilizzati | Maghi incappucciati con pelle, stoffa, cuoio e metallo |
| Materiali | `Arena/Toon`, `Arena/Flat` | `Universal Render Pipeline/Lit` con colore, normali e maschera |
| Arena | Città Abbandonata, fantascientifica | **Antiche Rovine**: resti di un tempio in una conca fra le montagne |
| Ripari | 18 | 12: tolti due blocchi bassi, due muretti e due bracieri, a coppie opposte |
| Ponti | Una rampa ciascuno, al centro | Due rampe ciascuno: la seconda sale di fianco, vicino alla parete |
| Confine | Mura della città | Parete di roccia sullo stesso cerchio di 48 m |
| Luce | Sole alto | Sole a 24 gradi, cielo fotografico, foschia calda |

Codice, abilità, statistiche, animazioni, scheletro e punti di partenza non cambiano. Dei 103 collider, 10 erano dei ripari tolti e 2 balaustre sono più corte; 4 sono nuovi, per le due rampe laterali dei ponti. Gli altri 91 sono identici.

## Limiti della prova

- La prima versione è stata provata in Unity 6000.7.1f1. L'arena con le montagne va ancora aperta nell'editor.
- Le animazioni sono quelle di oggi. Lo stile acrobatico arriva nella Fase 3.
- Gli effetti delle abilità sono ancora quelli stilizzati.
- Il lampo quando un personaggio viene colpito e il contorno dei nemici non si vedono: dipendono dal vecchio shader.
- La veste segue le ossa e non è simulata. Nelle pose estreme la gamba può attraversarla.
- L'arena di addestramento e i ritratti dei personaggi non cambiano.
- I maghi hanno circa 73.000 triangoli ciascuno, più del doppio del limite attuale di 30.000. Non sono ottimizzati.

## Fonti

Tutto CC0: MakeHuman per corpi, pelle e capelli; Texture Haven per pietra e terreno; CC0 Textures per bronzo e stoffa; HDRI Haven per il cielo.
