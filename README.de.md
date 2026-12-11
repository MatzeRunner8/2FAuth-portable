# 2FAuth portabel für Windows (inoffizieller Fork)

> **Inoffizieller Fork von justbox. Er gehört nicht zum 2FAuth-Projekt.**
> Originalprojekt, Dokumentation und Hilfe: [Bubka/2FAuth](https://github.com/Bubka/2FAuth) · [docs.2fauth.app](https://docs.2fauth.app/)
> English: [README.md](README.md)

2FAuth verwaltet 2FA-Konten und zeigt deren Einmalcodes an (TOTP, HOTP, Steam). Dieser Zweig (`jb-de`) macht aus 2FAuth 9.1.0 ein **portables Windows-Programm** für eine Person an einem PC. Es telefoniert nicht nach Hause und hat korrigierte deutsche Texte.

![2FAuth portabel: Kontenliste im dunklen Modus (Beispieldaten)](portable/docs/screenshot-accounts-de-dark.png)

Webseite: [matzerunner8.github.io/de/2fauth](https://matzerunner8.github.io/de/2fauth/)

## Herunterladen und starten

1. Das ZIP unter [Releases](https://github.com/MatzeRunner8/2FAuth-portable/releases) herunterladen und entpacken.
2. `2FAuth.exe` starten. Der Browser öffnet sich mit `http://localhost:8079`.
3. Mit **Registrieren** das eigene Konto anlegen. Es wird Administrator, danach schließt die Registrierung.

Keine Installation und keine Adminrechte nötig. Alle Daten liegen im Ordner `Daten` neben dem Programm. 2FAuth sitzt als Symbol im Infobereich: Linksklick öffnet es, „Beenden“ stoppt auch den Server. Mehr steht in der `LIESMICH.md` im ZIP.

**Wichtig:** `Daten\.env` enthält den Schlüssel `APP_KEY`, mit dem die Geheimnisse verschlüsselt sind. Den Ordner `Daten` also sichern und gut schützen.

## Was gegenüber dem Original anders ist

**Keine Verbindungen nach außen**
Tracking gab es im Original nicht, aber einige Verbindungen ins Internet:
- Die Suche nach neuen Versionen bei GitHub ist standardmäßig aus.
- „Offizielle Symbole abrufen“ ist standardmäßig aus. Sonst geht bei jedem neuen Konto der Dienstname an jsDelivr bzw. 2fa.directory/GitHub.
- Der QR-Live-Scan lädt sein WebAssembly-Modul aus 2FAuth selbst statt von `fastly.jsdelivr.net`. Die Content Security Policy erlaubt keinen fremden Server mehr.

**Sicherheit**
- Abhängigkeiten innerhalb ihrer Versionsbereiche aktualisiert: `composer audit`, `npm audit` und `pnpm audit` melden 0 bekannte Lücken. Die Upstream-Lockdatei hatte 25 Meldungen, u. a. für Laravel, Symfony, Guzzle und Carbon.
- Der eingebaute PHP-Server lauscht nur auf 127.0.0.1. Ein Router-Skript sorgt für Folgendes:
  - Anfragen mit fremdem Hostnamen werden abgewiesen (Schutz gegen DNS-Rebinding).
  - Andere Websites können Aktionen wie Abmelden nicht per Link auslösen.
  - Hochgeladene Icons werden abgeschottet ausgeliefert.
- Im portablen Modus schließt die Registrierung nach dem ersten Konto, und die Geheimnisse werden ab da verschlüsselt in der Datenbank gespeichert.
- „Im Browser öffnen“ bei QR-Codes ohne 2FA-Inhalt öffnet nur http/https-Adressen, und zwar in einem neuen Tab.
- Eigene, gehärtete `php.ini`.

**Deutsch**
- Deutsch und die Zeitzone Europe/Berlin sind voreingestellt. Die Anmeldeseite ist ebenfalls deutsch.
- 110 falsche deutsche Texte korrigiert, z. B. stand „Anmelden“, wo „Registrieren“ gemeint war, „QR blinken“ und „Aktien“ statt „Freigaben“.
- Der fehlende Sprachname für `zh-TW` ist ergänzt.

**Portabel** (Ordner `portable/`)
- `2FAuth.exe`: kleines Startprogramm für den Infobereich (.NET Framework 4.8, in Windows enthalten).
  - Legt den Datenordner an und passt die Datenbank an.
  - Startet `php -S` und beendet den Server beim Beenden mit (Job-Objekt).
- Dazu gehören `router.php`, `php.ini`, `build-portable.ps1` (baut den Ordner und das ZIP aus `HEAD`) und `LIESMICH.md`.

## Selbst bauen

Benötigt werden:
- PHP 8.4 NTS x64
- Composer
- Node.js
- Visual Studio (Roslyn-`csc`)
- [MatzeRunner8/2FAuth-Components](https://github.com/MatzeRunner8/2FAuth-Components), Zweig `jb-de`, neben diesem Repository ausgecheckt

```powershell
npm ci; npm run build
.\portable\build-portable.ps1 -PhpDir <php-Ordner> -Composer <composer.phar> -Out <Zielordner>
```

## Lizenz

- 2FAuth steht unter der GNU AGPL-3.0 © Bubka ([LICENSE](LICENSE)). Die Änderungen in diesem Fork stehen unter derselben Lizenz. Die `composer.json` des Originals nennt zwar MIT, maßgeblich ist aber die LICENSE-Datei.
- Die Frontend-Komponenten ([2FAuth-Components](https://github.com/MatzeRunner8/2FAuth-Components)) stehen ebenfalls unter AGPL-3.0.
- Das Release-ZIP enthält außerdem PHP (PHP License v3.01) und die Laufzeit-DLLs von Microsoft Visual C++.

Wer das Originalprojekt unterstützen möchte: [Ko-fi von Bubka](https://ko-fi.com/bubka).
