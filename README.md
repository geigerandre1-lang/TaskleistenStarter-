# Taskleisten-Starter

Grafischer Starter für die Windows-Taskleiste. Jede Instanz hat ein eigenes Menü mit Programmen, einen eigenen Namen und ein eigenes Symbol. Die Oberfläche ist auf Deutsch.

## Voraussetzungen

- Windows 10 oder Windows 11 (bzw. Windows Server mit Desktop)
- Zum Bauen: .NET 8 SDK
- Die fertige Veröffentlichung ist self-contained und braucht keine extra .NET-Installation

## Bauen und starten

Im Projektordner:

```powershell
dotnet test
dotnet build
dotnet run --project src\TaskleistenStarter\TaskleistenStarter.csproj -- --profile service
```

Self-contained veröffentlichen:

```powershell
powershell -ExecutionPolicy Bypass -File scripts\Publish.ps1
```

Danach liegt die Anwendung unter `dist\TaskleistenStarter\TaskleistenStarter.exe`.

## Installation

1. `scripts\Publish.ps1` ausführen.
2. `dist\TaskleistenStarter\Install.ps1` starten, oder:

```powershell
powershell -ExecutionPolicy Bypass -File dist\TaskleistenStarter\Install.ps1
```

Nach dem Entpacken einer ZIP reicht derselbe Befehl im entpackten Ordner, auch wenn Windows einen zweiten Unterordner `TaskleistenStarter` angelegt hat:

```powershell
powershell -ExecutionPolicy Bypass -File .\Install.ps1
```

Die Installation kopiert die Dateien nach `%LOCALAPPDATA%\Programs\TaskleistenStarter`, legt die Beispielprofile an und erzeugt Desktop-Verknüpfungen.

Ohne Installer kann `TaskleistenStarter.exe` direkt gestartet werden. Beim ersten Start legt das Programm die Beispielprofile selbst an.

Wenn der Starter nicht öffnet, die Datei `%LOCALAPPDATA%\TaskleistenStarter\launch-last-error.txt` prüfen. Eine von Hand beschädigte `config.json` verhindert sonst den Start.

## An die Taskleiste anheften

Windows erlaubt das Anheften nur über eine Verknüpfung:

1. Desktop-Verknüpfung der gewünschten Instanz erzeugen (Installer, Profilauswahl oder Einstellungen → „Verknüpfung auf dem Desktop“).
2. Rechtsklick auf die Verknüpfung → **An Taskleiste anheften**.
3. Die angeheftete Schaltfläche öffnet das Menü genau dieser Instanz.

Jede Instanz setzt eine eigene AppUserModelID. Dadurch bleiben Octoplant 1–4, TIA Portal und Service-Programme in der Taskleiste getrennt.

## Mehrere Instanzen

Start mit Profilschalter:

```text
TaskleistenStarter.exe --profile octoplant-1
TaskleistenStarter.exe --profile tia-portal
TaskleistenStarter.exe --profile service
```

Ohne `--profile` erscheint eine Auswahl. Neue Instanzen lassen sich dort anlegen.

Die Konfiguration liegt getrennt je Instanz unter:

```text
%APPDATA%\TaskleistenStarter\profiles\<profilkennung>\config.json
```

Eine Änderung an Octoplant 1 verändert Octoplant 2 nicht.

## Programme konfigurieren

In der geöffneten Instanz **Einstellungen** wählen. Pro Eintrag speichert das Programm:

- Programmpfad (`.exe`, `.lnk` oder vergleichbar)
- Beschreibung
- Symbol
- ob normal gestartet werden darf
- ob als Administrator gestartet werden darf
- ob der einfache Klick den Administratorstart verwendet

Zusätzlich gibt es die Instanz-Option **Administratorstart auch für Programme erlauben, die nicht in der Liste stehen**. Dann erscheint im Menü **Anderes Programm…**.

## Administratorstart ohne erneute Abfrage

Windows zeigt normalerweise bei jedem Administratorstart eine UAC-Abfrage. Der Taskleisten-Starter umgeht UAC nicht und speichert keine Kennwörter.

Einmalige Einrichtung:

1. Eine Instanz öffnen.
2. **Einstellungen**.
3. **Admin-Helfer jetzt einrichten…**
4. Die normale Windows-UAC-Abfrage bestätigen.

Dabei passiert Folgendes:

- Der Helfer `TaskleistenStarter.AdminHelper.exe` wird nach `%ProgramFiles%\TaskleistenStarter` kopiert.
- In der Windows-Aufgabenplanung entsteht die Aufgabe `TaskleistenStarter-AdminHelper` mit höchsten Rechten für das angemeldete Benutzerkonto, auch wenn die UAC-Abfrage mit einem anderen Administratorkonto bestätigt wurde.
- Das angemeldete Konto erhält das Recht, diese Aufgabe zu starten.
- Die Aufgabe erhält den Warteschlangenordner des angemeldeten Kontos. Der Helfer liest die Anfrage dort und schreibt das Ergebnis zurück.
- Spätere freigegebene Administratorstarts starten diese Aufgabe. Windows fragt dann nicht erneut, wenn der Helfer selbst mit Administratorrechten läuft.
- Läuft der Helfer nur mit normalen Rechten, startet er das Programm nicht als Administrator. Der Starter verwendet dann die normale Windows-Abfrage.
- Ein erfolgreicher Administratorstart ist an der Fensterzeile erkennbar, zum Beispiel `Administrator: C:\Windows\System32\cmd.exe`.
- Wenn die Aufgabe für ein anderes Konto eingetragen ist, wartet der Starter nicht 20 Sekunden. Er meldet das und verwendet die normale Windows-Abfrage.
- Wenn die Aufgabe vorhanden ist, der Start aber scheitert, steht der Grund in `%LOCALAPPDATA%\TaskleistenStarter\admin-last-error.txt`.

Der Helfer startet nur:

- Einträge, die im jeweiligen Profil den Administratorstart erlauben, oder
- zur Laufzeit gewählte Programme, wenn die Checkbox für nicht konfigurierte Programme gesetzt ist.

Ist der Helfer nicht eingerichtet, fällt der Start auf die normale UAC-Abfrage zurück.

Entfernen: Einstellungen → **Admin-Helfer entfernen…** (wieder mit UAC).

## Die drei Anwendungsfälle

### 1. Octoplant – vier Instanzen

Profile: `octoplant-1` bis `octoplant-4`.

Jede Instanz hat einen Eintrag mit Platzhalterpfad:

```text
C:\Program Files\Octoplant\Octoplant.exe
```

Den echten Pfad in den Einstellungen setzen. Ein Klick startet normal. Rechtsklick bietet zusätzlich **Als Administrator starten**, z. B. für Updates.

Wenn Octoplant je Instanz eigene Argumente braucht, diese im Feld **Argumente** eintragen.

### 2. TIA Portal – Versionen V14 bis V21

Profil: `tia-portal`.

Das Menü listet die Versionen. Typische Platzhalter:

```text
C:\Program Files\Siemens\Automation\Portal V17\Bin\Siemens.Automation.Portal.exe
```

V15.1 verwendet `Portal V15_1`. Nicht installierte Versionen können gelöscht oder der Pfad angepasst werden. Der Benutzer wählt die Version im Menü.

### 3. Service-Programme

Profil: `service`.

Voreinstellung: Eingabeaufforderung, PowerShell und Task-Manager, Standardstart als Administrator. Die Checkbox für nicht konfigurierte Programme ist hier eingeschaltet.

## Grenzen

- Das automatische Anheften an die Taskleiste ist unter aktuellem Windows gesperrt; das Anheften bleibt ein manueller Schritt.
- Platzhalterpfade müssen auf dem Zielrechner geprüft werden.
- Der Admin-Helfer gilt für das angemeldete Windows-Konto. Die UAC-Abfrage darf mit einem anderen Administratorkonto bestätigt werden.
- Ohne einmalige Einrichtung bleibt jeder Administratorstart bei der normalen UAC-Abfrage.
