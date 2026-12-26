# Step 5: Terra e Fuoco completi

## Contenuto

- **Personaggi:** modelli di Terra e Fuoco sullo stesso corpo di 1,80 m. Cambiano elmo, zaino, avambracci e colori.
- **Animazioni:** attesa, corsa, salto, schivata, sconfitta e gesti di attacco. I gesti si adattano da soli ai tempi scritti nei dati.
- **Abilità:** tutte e 18, con tre varianti di E a testa e gli stati Crepa e Bruciatura
- **Effetti:** proiettili, impatti, aree e stati nello stile del gioco
- **Città Abbandonata** (fino alla 0.9.4 Arena Elementale): piazza circolare di 48 m in una città fantascientifica in rovina, invasa dalla natura. È neutra e i due lati sono uguali.
- **Interfaccia:** menu, lobby, HUD, Roster e Impostazioni con lo stile dei personaggi
- **Roster:** ritratti e video. `POR_<Nome>` è la figura intera, `POR_<Nome>_Volto` il primo piano per i riquadri piccoli: stessa scala per tutti, una posa diversa per ognuno nella figura intera. Dallo [Step 10](STEP_10.md) sono 18: uno per abilità e uno per ogni combo chiusa con E

## Arena

- **Bordo:** un anello continuo di edifici, pannelli e cancelli. Il limite invisibile arriva a 12 m, quindi non si esce nemmeno saltando dalle alture.
- **Alture:** due tratti di strada sopraelevata a 3,4 m, con rampa, e due rovine
- **Ripari:** due tram, quattro auto, barriere, vasi e muri delle rovine
- **Albero gigante** al centro: il tronco ferma i colpi, non si scala e la chioma sta sopra i 12 m.

Le regole per ogni grafica, di oggi e futura, sono in [STILE.md](STILE.md).

## Abilità

| Tasto | Terra, 1150 vita | Fuoco, 950 vita |
|---|---|---|
| E | Pilastro Tettonico: solleva, 1 Crepa, resta come riparo | Braciere Instabile: brucia chi è vicino, poi esplode |
| E dopo MS MS MS | Eruzione: esplode il terreno sotto il mirino, 2 Crepe | Combustione: fa esplodere le Bruciature |
| E dopo MD MD MS | Catapulta: macigno che esplode e respinge | Muro di Fuoco: largo 7 m, dura 4 secondi |
| E dopo MD MS MS | Frantuma-Rotta: consuma le Crepe per più danni | Vampa di Ritorno: colpisce all'andata e al ritorno |
| F | Bastione Magnetico: muro che ferma i colpi nemici | Detonazione: esplosione intorno a sé che distrugge i proiettili nemici per mezzo secondo |
| Q | Faglia Tettonica: linea di 24 m, 3 Crepe | Pioggia Solare: 3 secondi su 5 m di raggio |

I valori sono un punto di partenza da bilanciare. Si cambiano negli asset `ABL_*` in `Data/Characters`.

## Dove mettere le mani

| Cosa | Dove |
|---|---|
| Danni, tempi, raggio | `Data/Characters/<Elemento>/ABL_*` |
| Stati | `Data/Characters/<Elemento>/STS_*` |
| Colori dei personaggi | Materiali in `Art/Characters/<Elemento>` |
| Ombre, contorno e luce sul bordo | Gli stessi materiali, shader `Arena/Toon` |
| Effetti | Prefab in `Prefabs/Projectiles` e `Prefabs/VFX` |
| Video del Roster | `Assets/StreamingAssets/Previews`: basta sostituire il file con lo stesso nome |

## Limiti attuali

- I video del Roster sono ricostruiti fuori da Unity con gli stessi modelli, animazioni e colori. Possono differire in piccoli dettagli dal gioco.
- Le icone delle abilità non ci sono, perché nessuna schermata le mostra.
- L'arena usa collisioni semplici: piante, cavi e insegne non fermano né i personaggi né i colpi.
- Suoni e musica non fanno parte di questo step.

## Definition of Done

Prima apertura: Unity importa i nuovi file, serve qualche minuto.

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori, 2 contenuti da completare (le miniature delle arene, che nessuna schermata usa)
- [ ] **Test Runner > EditMode > Run All**: 114 test superati
- [ ] Nel **Roster** si vedono i ritratti e ogni abilità e combo mostra il suo video
- [ ] In partita i due personaggi hanno modello, contorno scuro e colori del loro elemento
- [ ] Corsa in ogni direzione, salto, schivata e attacchi hanno la loro animazione
- [ ] MS e MD lanciano proiettili con il loro effetto e l'impatto si vede
- [ ] E, F e Q di Terra e di Fuoco funzionano e mostrano il loro effetto
- [ ] Dopo una combo che finisce con MS, E lancia la variante della combo
- [ ] Il muro di Terra ferma i proiettili nemici e non quelli della propria squadra
- [ ] Crepa e Bruciatura si vedono su chi le subisce
- [ ] I ripari dell'arena fermano personaggi e colpi dove li si vede
- [ ] Non si riesce a uscire dall'arena, nemmeno saltando o schivando dalla strada sopraelevata
- [ ] Si sale sulla strada sopraelevata dalle rampe, e non si sale sull'albero
- [ ] Gli avversari simulati aggirano gli ostacoli e non restano bloccati
- [ ] Eruzione e le altre abilità ad area colpiscono anche chi sta in alto
- [ ] Menu, lobby, HUD, Roster e Impostazioni hanno piastre scure con angoli tagliati, e i testi si leggono
- [ ] Una partita online tra due copie aggiornate mostra le stesse abilità a entrambi

Per l'online le due copie devono avere la stessa versione: la build va rifatta.

## Commit e push

Il codice è già su GitHub. Alla prima apertura Unity completa i file `.meta` dei modelli, delle immagini e dei video:

```bash
git pull
# apri il progetto in Unity e aspetta la fine dell'importazione
git add Assets ProjectSettings
git commit -m "Step 5: importazione in Unity"
git push
```
