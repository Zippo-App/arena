# Art Bible

Riferimento unico per ogni modello, texture, materiale, luce, effetto e animazione di Arena 2.0. Ogni generazione parte da qui.

Dove questo documento e [Docs/STILE.md](Docs/STILE.md) si contraddicono, vale questo. Di STILE.md restano validi suono e interfaccia, finché non vengono rifatti.

## In breve

Maghi combattenti incappucciati, ognuno legato a un elemento, si sfidano al tramonto tra antiche rovine, in un cerchio chiuso dalle montagne. Tutto è realistico e consumato dal tempo. L'unico colore acceso è quello dell'elemento.

| Scelta | Decisione di Zippo |
|---|---|
| Stile | Realistico: pelle, stoffa e metallo credibili da vicino, proporzioni umane vere |
| Mondo | Fantasy elementale antico |
| Personaggi | Maghi combattenti incappucciati, uno per elemento |
| Colore | Ambiente neutro e spento, colore acceso solo su elementi e abilità |
| Luce | Tramonto caldo, ombre lunghe |
| Movimento | Acrobatico e spettacolare |

## Immagini di riferimento

Studi di direzione, non asset finali. Fissano atmosfera, materiali, luce e costume.

| Scena | I quattro maghi | Primo piano |
|---|---|---|
| ![Mago del Fuoco nel tempio](Docs/ArtBible/REF_Scena.png) | ![Fuoco, Acqua, Aria e Terra](Docs/ArtBible/REF_Maghi.png) | ![Volto, stoffa e metallo](Docs/ArtBible/REF_PrimoPiano.png) |

Nell'immagine dei quattro maghi l'Aria crea ancora vortici dai palmi: per l'Aria vale la regola scritta in [Effetti](#effetti).

## Regole che valgono per tutto

1. **Realistico, non fotografico a caso.** Forme, pesi e materiali sono quelli veri. Niente contorni a inchiostro, colori piatti o volumi gonfiati.
2. **Il colore è informazione.** Una macchia satura sullo schermo è sempre un elemento in azione. Se un oggetto di scena attira l'occhio quanto un'abilità, va spento.
3. **Ogni cosa ha una storia d'uso.** Spigoli consumati, sporco nelle cavità, colature, cuciture, polvere sugli orli.
4. **Prima la sagoma.** Il personaggio e la sua azione si riconoscono in controluce, a 28 m, la distanza massima di ingaggio.
5. **La grafica non cambia il gioco.** Capsule, collider, tempi e regole restano quelli attuali.

## Palette

Valori sRGB del colore di base, senza luce. Tolleranza: circa 10%.

### Ambiente e materiali neutri

| Uso | RGB |
|---|---|
| Pietra chiara al sole | 150, 142, 131 |
| Pietra in ombra o bagnata | 92, 86, 80 |
| Terra e polvere | 128, 108, 88 |
| Muschio ed erba secca | 98, 98, 66 |
| Cuoio | 82, 57, 41 |
| Bronzo antico | 122, 95, 65 |
| Ferro | 124, 121, 118 |
| Stendardi, rosso spento | 108, 53, 45 |

La saturazione HSV dei neutri non supera il 50%. Gli stendardi sono l'unica eccezione, e restano scuri.

### Elementi

| Elemento | Colore acceso | RGB | Materia | Tono della veste |
|---|---|---|---|---|
| Fuoco | Rosso arancio | 255, 92, 20 | Fiamma, scintille, braci | Bruno carbone |
| Acqua | Blu e azzurro | 40, 140, 255 | Acqua trasparente, gocce, schiuma | Ardesia |
| Aria | Bianco freddo | 225, 250, 246 | Foschia a spirale, polvere, foglie | Lino chiaro |
| Terra | Ambra e ocra | 240, 160, 50 | Roccia grezza e pesante, massi e detriti; crepe accese rare e sottili | Oliva bruna |

- Giallo, viola e verde restano riservati a Fulmine, Ombra e Veleno.
- Fuoco e Terra sono entrambi caldi: li distingue la materia. Il Fuoco non ha mai parti solide, la Terra non ha mai fiamme.
- La Terra è roccia, non magma: i massi restano scuri e opachi. L'ambra compare solo in poche crepe sottili e mai come superficie accesa.
- I colori di squadra e di nemico restano quelli del gioco e stanno solo in interfaccia e indicatori.

## Personaggi

### Costume comune

Tutti indossano la stessa uniforme da mago combattente, adattata all'elemento:

- **Cappuccio** profondo, unito a una **mantella** corta fino al gomito. Il viso si vede, in penombra.
- **Taglio del cappuccio:** lana spessa in due pannelli, con uno spigolo in cima e un angolo dietro. Comincia da una cucitura alla base del collo, che scende fino alla spilla. La punta sta appena davanti alla fronte, 6-8 cm, e il bordo scende quasi dritto davanti alla guancia. Da fermo tiene questa forma spigolosa.
- **Spilla** di bronzo con la gemma dell'elemento sullo sterno.
- **Corpetto** di cuoio, tracolla, doppia cintura con fibbia, borse.
- **Veste** divisa in tre teli dalla vita a metà polpaccio, aperta davanti e sui lati: le gambe devono poter calciare e saltare.
- **Bracciali** di cuoio con piastra di metallo. Le mani sono nude: sono loro a lanciare.
- **Stivali** alti con cinghie.
- **Orlo ricamato** a filo metallico spento su mantella, veste e cappuccio.

### Cosa cambia per elemento

| Elemento | Sagoma | Dettagli | Carattere |
|---|---|---|---|
| Fuoco | Affondi larghi, teli che sventolano | Orli bruciacchiati, piastre di bronzo, fuliggine sulle mani | Aggressivo, in avanti |
| Acqua | Linee curve, teli pesanti che ricadono | Stoffa scura e umida agli orli, ferro lucidato | Fluido, continuo |
| Aria | La più leggera e staccata da terra | Teli più sottili e lunghi, bronzo chiaro | Sospeso, preciso |
| Terra | La più larga e bassa | Stoffa spessa, ferro, fango secco sugli stivali | Pesante, piantato |

Volti, età e genere delle immagini di riferimento sono esempi. Si confermano sul concept di ogni personaggio, prima del 3D.

### Vincoli tecnici dei personaggi

- Altezza 1,80 m uguale per tutti, misurata in piedi dalla suola alla cima della testa. È la stessa della capsula di gioco, 1,80 m per 0,35 m di raggio, che non cambia.
- Il cappuccio non conta nell'altezza, perché si muove: da fermo poggia sulla testa e aggiunge circa 2 cm. È solo grafica, senza collider di gioco.
- La testa colpibile parte da 1,45 m: collo e mento stanno lì.
- Le mani, durante il lancio, arrivano vicino al punto di uscita dei colpi: 0,35 m a destra, 1,30 m in alto, 0,40 m in avanti.
- Ossa con nomi `mixamorig:` e oggetto `Rig`. Le ossa in più per stoffa e dita si aggiungono, non sostituiscono.
- Il nuovo scheletro ha cinque dita con tre ossa ciascuna e un osso di torsione per avambraccio, braccio e coscia. Oggi le quattro dita lunghe si muovono insieme.

### Mani e gambe

- **Palmo:** guarda la materia che comanda. Fuoco e Acqua tengono il palmo in alto e lo girano in avanti quando lanciano. L'Aria guida le correnti con tutto il gesto: pugno chiuso per il colpo, mano tesa a lama per il taglio. La Terra solleva e afferra.
- **Origine dell'elemento:** vedi la prima regola in "Effetti".
- **Dita:** ogni dito ha una piega diversa, crescente dall'indice al mignolo. Mai dita tutte dritte, parallele o piegate allo stesso modo.
- **Polso:** la rotazione si divide fra avambraccio e mano. Il polso non si strozza e non si piega oltre 70 gradi.
- **Ginocchio:** si piega nella direzione della punta del piede. Mai verso l'interno, mai del tutto teso.
- **Piede:** a terra poggia con tutta la pianta o con l'avampiede. In volo la punta scende.

## Arena

**Antiche Rovine**: un cerchio d'erba e pietra di 45 m di raggio, chiuso da montagne alte. Non appartiene a nessun elemento e nessun lato è favorito.

| Mappa | Modalità | Partenze |
|---|---|---|
| `ARN_Elementale` | 1v1, 2v2, 3v3 | Due grandi portali scavati nella montagna, uno di fronte all'altro |
| `ARN_RovinePorte` | Tutti contro tutti | Sei porte più piccole lungo il bordo |

In lobby si chiamano tutte e due "Antiche Rovine".

- **Acqua:** una cascata entra da nord, il fiume gira in tondo attorno alla piazza centrale ed esce dal lato opposto. Arriva al massimo alle caviglie e si attraversa ovunque. Due ponti lo scavalcano.
- **Centro:** una testa incappucciata, mezza sepolta, guarda la cascata.
- **Ripari:** muri crollati di forme diverse, lontani dal centro e mai a contatto con la montagna. Non sono per forza simmetrici; i portali sì. Nessuna colonna, in piedi o caduta, dentro il cerchio.
- **Visuali:** da una partenza non si vede un'altra partenza guardando dritto davanti a sé.
- **Rovinato dal tempo:** blocchi separati con giunti veri, spigoli mangiati, corsi sfalsati, cime irregolari. Niente di perfetto.
- **Nessuna struttura sospesa:** ogni pietra poggia sul terreno o su un'altra pietra. Ciò che crolla resta a terra in pezzi.
- **Confine:** roccia naturale, senza varchi. Ciò che sta oltre il bordo, cioè colonnati, archi e tempietti sul ciglio, è solo sfondo.
- **Bracieri:** pochi, in nicchie scavate nella roccia, dove mancano muri e colonne.
- **Leggibilità:** la zona di gioco è più pulita del bordo. Ripari e alture hanno spigoli chiari contro il terreno.
- **Movimento:** acqua, fiamme, polvere e foschia. Mai niente che sembri un avversario.
- **Collisioni:** un riparo visibile coincide con quello vero; una decorazione non sembra mai un riparo.

L'area di addestramento non è ancora stata rifatta: userà lo stesso kit, più semplice.

## Materiali

Tutto usa il flusso PBR metallico di URP.

| Materiale | Metallico | Ruvidità | Note |
|---|---|---|---|
| Pelle | 0 | 0,38-0,58 | Pori, luce che filtra su orecchie e naso, più lucida su fronte e labbra |
| Stoffa della veste | 0 | 0,85-0,95 | Trama visibile da vicino, bordo morbido alla luce, pieghe nella normal map |
| Cuoio | 0 | 0,45-0,70 | Grana, spigoli schiariti, pieghe ai punti di flessione |
| Bronzo | 1 | 0,35-0,55 | Ammaccature, spigoli lucidi, incavi scuri. Mai oro brillante |
| Ferro | 1 | 0,35-0,55 | Graffi nella direzione d'uso |
| Pietra | 0 | 0,75-0,95 | Fotografia o scansione come base, mai un colore uniforme |

- **Mappe:** `_BaseColor`, `_Normal`, `_Mask` (metallico, occlusione, dettaglio, levigatezza) ed `_Emission` solo dove serve.
- **Colore di base senza luci né ombre dipinte.** Tra 30 e 240 per canale nei non metalli.
- **Densità:** 1024 px/m sui personaggi, 512 px/m sulle parti di arena vicine, con texture di dettaglio ripetute.
- **Emissione:** solo gemme, fiamme, effetti e le poche crepe sottili della Terra.
- Gli shader nuovi mantengono i parametri che il gioco usa già: `_Flash`, `_Dissolve`, `_Highlight`.

## Luce e immagine

| Elemento | Direzione |
|---|---|
| Sole | Basso, 15-30° sull'orizzonte, laterale. Caldo, intorno a 3000 K |
| Ombre | Lunghe e nitide vicino all'oggetto, riempite da un cielo azzurro violaceo |
| Cielo | Tramonto con nuvole rosate, senza bruciare lo sfondo |
| Foschia | Calda, solo in lontananza: a 28 m un personaggio resta nitido |
| Abilità | Illuminano davvero ciò che hanno intorno |
| Immagine finale | Tonemapping con alte luci morbide, bloom leggero solo sugli elementi, niente sfocatura durante il gioco |

Il lato in ombra di un personaggio deve restare leggibile. Se il sole mette in svantaggio un lato dell'arena, si corregge la luce, non il gioco.

## Effetti

1. **Fuoco e Acqua creano, Aria e Terra comandano.** Fuoco e acqua nascono sempre dal centro del palmo, a contatto con la pelle, e partono nella direzione in cui il palmo guarda. Mai dalle dita, dal dorso, dal polso o dal corpo.
   - **Fuoco:** la fiamma esce dal palmo, poi il calore la piega in alto.
   - **Acqua:** il getto sgorga da un palmo e può richiudersi nell'altro.
   - **Aria:** non crea il vento, controlla le correnti che ha intorno. Il gesto dà forma al colpo: un pugno spinge un colpo d'aria in avanti, un taglio della mano stacca un fendente. Si vedono fili d'aria che accorrono da intorno, seguono il braccio e proseguono oltre la mano.
   - **Terra:** non crea la roccia, la comanda. I massi si staccano dal terreno e le girano intorno, e le mani restano libere.
   - **In gioco:** il punto di uscita dei colpi resta quello del codice. L'effetto visibile parte dal palmo, o dalla mano che compie il gesto per l'Aria, e si allinea alla traiettoria reale nei primi istanti del volo.
2. **Hanno tre tempi:** carica breve, colpo netto, residuo che si dissolve.
3. **Sono materia:** fiamma con lingue vere, acqua che rifrange, vento fatto di polvere, roccia con peso.
4. **Il bordo dell'area è onesto.** Ciò che si vede coincide con ciò che colpisce, con i raggi già definiti nei dati.
5. **Non coprono il bersaglio.** Il centro si apre entro due decimi di secondo dall'impatto, salvo le abilità pensate per nascondere.
6. Gli effetti si costruiscono a dimensione unitaria: il gioco li scala da codice.

## Animazione

**Carattere:** arti marziali e acrobazia. Salti, giravolte e capriole con il mantello che completa il gesto. Spettacolari nella forma, precisi nei tempi.

- **Peso:** ogni gesto ha anticipo, colpo e recupero. Il bacino guida, il busto segue, le mani chiudono.
- **Risposta immediata:** il primo fotogramma utile dopo il comando mostra già il movimento. Lo spettacolo sta nel recupero e nella posa, mai in un ritardo.
- **Colpo al 40% della clip**, come oggi. Il gioco non cambia tempi per la grafica.
- **Nessuno spostamento dalla clip:** il movimento resta al codice.
- **Corsa** in 8 direzioni con mescolanza continua, partenze, arresti e inclinazione in curva. I piedi non scivolano.
- **Busto e gambe separati:** si mira e si lancia mentre si corre.
- **Transizioni** tra 0,08 e 0,20 s, con inerzia al posto della dissolvenza dove il gesto si interrompe.
- **Stoffa:** ossa secondarie simulate per mantella, teli e cappuccio, con limiti perché non attraversi le gambe.
- **Cappuccio:** ha una fisica vera. È cucito al collo, cade con il suo peso e poggia sulla testa: tra stoffa e capelli non resta mai spazio vuoto. Urta testa e spalle e reagisce a scatto, arresto, giro della testa e salto. L'orlo è più rigido e un fermaglio interno sulla cima evita che si sfili. Il bordo segue il viso con un po' di ritardo e non copre gli occhi. Quando il mago si ferma, la lana torna alla sua forma.
- **Sequenze necessarie:** quelle richieste oggi dal gioco, cioè attesa, corsa, salto, volo, atterraggio, schivata, attacchi, abilità, colpo subito, esultanza, eliminazione. L'animazione di stordimento richiede una piccola aggiunta al codice e si fa solo con il consenso di Zippo.

## Obiettivi tecnici

Punti di partenza da misurare sul PC di riferimento prima di produrre in serie.

| Asset | Triangoli al dettaglio massimo | Texture | Livelli di dettaglio |
|---|---|---|---|
| Personaggio | 60.000-80.000 | 2 set da 4K, ridotti a 2K a qualità Media | 4 |
| Struttura grande dell'arena | 10.000-30.000 | Materiali ripetuti da 2K, più maschera | 3 |
| Oggetto di scena | 1.000-8.000 | 1K-2K | 3 |
| Detrito | sotto 500 | Atlante comune | 2 |

- Un personaggio usa al massimo 3 materiali.
- Le qualità più basse tolgono dettaglio, mai informazione: personaggi, aree delle abilità e ripari restano leggibili.
- Nomi, versioni e cartelle seguono [Docs/PIPELINE_ASSET.md](Docs/PIPELINE_ASSET.md). I limiti di triangoli in `Tools/Blender/pipeline_config.json` si aggiornano con il primo personaggio approvato.

## Struttura dei prefab

La logica sta sulla radice: script, collider di gioco, animazione comandata dal gioco. La grafica sta tutta nel figlio `Visuals`: mesh, materiali, Animator, ossa della stoffa. Per sostituire un modello si tocca solo `Visuals`.

## Come si produce un asset

1. **Concept** coerente con questo documento, con vista frontale, laterale e posteriore per i personaggi.
2. **Conferma di Zippo sul concept.**
3. **Conferma di Zippo prima di ogni generazione 3D finale, texturizzazione o auto-rigging**, con il costo in crediti quando è disponibile.
4. Modello, pulizia, texture, rig.
5. Prova in Unity accanto a un personaggio e nella luce dell'arena.
6. Sostituzione dentro `Visuals`, con gli stessi nomi e file `.meta`.

### Testo di base per le generazioni

Da mettere davanti alla descrizione del singolo asset:

> Realistic ancient elemental fantasy, grounded real-world proportions, physically based materials, weathered and worn surfaces, muted neutral palette, neutral even lighting, no outline, no cel shading, no exaggerated shapes.

Per i personaggi si aggiunge:

> Hooded battle mage, deep hood with short mantle, bronze clasp with elemental gem, leather bodice, crossed belts, split robe open at front and sides, plated leather bracers, bare hands, tall strapped boots, A-pose.

L'elemento si descrive solo con il tono della veste e i dettagli della tabella. Fiamme, acqua, vento e rocce non si generano insieme al personaggio: sono effetti.

## Da evitare

- Contorni a inchiostro, ombre a gradino, colori piatti
- Armature fantascientifiche, pannelli luminosi, neon
- Spallacci enormi, mani e piedi ingranditi, armi fuori scala
- Metalli puliti, oro brillante, pietra di un solo colore
- Bagliori su vestiti, architettura o interfaccia di scena
- Simboli o abiti che richiamano religioni o culture reali in modo riconoscibile
- Personaggi, loghi o elementi presi da altri giochi

## Controllo prima di approvare

1. Accanto a un mago approvato, sembra dello stesso gioco?
2. Regge da vicino, con la camera del Roster?
3. Si legge a 28 m, in ombra e controluce?
4. L'unico colore acceso è l'elemento?
5. Capsula, collider, tempi del colpo e nomi sono rimasti uguali?
6. Rispetta triangoli, texture e materiali previsti?
