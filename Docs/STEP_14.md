# Step 14: leggero anche sui PC lenti

Meno calore e meno lavoro per la scheda video. Personaggi, regole e rete non cambiano, esce con la versione 0.9.4.

## Perché il PC scaldava

| Causa | Correzione |
|---|---|
| Ogni pixel calcolava da zero graffi, macchie e nuvole | I valori casuali stanno in una piccola texture, creata una volta all'avvio |
| L'arena era in 5 modelli giganti, disegnati interi anche alle spalle del giocatore | Blocchi da 12 m: si disegnano solo quelli inquadrati |
| Fotogrammi "Come il monitor", anche 144 o più, pure nei menu e con la finestra in secondo piano | Predefinito 60. Nei menu al massimo 60, in secondo piano circa 6 immagini al secondo |
| "Bassa" era poco più leggera di "Alta" | Livelli rifatti, più il nuovo "Minima" |

In secondo piano il gioco continua a girare a 30 aggiornamenti al secondo: chi ospita non fa cadere la stanza.

## Livelli

| | Minima | Bassa | Media | Alta |
|---|---|---|---|---|
| Righe disegnate, al massimo | 540 | 720 | 1080 | quelle dello schermo |
| Ombre del sole | no | nette, 30 m | morbide, 45 m | morbide, 60 m |
| MSAA | no | no | 2x | 4x |
| Segni d'uso | solo macchie grandi | solo macchie grandi | tutti | tutti |
| Contorno dell'arena | no | sì | sì | sì |
| Bagliore | no | sì | sì | sì |
| Triangoli per fotogramma, stima | 137.000 | 450.000 | 568.000 | 599.000 |

Prima erano circa 959.000 a ogni livello. La stima è una media su 300 inquadrature casuali di `ENV_Elementale`, senza personaggi ed effetti.

Con **Automatica**, la scelta predefinita, il livello parte dalla memoria della scheda video: Alta da 6000 MB, Media da 3000 MB, Bassa sotto. Se una partita resta lenta per circa 5 secondi scende di un livello, fino a Minima. Non risale da sola: riparte dalla scelta iniziale al prossimo avvio.

Qualità e fotogrammi tornano una volta ai nuovi valori predefiniti per tutti, anche per chi li aveva cambiati. Le altre impostazioni restano.

I valori stanno in `QLT_Default` e `SET_Default`.

## Controlli fatti fuori da Unity

- Triangoli, colori e normali delle due arene identici a prima, blocco per blocco
- Regole di fotogrammi, qualità automatica e stati provate con una copia minima di Unity: 39 test superati
- Shader compilati con un'imitazione di URP e confrontati in immagini: cambia solo la posizione di macchie e nuvole

Temperatura e fotogrammi al secondo **non sono stati misurati**: serve un PC con Unity.

## Definition of Done

- [ ] Nessun errore rosso in Console, nessuno shader rosa
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] Le due arene sono intere, senza buchi tra i blocchi, girando su sé stessi
- [ ] I cinque livelli si cambiano durante una partita e si vedono
- [ ] Nella build, dieci minuti di partita prima e dopo: temperatura e uso della scheda video più bassi
- [ ] Un PC lento tiene i fotogrammi con Minima
- [ ] Chi ospita passa a un'altra finestra e la stanza resta in piedi
