# Step 4B: online con codice stanza

## Contenuto

- **Stanza online:** chi apre una modalità ospita la stanza e riceve un codice, di solito di 6 caratteri. Gli altri entrano da **Gioca > Unisciti a Lobby**.
- **Match online:** tutte le modalità, con persone e giocatori simulati insieme
- **Connessione:** Unity Relay con accesso anonimo e traffico cifrato. Non serve configurare il router.
- **Senza rete:** la lobby si apre lo stesso e si gioca contro avversari simulati

## Collegare Unity Cloud

Si fa una volta sola.

1. Accedi a Unity Hub e apri il progetto. Alla prima apertura Unity scarica i pacchetti di rete.
2. Apri **Edit > Project Settings > Services**.
3. Scegli **Create a new cloud project**, seleziona la tua organizzazione e premi **Create new cloud project and link to Unity project**.
4. Se la pagina chiede l'età dei giocatori (COPPA), rispondi in base al pubblico del gioco.
5. Salva con **File > Save Project**.
6. Pubblica `ProjectSettings/ProjectSettings.asset`. L'identificativo del progetto cloud non è una password e può stare nel repository.

Costi di Relay secondo Unity a dicembre 2026: gratis fino a 50 giocatori connessi in media nel mese e 150 GiB di traffico, senza carta. Senza un metodo di pagamento, oltre la soglia i servizi si bloccano. Le condizioni aggiornate sono su [unity.com](https://unity.com/products/gaming-services/pricing).

## Regole

| Situazione | Cosa succede |
|---|---|
| Chi ospita esce | La stanza si chiude per tutti |
| Un ospite esce durante il match | Viene eliminato e il match continua. Se non restano avversari si torna in lobby |
| Lobby piena di simulati | Una persona che entra prende il posto di un simulato |
| Match in corso | Non si può entrare |
| La rete blocca il traffico UDP | Dopo 6 secondi il gioco passa da solo alla connessione sicura delle pagine web (WSS), anche se l'altro giocatore usa UDP |
| Chi entra non riceve risposta | L'attesa finisce entro 45 secondi, con un messaggio che dice da che parte sta il problema |
| Il codice smette di funzionare | Chi ospita legge "non in linea" al posto del codice, con un messaggio |
| Versioni diverse del gioco | L'ingresso viene rifiutato con un messaggio |
| Tornare in lobby dal match | Lo decide chi ospita |

## Limiti attuali

- Se chi ospita perde la connessione a lungo o mette il PC in sospensione, il codice smette di funzionare: il gioco lo segnala, ma bisogna uscire e aprire un'altra stanza.
- Chi ospita gioca senza ritardo e ha quindi un piccolo vantaggio. Per match competitivi servirebbero server dedicati.
- Chi ospita decide l'esito dei colpi, quindi una copia modificata del gioco su quel PC potrebbe barare.

## Definition of Done

Servono due copie del gioco: Play nell'Editor e una build desktop (**File > Build Profiles > Windows > Build**), sullo stesso PC o su PC diversi. La cartella della build va scelta fuori dal progetto.

- [ ] Nell'Editor **Gioca > 1v1** mostra il codice stanza e **Copia** lo copia
- [ ] Nella build **Gioca > Unisciti a Lobby** con quel codice entra nella stessa stanza
- [ ] Un codice sbagliato mostra "Nessuna lobby con questo codice."
- [ ] La scelta del personaggio dell'altro non si vede fino al caricamento
- [ ] Il match parte quando entrambi sono pronti
- [ ] Ognuno vede l'altro muoversi, saltare e attaccare
- [ ] Vita e risultato coincidono nelle due copie
- [ ] Se esce l'ospite, chi ospita torna in lobby
- [ ] Se esce chi ospita, l'altro torna al menu con un messaggio
- [ ] Un 2v2 con due persone e due simulati arriva alla fine
- [ ] Senza connessione si gioca ancora contro i simulati

In Editor:

- [ ] **Test Runner > EditMode > Run All**: 105 test superati
- [ ] **Arena > Valida dati**: 0 errori, 44 contenuti da completare

## Commit e push

Il codice è già su GitHub. Dopo il collegamento a Unity Cloud:

```bash
git add Assets Packages ProjectSettings
git commit -m "Step 4B: progetto Unity Cloud collegato"
git push
```
