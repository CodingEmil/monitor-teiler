# MonitorTeiler für Windows

MonitorTeiler schaltet einen Ultrawide-Monitor vor der Bildschirmfreigabe auf eine kleinere Auflösung um. Es läuft im Infobereich neben der Uhr und benötigt keine Administratorrechte.

## Starten

1. `MonitorTeiler.exe` aus dem [aktuellen GitHub-Release](https://github.com/CodingEmil/monitor-teiler/releases/latest) herunterladen und starten. Alternativ `MonitorTeiler-Windows-x64.7z` herunterladen und entpacken. Die EXE ist für Intel/AMD 64 Bit und benötigt weder einen Installer noch ein separates .NET. Ist das Monitor-Symbol nicht sichtbar, auf den Pfeil neben der Uhr klicken.
2. Rechtsklick auf das Symbol → **Einstellungen**. Monitor und Freigabeauflösung wählen, z. B. **1920 × 1080** für gut lesbare Freigaben. Zur Auswahl stehen die Auflösungen, die der Grafiktreiber meldet.
3. **Strg+Alt+F9** drücken, auf das Symbol doppelklicken oder **Präsentationsmodus** im Menü wählen. Beim ersten Wechsel auf diesen Modus innerhalb von **15 Sekunden** auf **Behalten** klicken; sonst stellt MonitorTeiler die vorherige Auflösung wieder her.
4. Dieselbe Aktion stellt Auflösung und Bildwiederholrate wieder her, die vor dem Wechsel aktiv waren. **Beenden** im Menü stellt sie ebenfalls wieder her. Beim Wechsel kann das Bild kurz schwarz werden oder Windows kann Fenster neu anordnen. Wenn das Bild gestreckt erscheint, beim Monitor oder Grafiktreiber die Skalierung mit beibehaltenem Seitenverhältnis wählen.

## Teams-Automatik (optional)

Nach einem erfolgreichen manuellen Test in den Einstellungen **Teams-Freigaben automatisch erkennen (experimentell)** einschalten. Die App sucht lokal in Teams-Desktopfenstern nach dem zugänglichen Bedienelement **Freigabe beenden** / **Stop sharing**. Bei einem stabil erkannten Beginn schaltet sie auf den bestätigten Modus. Fehlt das Signal für mindestens zwölf Sekunden in auswertbaren Abfragen, stellt sie einen automatisch aktivierten Modus zurück. Manuell aktivierte Modi werden weiterhin manuell beendet.

Teams stellt dafür keine stabile Freigabe-Schnittstelle bereit. Je nach Teams-Version, eingeblendeter Leiste und Fensterzustand kann die Automatik den Start oder das Ende verpassen oder eine versteckte Leiste als Ende werten. Ist Teams nicht auswertbar, wird nicht allein deswegen zurückgeschaltet. Teams im Browser wird nicht unterstützt; die Erkennung unterscheidet Fensterfreigaben nicht von Bildschirmfreigaben und wechselt immer den in MonitorTeiler gewählten Monitor. Im Zweifel die Automatik wieder ausschalten und den Hotkey verwenden. Die App greift nicht auf Bildschirmaufnahmen, Teams-Konten oder Meeting-Inhalte zu.

Der Moduswechsel wird nicht als neue Standardauflösung in die Registry geschrieben. Wird die App gewaltsam beendet, kann sie nicht mehr aktiv zurückschalten; bei Bedarf die Windows-Anzeigeeinstellungen verwenden. Einstellungen werden in `%LOCALAPPDATA%\MonitorTeiler\settings.json` gespeichert.

## Selbst bauen und prüfen

Mit dem .NET 10 SDK (Build auch unter Linux möglich):

```sh
dotnet run --project tests/MonitorTeiler.Tests -c Release
dotnet publish src/MonitorTeiler -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist/win-x64
```

Die automatischen Tests prüfen Auflösungsauswahl, Bildwiederholrate, Teams-Signalfilterung und manuellen Eingriff. Zusätzlich auf Windows testen: die erste Umstellung absichtlich ablaufen lassen; dann bestätigen und per Hotkey zurückschalten; zuletzt die optionale Erkennung in einem Teams-Testanruf mit der eigenen Version ausprobieren.
