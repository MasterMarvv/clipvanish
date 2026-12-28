<img src="assets/clipvanish.png" width="96" alt="">

# ClipVanish

Screenshots, die sich selbst aus der Zwischenablage löschen. Für Windows 10 und 11.

[English](README.md)

Tastenkombination drücken, Bereich auswählen, einfügen. Spätestens nach 90 Sekunden entfernt ClipVanish den Screenshot aus der Zwischenablage. So landet er nicht eine Stunde später im falschen Chat.

## Funktionen

- **Bereich oder Fenster:** Ziehen für einen Bereich, klicken für ein Fenster. Das Bild ist währenddessen eingefroren.
- **Aktives Fenster, ein Monitor oder alle Monitore** mit eigenen Tastenkombinationen.
- **Verzögerte Aufnahme:** lässt dir 3, 5 oder 10 Sekunden, um vorher ein Menü zu öffnen.
- **Automatisch löschen** nach 5 bis 90 Sekunden. Ein Ring im Infobereich zeigt die Restzeit.
- **Sofort löschen** per Tastenkombination, über das Menü im Infobereich, beim Sperren des PCs und beim Beenden.
- **Eigene Inhalte bleiben erhalten:** Hast du inzwischen etwas anderes kopiert, rührt ClipVanish es nicht an.
- **Keine Spur im Zwischenablageverlauf** (Win + V) und keine Übertragung auf andere Geräte.
- **Auf Wunsch auch als Datei:** Eine Einstellung speichert jeden Screenshot als PNG in einem Ordner deiner Wahl. Sie ist anfangs aus. Auf Wunsch löscht ClipVanish diese Dateien nach einer einstellbaren Zahl von Tagen wieder.
- **Updates nur mit Zustimmung:** ClipVanish fragt einmal am Tag bei GitHub nach einer neuen Version. Du kannst sie mit einem Klick installieren, ignorieren oder die Suche ausschalten.
- **Sonst kein Netz:** Screenshots werden nie ins Internet gesendet. Liegt der Ordner für die Dateien in OneDrive, weisen die Einstellungen darauf hin.

## Installation

Datei von der [Release-Seite](../../releases) herunterladen und starten. Es gibt kein Installationsprogramm, Administratorrechte sind nicht nötig.

| Datei | Für |
| --- | --- |
| `ClipVanish-<Version>-x64.exe` | Fast jeden PC. Läuft ohne weitere Downloads. |
| `ClipVanish-<Version>-x64-small.exe` | Dasselbe, aber viel kleiner und sparsamer beim Arbeitsspeicher. Braucht die [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). |
| `ClipVanish-<Version>-arm64.exe` | Windows auf ARM. |

Die Dateien sind nicht signiert, deshalb warnt Windows SmartScreen beim ersten Start: *Weitere Informationen* → *Trotzdem ausführen*. Zum Vergleichen liegt `SHA256SUMS.txt` bei.

Zum Entfernen *Mit Windows starten* ausschalten, ClipVanish beenden und die Datei sowie den Ordner `%APPDATA%\ClipVanish` löschen.

## Updates

ClipVanish sucht beim Start und danach einmal am Tag auf GitHub nach einer neuen Version. Gibt es eine, bietet ein Hinweis drei Möglichkeiten:

- **Aktualisieren** lädt die Datei, vergleicht ihre Prüfsumme mit der Angabe von GitHub, ersetzt das Programm und startet es neu. Ein Screenshot in der Zwischenablage wird dabei gelöscht.
- **Version ignorieren** schaltet den Hinweis für diese Version ab. Bei der nächsten meldet sich ClipVanish wieder.
- **Später** erinnert dich am nächsten Tag oder beim nächsten Start. Solange bieten das Menü des Symbols im Infobereich und die Einstellungen das Update an.

Die Programmdatei behält Namen und Ort, damit Verknüpfungen und *Mit Windows starten* weiter funktionieren. Ein Name wie `ClipVanish-0.5.0-x64.exe` sagt nach einem Update also nichts mehr über die Version aus; sie steht in den Einstellungen. Darf ClipVanish nicht in seinen Ordner schreiben, öffnet es stattdessen die Download-Seite.

Die Suche überträgt keine Angaben über dich oder deinen PC. Wie bei jeder Website sieht GitHub deine IP-Adresse. Abschalten lässt sie sich in den Einstellungen unter *Automatisch nach Updates suchen*. Versionen bis 0.4.0 können sich noch nicht selbst aktualisieren.

## Tastenkombinationen

| Aktion | Standard |
| --- | --- |
| Bereich oder Fenster auswählen | Strg + Druck |
| Aktives Fenster | Strg + Alt + Druck |
| Bildschirm mit dem Mauszeiger | Strg + Umschalt + Druck |
| Alle Bildschirme | – |
| Bereich oder Fenster, verzögert | – (auch im Menü des Symbols im Infobereich) |
| Screenshot sofort löschen | – |

Alle lassen sich in den Einstellungen ändern oder entfernen (Klick auf das Symbol im Infobereich). ClipVanish meldet, wenn eine Kombination schon belegt ist oder das Tippen stören würde.

**Kombination schon belegt?** Die Einstellungen bieten bis zu drei freie an, die du mit einem Klick übernimmst. Wer sie belegt, erfährst du über *Welches Programm ist das?*. Windows verrät nicht, wer eine Kombination benutzt. ClipVanish löst sie deshalb einmal aus und meldet, welches Programm reagiert, also ein Fenster zeigt, etwas kopiert oder startet. Verknüpfungen auf dem Desktop und im Startmenü mit eigener Tastenkombination erkennt es sofort.

Soll unter Windows 11 **Druck** allein funktionieren, vorher ausschalten: *Windows-Einstellungen → Barrierefreiheit → Tastatur → Bildschirmaufnahme mit der Druck-Taste*.

## Verzögerte Aufnahme

Manche Menüs schließen sich, sobald du eine Taste drückst. Starte die verzögerte Aufnahme, öffne das Menü und warte. Nach Ablauf der Zeit friert das Bild ein, und du wählst den Bereich wie gewohnt aus. Die Kombination noch einmal zu drücken oder auf den Countdown zu klicken, bricht ab.

## Gespeicherte Dateien

Ist *Dateien löschen* eingestellt, prüft ClipVanish den Ordner beim Start, einmal pro Stunde und beim Ändern der Einstellung. Endgültig gelöscht wird eine Datei nur, wenn alles davon zutrifft:

- ClipVanish hat sie gespeichert. Jede Datei enthält dazu einen unsichtbaren Vermerk. Dateien anderer Programme sind also sicher, auch wenn sie ähnlich heißen.
- Sie hat noch ihren ursprünglichen Namen. Um einen Screenshot zu behalten, benenne ihn um.
- Sie liegt direkt im gewählten Ordner, nicht in einem Unterordner.
- Sie wurde seit der eingestellten Zahl von Tagen nicht geändert.

Würde die Einstellung sofort Dateien löschen, fragt ClipVanish vorher nach.

## Was ClipVanish nicht kann

- **Bereits Eingefügtes löschen.** Ein Screenshot in einem Chat oder Dokument bleibt dort.
- **Andere Zwischenablage-Programme steuern.** ClipVanish kennzeichnet seine Screenshots als „nicht aufzeichnen“. Windows und viele Programme halten sich daran, ein Zwischenablage-Manager kann das aber ignorieren. Dasselbe gilt für Remotedesktop-Sitzungen mit gemeinsamer Zwischenablage.
- **Löschen, während es nicht läuft.** Wird der Prozess abgeschossen, bleibt der Screenshot bis zum nächsten Start von ClipVanish liegen und wird dann gelöscht.
- **Jedes Programm nennen, das eine Kombination belegt.** Reagiert ein Programm unsichtbar, lässt es sich nicht bestimmen. ClipVanish nennt dann laufende Programme, die häufig Tastenkombinationen benutzen.
- **Geschützte Inhalte aufnehmen.** Manche Videoplayer und Passwortmanager erscheinen schwarz. Das legen diese Programme fest.

## Zugriff auf die Tastatur

Die Kombinationen werden auf dem üblichen Weg bei Windows angemeldet. ClipVanish sieht also nicht, was du sonst tippst. Nur während du in den Einstellungen eine neue Kombination festlegst, liest es die Tastatur direkt (`src/ClipVanish/Platform/KeyRecorder.cs`). Davon wird nichts gespeichert, und es endet, sobald die Kombination feststeht oder das Fenster den Fokus verliert.

Hinweise zum Bauen und Veröffentlichen stehen in der [englischen Fassung](README.md#building).

## Lizenz

[MIT](LICENSE)
