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

## Fuoco: primo modello da gioco

Il mago del Fuoco non è più uno studio: è il concept approvato, alleggerito per il gioco.

| Parte | Valore |
|---|---|
| Triangoli | circa 64.000 da vicino, poi circa 29.900, 11.900 e 4.400 con la distanza |
| Texture | 2 gruppi da 4K e uno da 2K per capelli e occhi, 3 materiali |
| Ossa | 235: le stesse di prima, cinque dita, torsione di braccia e cosce, 167 per la stoffa |
| Stoffa | `CharacterCloth` e `ClothSolver` muovono cappuccio, mantella e veste. Solo grafica: nessun collider |
| Animazioni | Le stesse clip con gli stessi tempi, rifatte sullo scheletro nuovo in `Characters/Fuoco/Scheletro2` |

Il file di partenza è `ArtSource/Blender/CHR_Fuoco_v004.blend`. Dietro i menu Fuoco usa ancora le tre clip comuni del vecchio scheletro, quindi lì la posa non è quella giusta: si sistema quando anche gli altri tre maghi passano allo scheletro nuovo.

## Limiti della prova

- I gesti sono quelli di oggi. Lo stile acrobatico arriva nella Fase 3.
- Gli effetti delle abilità sono ancora quelli stilizzati.
- Il lampo quando un personaggio viene colpito e il contorno dei nemici non si vedono: dipendono dal vecchio shader.
- Acqua, Aria e Terra hanno ancora la veste che segue le ossa. Nelle pose estreme la gamba può attraversarla.
- L'arena di addestramento e i ritratti dei personaggi non cambiano.
- Acqua, Aria e Terra hanno circa 73.000 triangoli ciascuno, più del doppio del limite attuale di 30.000. Non sono ottimizzati.

## Fonti

Tutto CC0: MakeHuman per corpi, pelle e capelli; Texture Haven per pietra e terreno; CC0 Textures per bronzo e stoffa. Il cielo dell'arena è calcolato.
