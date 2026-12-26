# Step 9: aggiornamento all'avvio

> Dalla 0.9.5 l'aggiornamento è compito del launcher: vedi lo [Step 16](STEP_16.md). Questa pagina descrive le versioni dalla 0.9.1 alla 0.9.4.

Versione 0.9.1, su `main`, pubblicata nella release [v0.9.1](https://github.com/Zippo-App/arena/releases/tag/v0.9.1). Il contenuto è quello della 0.9.0: è servita a provare l'aggiornamento.

## Contenuto

- Il gioco si aggiorna da solo prima della Home: si apre sempre lo stesso `Arena2.0.exe`
- Schermata con barra di avanzamento e pulsante **Gioca senza aggiornare**
- Numero della versione nella Home

Funziona solo nella build Windows. Nell'Editor si entra subito nella Home.

La prima versione con questa funzione va scaricata a mano da tutti: le precedenti non sanno aggiornarsi.

## Che cosa succede all'avvio

1. Il gioco chiede a GitHub qual è l'ultima release.
2. Se è più recente, scarica lo zip e ne controlla l'integrità.
3. Si chiude, sostituisce i suoi file e si riapre.

| Situazione | Risultato |
|---|---|
| Nessuna versione nuova | Si entra nella Home |
| Senza internet, o GitHub non risponde entro 6 secondi | Si entra nella Home con la versione che c'è già |
| Scaricamento interrotto o file rovinato | Il file viene scartato, resta la versione di prima |
| Un'altra copia del gioco è aperta e blocca i file | Tornano i file di prima e il gioco si riapre |
| Cartella protetta, come `Programmi` | La Home chiede di spostare il gioco |

Ogni aggiornamento scarica il gioco intero. Impostazioni e file personali non vengono toccati.

Se il computer si spegne nei pochi secondi della sostituzione, il gioco può non aprirsi più: va riscaricato lo zip.

## Pubblicare un aggiornamento

1. Alza il numero in **Project Settings > Player > Version**, per esempio `0.9.2`.
2. Lancia **Arena > Crea build Windows**.
3. In https://github.com/Zippo-App/arena/releases/new crea il tag `v0.9.2`.
4. Allega lo zip creato in `Builds`, senza cambiargli nome: `Arena2.0-v0.9.2-Windows.zip`.
5. Lascia attivo **Set as the latest release** e pubblica.

Tag, nome dello zip e versione del gioco devono avere lo stesso numero, altrimenti il gioco ignora la release. Ignora anche bozze e versioni preliminari (*pre-release*).

Una release arriva subito a tutti i giocatori: va provata prima. Per rimediare a una versione difettosa se ne pubblica una con un numero più alto.

Indirizzo, nome dello zip e tempi di attesa sono in `Data/Gameplay/UPD_Default`. Con **Is Enabled** spento il gioco non cerca aggiornamenti.

## Come provarlo

1. Tieni una copia del gioco con la versione precedente. La Home mostra il suo numero.
2. Pubblica la versione nuova come descritto sopra.
3. Apri `Arena2.0.exe` della copia precedente: si aggiorna e si riapre.

## Verifiche già fatte fuori da Unity

- Il codice compila, tranne i moduli Editor e Online, che richiedono Unity.
- 175 test superati su una versione ridotta delle funzioni di Unity
- Sostituzione dei file provata con un programma al posto del gioco, su un sistema che imita Windows (Wine). Casi: riuscita, senza internet, file rovinato, file bloccato, cartella con spazi e accenti.

Su Windows vero il passaggio dalla 0.9.0 alla 0.9.1, scaricata da GitHub, è riuscito il 25 dicembre 2026.

## Definition of Done

- [ ] Nessun errore rosso in Console
- [ ] **Arena > Valida dati**: 0 errori
- [ ] **Test Runner > EditMode > Run All**: 175 test superati
- [ ] Nell'Editor si entra subito nella Home
- [x] La build 0.9.0 mostra la versione nella Home
- [x] Dalla 0.9.0 si passa alla 0.9.1 riaprendo lo stesso `.exe`
- [ ] Senza internet si entra nella Home
- [ ] **Gioca senza aggiornare** interrompe lo scaricamento
