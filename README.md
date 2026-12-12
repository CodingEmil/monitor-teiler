# MonitorTeiler für Windows

MonitorTeiler passt den in Teams geteilten Bildschirm automatisch an das Format 16:9 an. Es läuft im Infobereich neben der Uhr und benötigt keine Administratorrechte.

## Starten

1. `MonitorTeiler.exe` aus dem [aktuellen GitHub-Release](https://github.com/CodingEmil/monitor-teiler/releases/latest) herunterladen und starten. Alternativ `MonitorTeiler-Windows-x64.7z` herunterladen und entpacken. Die EXE ist für Intel/AMD 64 Bit und benötigt weder einen Installer noch ein separates .NET. Ist das Monitor-Symbol nicht sichtbar, auf den Pfeil neben der Uhr klicken.
2. Ein **Linksklick** auf das Symbol öffnet die Einstellungen. Bei der ersten Verwendung ist **Nur Seitenverhältnis anpassen** bereits aktiv. Für die Teams-Automatik musst du keinen Monitor auswählen. Als **Hauptauflösung** verwendet die App automatisch die von Windows gemeldete native Auflösung. Du kannst sie für jeden Monitor separat überschreiben und speichern. Ist die Auswahl nicht verfügbar, verwendet die App die native, ersatzweise die aktuelle Auflösung. Die Formatvorschau zeigt die Hauptauflösung und das Ergebnis beim Teilen. Wähle einen der beiden Modi.
   - **Nur Seitenverhältnis anpassen** behält eine bestehende 16:9-Auflösung bei. Für andere Formate wählt die App die höchste vom jeweiligen Monitor unterstützte 16:9-Auflösung. Fehlt ein passender Modus, bleibt das Bild unverändert. Das ist die Voreinstellung bei neuen Installationen.
   - **Feste Auflösung** verwendet den gewählten Wert auch auf einem 16:9-Monitor. Bestehende Installationen behalten ihre bisherige Auswahl, bis du den Modus änderst. Das Zeichen ≈ kennzeichnet ein angenähertes Format, etwa 21:9 für 3440 × 1440.
3. Eine Teams-Freigabe starten. Für einen manuellen Test **Strg+Alt+F9** drücken oder per **Rechtsklick** auf das Symbol den **Präsentationsmodus** wählen. Beim ersten Wechsel pro Monitor und Modus innerhalb von **15 Sekunden** auf **Behalten** klicken; sonst stellt MonitorTeiler die vorherige Auflösung wieder her.
4. Nach dem Ende der Teams-Freigabe schaltet die App auf die Hauptauflösung zurück. Einen manuellen Test beendest du mit derselben Aktion. Die App behält die ursprüngliche Bildwiederholrate bei, soweit der Monitor sie unterstützt. **Beenden** im Menü stellt sie ebenfalls wieder her. Beim Wechsel kann das Bild kurz schwarz werden oder Windows kann Fenster neu anordnen. Wenn das Bild gestreckt erscheint, beim Monitor oder Grafiktreiber die Skalierung mit beibehaltenem Seitenverhältnis wählen.

## Teams-Automatik (optional)

Bei neuen Installationen ist **Teams-Freigaben automatisch erkennen (experimentell)** eingeschaltet. Bestehende Einstellungen bleiben erhalten. Die Automatik lässt sich in den Einstellungen abschalten. Die App prüft alle 250 ms, ob die Teams-Desktop-App einen Freigaberahmen zeigt. Entspricht der rote Teams-Rahmen in Position und Größe genau einem Monitor, kann MonitorTeiler die Auflösung direkt wechseln. Könnte auch ein bildschirmfüllendes Fenster gemeint sein, wartet die App auf die ausdrückliche Bildschirmfreigabe in der Teams-Leiste. Fensterfreigaben, auch maximierte Fenster, lösen keinen Wechsel aus. Die Auswahl für den manuellen Wechsel bleibt erhalten.

Die Erkennung nutzt die deutsche oder englische Teams-Leiste. Es kann einige Sekunden dauern, bis Teams die Art der Freigabe anzeigt. Beim Wechsel kann Teams den Rahmen kurz ausblenden oder neu zeichnen. Deshalb prüft die App nach dem Verschwinden des Rahmens beim nächsten Durchlauf noch einmal, bevor sie die Hauptauflösung wiederherstellt. Manuell aktivierte Modi werden manuell beendet.

Die Erkennung hängt von der Teams-Version ab. Fehlen eindeutige Angaben, bleibt die automatische Umschaltung aus. Teams im Browser wird nicht unterstützt. Die App erstellt keine Bildschirmaufnahmen und benötigt keinen Zugriff auf Teams-Konten.
Der Moduswechsel wird nicht als neue Standardauflösung in die Registry geschrieben. Wird die App gewaltsam beendet, kann sie nicht mehr aktiv zurückschalten; bei Bedarf die Windows-Anzeigeeinstellungen verwenden. Einstellungen werden in `%LOCALAPPDATA%\MonitorTeiler\settings.json` gespeichert.

## Windows-Start und Updates

Lege die EXE in einem dauerhaften, beschreibbaren Ordner ab, zum Beispiel unter `%LOCALAPPDATA%\Programs\MonitorTeiler`. Beim ersten Start der Release-EXE wird **Mit Windows starten** für dein Benutzerkonto aktiviert. Ein Linksklick auf das Tray-Symbol öffnet die Einstellungen im Vordergrund. Entferne den Haken und speichere, um den Autostart zu deaktivieren. Vor dem Löschen der EXE den Autostart ausschalten und die App über das Menü beenden.

Die installierte Version steht im Fenstertitel und links unten. **Nach Updates suchen** fragt das neueste stabile Release auf GitHub ab. Erst nach deiner Bestätigung lädt MonitorTeiler die neue EXE im Hintergrund herunter, vergleicht Dateigröße und SHA-256-Prüfsumme mit den Angaben im GitHub-Release und ersetzt die bisherige Datei am selben Ort. Die App startet neu und behält gespeicherte Einstellungen. Speichere Änderungen vor dem Update und beende zuerst den Präsentationsmodus. Für die Aktualisierung von v0.1.0 ist einmalig der manuelle Download nötig.

## Versionierung

Wir verwenden [Semantic Versioning](https://semver.org/lang/de/) mit dreiteiligen Versionsnummern und Git-Tags wie `v0.2.0`. Die Versionsnummer steht in der Projektdatei `src/MonitorTeiler/MonitorTeiler.csproj`. Fehlerkorrekturen erhöhen die Patch-Version, neue Funktionen die Minor-Version. Bis 1.0 können Minor-Releases auch inkompatible Änderungen enthalten. Ab 1.0 erhöhen inkompatible Änderungen die Major-Version. Änderungen pro Version stehen in [CHANGELOG.md](CHANGELOG.md).

Für ein Release die Projektversion und das Änderungsprotokoll aktualisieren, Tests und Build ausführen und denselben Commit mit `vX.Y.Z` markieren. Die Einzeldatei unter dem Namen `MonitorTeiler.exe` an das passende GitHub-Release hängen. Die Updateprüfung überspringt Entwürfe und Vorabversionen.

## Selbst bauen und prüfen

Mit dem .NET 10 SDK (Build auch unter Linux möglich):

```sh
dotnet run --project tests/MonitorTeiler.Tests -c Release
dotnet publish src/MonitorTeiler -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/win-x64
```

Die automatischen Tests prüfen Auflösungsauswahl, Bildwiederholrate, Teams-Signalfilterung und manuellen Eingriff. Zusätzlich auf Windows testen: die erste Umstellung absichtlich ablaufen lassen; dann bestätigen und per Hotkey zurückschalten; zuletzt die optionale Erkennung in einem Teams-Testanruf mit der eigenen Version ausprobieren.
