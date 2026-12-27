# DK61SE

[English](README.md) | [简体中文](README.zh.md) | **Italiano**

Programma per Windows che sostituisce il software originale della tastiera DIERYA DK61SE. È in inglese, cinese e italiano e gestisce tasti, Snap Key, macro, luci e profili.

**[Scarica l'ultima versione](https://github.com/Cavepale/DK61SE/releases/latest)**

![Sezione Tasti](immagini/it-tasti.png)

## Cosa fa

- **Tasti**: clicchi un tasto e scegli cosa deve fare. Può diventare un altro tasto, una combinazione come Ctrl + C, un comando multimediale, una macro, oppure non fare niente. Puoi anche trascinare i tasti dal catalogo alla tastiera.
- **Snap Key**: se tieni premuto A e tocchi D, il programma lascia A al posto tuo. Le coppie le scegli tu, e decidi anche chi vince quando i due tasti sono premuti insieme.
- **Macro**: le registri digitando, poi modifichi i passaggi uno per uno. Si possono ripetere fino a 999 volte e fermare ripremendo lo stesso tasto.
- **Luci**: i 19 effetti della tastiera, con luminosità e velocità. I colori li decide la tastiera, come nel programma originale.
- **Profili**: quanti ne vuoi, ognuno con i suoi tasti, le sue coppie e le sue luci. Le macro invece sono in comune.

Ci sono anche il pulsante per gli aggiornamenti in Impostazioni, il tema chiaro e quello scuro, l'avvio con Windows, annulla e ripeti, e l'esportazione dei profili in un file.

| Snap Key | Macro |
| --- | --- |
| ![Snap Key](immagini/it-snap-key.png) | ![Macro](immagini/it-macro.png) |

![Luci](immagini/it-luci.png)

## Installazione

Serve Windows 10 o 11 a 64 bit.

1. Chiudi o disinstalla il vecchio programma della tastiera, perché due insieme si disturbano.
2. Scarica `DK61SE-setup` dalla [pagina delle versioni](https://github.com/Cavepale/DK61SE/releases/latest) e aprilo. Non chiede i permessi di amministratore. Il setup parte in inglese: la lingua si cambia in alto a destra.
3. Collega la tastiera con il cavo USB. Quando compare "Ho trovato...", premi "Sì, è la mia".

Windows può avvisare che l'autore è sconosciuto: il setup non ha una firma digitale, che è a pagamento. Se preferisci, puoi compilarlo da solo dai sorgenti.

Se manca WebView2 (il componente Microsoft che mostra la finestra, di solito già presente), il setup ti dà il link per scaricarlo.

## Scorciatoie

| Tasti | Cosa fanno |
| --- | --- |
| Ctrl + Alt + 1, 2, 3, 4 | Passano ai primi quattro profili |
| Ctrl + Alt + P | Passa al profilo dopo |
| Ctrl + Alt + S | Accende o spegne Snap Key |
| Ctrl + Alt + 0 | Sospende o riattiva tutto |

Si cambiano tutte in Impostazioni. Anche ogni macro può avere la sua.

## Da sapere

- Tasti modificati, Snap Key e macro li esegue il PC, non la tastiera. Funzionano solo a programma aperto (anche ridotto vicino all'orologio) e valgono per tutte le tastiere collegate.
- Il tasto Fn non si può modificare: Windows non lo vede.
- I programmi aperti come amministratore non ricevono le modifiche, a meno di aprire come amministratore anche DK61SE.

### Giochi online

Il programma resta attivo in tutti i giochi. Alcuni però vietano macro o Snap Key: Counter-Strike 2, per esempio, ti espelle dalla partita. In altri potresti essere bannato. **Usarle è una tua scelta, a tuo rischio**: controlla prima le regole del gioco.

Il programma usa le funzioni normali di Windows per leggere e inviare i tasti e non fa nulla per nascondersi agli anti-cheat.

## Cosa invia alla tastiera

Solo tre messaggi, ricavati studiando il software originale. Tutto il resto viene bloccato prima di arrivare all'USB, e finché non confermi che la tastiera è la tua non parte niente.

| Messaggio (8 byte) | Significato |
| --- | --- |
| `07 FF FF effetto luminosità velocità 00 00` | Cambia le luci |
| `07 F1 00 00 00 00 00 00` | Chiede la versione del firmware |
| `07 F0 AA 00 00 00 00 00` | Ripristina le luci di fabbrica |

Il firmware non viene mai modificato e non si installano driver. I tasti che premi non vengono salvati (a parte quelli che registri tu in una macro) e il programma non manda dati a nessuno. Va in rete solo quando premi **Verifica aggiornamenti** in Impostazioni: chiede a GitHub l'ultima versione di questo repository e, se vuoi, scarica il setup. Il file viene aperto solo se la sua impronta SHA-256 è quella pubblicata da GitHub. WebView2 di Microsoft può collegarsi a Microsoft per i suoi aggiornamenti.

La tastiera viene cercata tra i dispositivi USB con codice produttore `1A2C`, interfaccia 1, raccolta 7.

## Compilare dai sorgenti

Serve il .NET SDK 10. Poi, da PowerShell nella cartella del progetto:

```powershell
powershell -ExecutionPolicy Bypass -File .\crea-pacchetto.ps1
```

Il setup finisce nella cartella `pacchetto`. Le prove automatiche si lanciano così:

```powershell
dotnet run --project src/Prove -c Release
```

Per provare il programma senza avere la tastiera, avvia `DK61SE.exe --simula`: tasti, macro e Snap Key funzionano con la tua, ma le modifiche non vengono salvate.

| Cartella | Contenuto |
| --- | --- |
| `src/DK61SE` | Il programma. `Engine.cs` decide cosa succede a ogni tasto, `Protocol.cs` contiene i tre messaggi, `ui/index.html` è la finestra. Le traduzioni stanno in `Lang.cs` e all'inizio di `ui/index.html` |
| `src/Setup` | Installazione e disinstallazione |
| `testi` | Guide incluse nel programma |
| `src/Prove` | Prove automatiche, comprese 25.000 sequenze casuali per verificare che nessun tasto resti incastrato |

## Rimuoverlo

Impostazioni di Windows, App, DK61SE, Disinstalla. Ti chiede se tenere profili e macro.

## Licenza

MIT con Commons Clause, vedi [LICENSE](LICENSE) (fa fede il testo inglese). Puoi usare, modificare e condividere il programma gratis, anche al lavoro. Non puoi venderlo, né vendere un prodotto il cui valore viene soprattutto da lui, nemmeno se l'hai modificato. Se lo condividi, lascia il testo della licenza.

I file di WebView2 sono di Microsoft e hanno [la loro licenza](testi/WebView2-LICENSE.txt).

## Autore

Fatto da [Cavepale](https://github.com/Cavepale).

Progetto indipendente, non collegato a DIERYA né al produttore della tastiera.
