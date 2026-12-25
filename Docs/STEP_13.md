# Step 13: versione 0.9.3

Versione 0.9.3, su `main`. La release si pubblica come descritto nello [Step 9](STEP_09.md), dopo la prova qui sotto.

## Contenuto

- Due personaggi nuovi: [Aria](STEP_11.md) e [Acqua](STEP_12.md)
- Ingresso con il codice stanza più robusto: vedi sotto

## Ingresso che restava su "Connessione in corso..."

Tre difetti trovati nel codice. Quale abbia fermato un singolo giocatore si può dire solo dal suo `Player.log`.

| Difetto | Correzione |
|---|---|
| Nessun limite complessivo all'attesa: se i servizi o chi ospita non rispondevano, il messaggio poteva restare a lungo o per sempre | L'attesa finisce entro 45 secondi, con un messaggio |
| Si usava solo UDP, che alcune reti e alcuni antivirus bloccano | Dopo 6 secondi senza risposta il gioco prova WSS, sulla stessa stanza |
| Chi ospitava vedeva il codice anche quando la sua stanza non era più raggiungibile | Il codice diventa "non in linea" e compare un messaggio |

## Messaggi

| Messaggio | Dove cercare il problema |
|---|---|
| "Connessione non riuscita. Controlla internet, VPN e antivirus, poi riprova." | Sul PC di chi lo legge |
| "Chi ospita non risponde..." | Sul PC di chi ha creato la stanza |
| "Il codice non funziona più..." | Sul PC di chi lo legge, che sta ospitando |
| "Avete due versioni diverse del gioco." | Serve la stessa build per tutti |

I dettagli sono nelle righe con `[Arena]` di `%USERPROFILE%\AppData\LocalLow\DefaultCompany\Arena 2.0\Player.log`.

## Prova prima di pubblicare

Una release arriva subito a tutti i giocatori, e l'ingresso online non è verificabile fuori da Unity.

1. Scarica `main` e lancia **Arena > Crea build Windows**.
2. Manda lo stesso zip agli altri giocatori. La 0.9.2 non può entrare nelle stanze della 0.9.3.
3. Uno ospita, l'altro entra con il codice.

Per provare WSS blocca il traffico UDP in uscita di `Arena2.0.exe` nel firewall di Windows: l'ingresso deve riuscire dopo qualche secondo in più.

Se la prova va bene, si pubblica proprio quello zip. Se serve una correzione, chi ha provato la prima 0.9.3 deve riscaricarla a mano: il gioco si aggiorna solo a un numero maggiore.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Test Runner > EditMode > Run All**: tutti superati
- [ ] Due PC su reti diverse entrano nella stessa stanza e finiscono un match
- [ ] Con UDP bloccato si entra lo stesso
- [ ] Un codice di una stanza chiusa dà un messaggio
