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
| Arena | Città Abbandonata, fantascientifica | **Antiche Rovine**, rifatta da zero: pianta, modelli, texture e cielo nuovi |
| Mappe | Una per tutte le modalità | `ARN_Elementale` per 1v1, 2v2 e 3v3, `ARN_RovinePorte` con sei ingressi per il tutti contro tutti |
| Pianta | Cerchio di 48 m | Cerchio di 60 m, identico dai due lati opposti |
| Ripari | 18 | Quattro coppie opposte (colonne cadute, muri ad angolo, monconi, obelischi) e un colosso caduto al centro |
| Alture | Due strade a 3,4 m | Due terrazze a 2,4 m davanti a portali scavati nella montagna, con tre rampe ciascuna, e due colline a 1,7 m |
| Confine | Mura della città | Parete di roccia e montagne alte fino a 108 m |
| Luce | Sole alto | Sole a 27 gradi, cielo al tramonto, foschia calda |

Abilità e statistiche non cambiano. Le animazioni hanno gli stessi tempi e gesti: cambiano solo le gambe, con la suola a terra e il ginocchio che piega dritto. Nel codice cambia solo il salto: parte anche nei brevi distacchi dal suolo in discesa. Collider e sei punti di partenza sono nuovi e seguono la nuova pianta. Restano uguali l'identificativo dell'arena e il nome della scena.

## I quattro modelli da gioco

I maghi non sono più studi: sono i concept approvati, alleggeriti per il gioco.

| Parte | Valore |
|---|---|
| Triangoli da vicino | Fuoco 63.900, Acqua 64.400, Aria 64.800, Terra 69.500 |
| Triangoli da lontano | circa 30.000, 12.000 e 4.500 con la distanza |
| Texture | 2 gruppi da 4K e uno da 2K per capelli e occhi, 3 materiali per mago |
| Ossa | da 235 a 239: le stesse di prima, cinque dita, torsione di braccia e cosce, il resto per la stoffa |
| Stoffa | `CharacterCloth` e `ClothSolver` muovono cappuccio, mantella e veste. Solo grafica: nessun collider |
| Animazioni | Le stesse clip con gli stessi tempi, rifatte sulle proporzioni di ogni mago in `Characters/<Mago>/Scheletro2` |

I file di partenza sono `ArtSource/Blender/CHR_<Mago>_v004.blend`. Le clip dietro i menu sono in fondo ai dati dei movimenti (`MOT_<Mago>`): il gioco sceglie quella con lo stesso nome della clip comune.

Quando una gamba finisce davanti alla sua veste, la stoffa le torna sopra (`Limb` in `ClothSolver`). Vale solo davanti e a gambe quasi ferme: in corsa la gamba esce ed entra dagli spacchi, e dietro il tallone passa sotto l'orlo. I tre posti dietro i menu (`Boot.unity`) sono sul terreno di Antiche Rovine: nell'arena nuova non c'è un bordo su cui sedersi, quindi il secondo mago sta in guardia.

## Limiti della prova

- I gesti sono quelli di oggi. Lo stile acrobatico arriva nella Fase 3.
- Gli effetti delle abilità sono ancora quelli stilizzati.
- Il lampo quando un personaggio viene colpito e il contorno dei nemici non si vedono: dipendono dal vecchio shader.
- Nell'attacco pesante e nel salto qualcosa può ancora attraversare la mantella per un attimo. Nella schivata l'orlo della veste tocca il terreno.
- L'arena di addestramento e i ritratti dei personaggi non cambiano.
- I maghi superano il limite di 30.000 triangoli scritto in `pipeline_config.json`: il limite nuovo è quello dell'Art Bible.

## Fonti

Tutto CC0: MakeHuman per corpi, pelle e capelli; Texture Haven per pietra e terreno; CC0 Textures per bronzo e stoffa. Il cielo dell'arena è calcolato.
