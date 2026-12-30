# Regole di stile

> Descrive la grafica attuale, in via di sostituzione. Per ogni grafica nuova vale [ART_BIBLE.md](../ART_BIBLE.md). Restano validi suono e interfaccia.

Tutto ciò che si vede nel gioco deve sembrare fatto dalla stessa mano che ha fatto i personaggi: arena, effetti, interfaccia, ritratti, video e ogni contenuto futuro.

## In breve

Fantascienza militare consumata, disegnata a inchiostro. Corpi e volumi solidi, colori piatti, ombre nette. Niente di lucido, morbido o buffo.

## Regole comuni

| Regola | Come |
|---|---|
| Volumi | Sfaccettati, con spigoli tagliati. Niente forme tonde e lisce |
| Colore | Piatto e poco saturo. I toni accesi solo su ciò che emette luce |
| Ombra | Un solo taglio netto, tinta fredda e violacea |
| Contorno | Inchiostro quasi nero, più spesso da vicino |
| Superfici | Graffi, scheggiature e macchie, come sulle armature |
| Tecnologia | Pannelli, strisce di pericolo, luci sottili |

## Palette

| Uso | RGB |
|---|---|
| Inchiostro | 18, 17, 22 |
| Grafite, piastre e pannelli | 46, 48, 55 |
| Menta, luce sul bordo e scelte attive | 150, 236, 206 |
| Ambra, avvisi | 236, 178, 96 |
| Verde, pronto e alleati | 132, 196, 120 |
| Rosso, nemici | 206, 84, 66 |
| Cemento e cielo dell'arena | grigi caldi e verde grigio chiaro |

## Personaggi

Quattro maghi incappucciati alti 1,80 m. Il loro aspetto è in [ART_BIBLE.md](../ART_BIBLE.md), i materiali in [PIPELINE_ASSET.md](PIPELINE_ASSET.md).

## Arene

- Neutre: nessuna zona appartiene a un elemento e nessun lato ha vantaggi.
- Antiche rovine in un cerchio ampio, circondato da montagne alte. La descrizione completa è nell'[Art Bible](../ART_BIBLE.md#arena)
- Bordo sempre chiuso da roccia naturale, senza varchi né vuoti
- Ripari, alture e strutture si leggono da lontano come tali
- Ciò che non si può scalare deve sembrarlo: l'albero ha la chioma sopra i 12 m.
- Qualcosa si muove sempre, piano: stoffe, cavi, acqua, uccelli. Mai qualcosa che sembri un avversario.
- Acqua: specchio a macchie nette, senza sfumature
- Shader `Arena/Flat`. Le piante usano lo stesso shader senza usura.

## Effetti

- Materia prima della luce: roccia spaccata con vene accese, fuoco strappato, fumo scuro.
- Contorno a inchiostro anche su fuoco e fumo
- Movimenti secchi: niente rimbalzi, niente elastico. Alla fine si sgretolano, non rimpiccioliscono e basta.
- Un elemento nuovo parte da un materiale riconoscibile, non da un colore.
- Il vento è fatto di fili bianchi che corrono e si strappano, con polvere e foglie secche. La tabella che lo distingue dall'acqua è nello [Step 11](STEP_11.md).
- L'acqua è una massa chiusa e lucida: rete di luce che scorre, riflessi netti del sole, schiuma bianca, gocce e contorno a inchiostro. Non ha mai buchi, tranne la pelle di una bolla.
- In `ArenaEffect.shader` il materiale si sceglie con `if`, mai con `?`: in HLSL `?` esegue tutti i rami, e i buchi di un materiale si aprono anche negli altri. L'acqua diventava nera, perché restava solo il contorno.
- Shader `Arena/Effect`

Ogni elemento ha il suo colore, su personaggio, effetti, icone e ritratto. Nessun altro può usarlo come colore principale:

| Elemento | Colore |
|---|---|
| Terra | Arancio terroso e marrone |
| Fuoco | Rosso e arancio acceso |
| Aria | Bianco e grigio, con dettagli ocra |
| Acqua | Azzurro e blu |
| Fulmine (futuro) | Giallo |
| Ombra (futuro) | Viola |
| Veleno (futuro) | Verde |

## Luce e cielo

- Un sole basso e caldo, ombre fredde e viola. Il terreno al sole riflette un po' di luce calda sulle superfici rivolte in basso.
- Cielo dipinto a fasce piatte, nuvole con un solo taglio d'ombra. Shader `Arena/Sky`
- Le ombre delle nuvole attraversano l'arena lentamente.
- Fiamme, crepe ed esplosioni illuminano ciò che hanno intorno in tre gradini netti.
- La foschia copre solo ciò che è lontano: a 28 m un personaggio resta leggibile.

## Suono

- Pietra: grave, secco, con detriti. Fuoco: soffio strappato e scoppio.
- Un colpo più forte suona più grave, non solo più alto di volume.
- Gli avvisi dell'interfaccia sono brevi e non coprono i colpi.

## Interfaccia

- Piastre di grafite con due angoli tagliati, bordo a inchiostro e graffi leggeri
- Menta per scelta e azione principale, una sola azione principale per schermata
- La Fatica sta sopra la Vita e cresce dal centro verso i due lati. Vita e Ultimate crescono da sinistra.
- Icone in tre toni: pietra, ombra e un solo accento
- Carattere Chakra Petch, licenza OFL. Il testo sul campo di gioco ha il contorno a inchiostro.
- Colori e piastre stanno in `UI/Arena.uss` e `UI/Textures`. Le piastre si rigenerano con `Tools/UI/piastre.py`.

## Livello minimo di qualità

La versione 0.8.0 è il riferimento: un contenuto nuovo non può essere più povero.
Vale con la qualità Alta. I livelli più bassi tolgono dettagli per i PC lenti, ma personaggi, contorni dei personaggi e aree delle abilità restano leggibili.

- **Personaggi:** corsa in 8 direzioni con il busto sul mirino, un gesto diverso per ogni abilità e per ogni colpo delle combo, reazioni ed eliminazioni nella direzione del colpo
- **Arene:** dettagli da vicino e da lontano, luce al sole sul terreno, qualcosa che si muove in ogni inquadratura
- **Abilità:** effetto, suono, impatto e icona propri
- **Prima della consegna:** immagini o video di prova guardati uno per uno, test superati, dati validi

## Prima di aggiungere una grafica

1. Mettila accanto a un personaggio: sembrano dello stesso gioco?
2. Si legge a 28 m di distanza, o a colpo d'occhio nell'interfaccia?
3. Usa i colori della palette?
4. Ha contorno, ombra netta e segni d'uso?
