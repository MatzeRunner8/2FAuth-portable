# 2FAuth portabel 9.1.0+de.2

2FAuth verwaltet 2FA-Konten und zeigt deren Einmalcodes (TOTP, HOTP, Steam) an. Diese Fassung läuft ohne Installation unter Windows (x64), komplett aus diesem Ordner. Sie ist nur auf diesem PC erreichbar.

## Starten

1. `2FAuth.exe` doppelklicken. Der Browser öffnet sich mit `http://localhost:8079`.
2. Beim ersten Start legst du mit **Registrieren** dein Konto an. Dieses Konto wird Administrator. Danach wird die Registrierung automatisch geschlossen.
3. 2FAuth erscheint als Symbol im Infobereich der Taskleiste:
   - **Linksklick:** 2FAuth im Browser öffnen
   - **Rechtsklick:** „2FAuth öffnen“, „Datenordner öffnen“ oder „Beenden“

„Beenden“ stoppt auch den Server. Ein zweiter Doppelklick auf `2FAuth.exe` öffnet nur den Browser.

## Ordner

| Ordner/Datei | Inhalt |
|---|---|
| `2FAuth.exe` | Startprogramm |
| `app\` | 2FAuth (Laravel/PHP und das fertige Vue-Frontend) |
| `php\` | PHP 8.4 (portabel, mit eigener `php.ini`) |
| `Daten\` | **deine Daten**: Datenbank, `.env` mit dem Schlüssel, Icons, Protokolle. Wird beim ersten Start angelegt. |

Für ein **Backup** sicherst du den ganzen Ordner `Daten` (bei beendetem 2FAuth). Besser ist zusätzlich ein Export aus 2FAuth heraus. **Wichtig:** In `Daten\.env` steht `APP_KEY`. Ohne diesen Schlüssel lassen sich die verschlüsselten Geheimnisse nicht mehr lesen. Wer den Ordner `Daten` hat, hat auch alle Konten, also gut aufbewahren (z. B. auf einem BitLocker-Laufwerk).

Für ein **Update** ersetzt du `2FAuth.exe`, `app\` und `php\` durch die neue Fassung. `Daten\` bleibt stehen. Die Datenbank wird beim nächsten Start automatisch angepasst.

## Einstellungen

- `Daten\2FAuth.ini`: `Port=8079`. Bei einem Portwechsel sind Passkeys (WebAuthn) an die neue Adresse neu zu binden.
- `Daten\.env`: Einstellungen von 2FAuth (siehe <https://docs.2fauth.app/getting-started/config/env-vars/>). Danach 2FAuth beenden und neu starten.

## Was gegenüber dem Original geändert ist

**Kein Nach-Hause-Telefonieren**
- Die Suche nach neuen Versionen (GitHub) ist standardmäßig aus. Einschalten unter Admin-Panel → App-Einrichtung → „Auf neue Version prüfen“.
- Das automatische Laden „offizieller“ Icons ist standardmäßig aus. Es würde bei jedem neuen Konto den Dienstnamen an jsDelivr bzw. 2fa.directory/GitHub senden. Einschalten unter Einstellungen → Optionen → „Offizielle Symbole abrufen“.
- Der QR-Scanner lädt sein WebAssembly-Modul aus 2FAuth selbst statt vom CDN fastly.jsdelivr.net. Die Inhaltsrichtlinie (CSP) erlaubt keinen fremden Server mehr.
- Tracking oder Statistik gab es im Original nicht.

**Sicherheit**
- Alle Abhängigkeiten (PHP und JavaScript) sind auf Versionen ohne bekannte Lücken gebracht. `composer audit`, `npm audit` und `pnpm audit` melden 0 Lücken.
- Der Server lauscht nur auf 127.0.0.1. Anfragen mit fremdem Hostnamen werden abgewiesen, das schützt gegen DNS-Rebinding durch Webseiten.
- Seiten anderer Websites können Abmelden, Cache leeren und Ähnliches nicht per Link auslösen.
- Hochgeladene Icons (SVG) werden abgeschottet ausgeliefert (CSP-Sandbox, `nosniff`).
- Die Geheimnisse werden ab dem ersten Konto verschlüsselt in der Datenbank gespeichert.
- Die Registrierung schließt nach dem ersten Konto. Ein Administrator kann sie wieder öffnen.
- „Im Browser öffnen“ bei QR-Codes ohne 2FA-Inhalt öffnet nur http/https-Adressen, und zwar in einem neuen Tab.
- Die eigene `php.ini` zeigt keine Fehler an und gibt in Fehlerprotokollen keine Funktionsargumente aus.

**Deutsch**
- Oberfläche auf Deutsch voreingestellt (Einstellungen → Optionen → Sprache), Zeitzone Europe/Berlin, auch die Anmeldeseite ist deutsch.
- Übersetzung korrigiert (u. a. „Registrieren“ statt „Anmelden“, „Optionen“ statt „Einstellungen“, fehlende Sprachnamen).

## Bekannte Einschränkungen

- E-Mails (Passwort vergessen, Anmelde-Benachrichtigungen) werden nicht verschickt, solange in `Daten\.env` kein SMTP-Server eingetragen ist.
- Zugriff vom Handy oder aus dem LAN ist nicht vorgesehen. Kamera und Passkeys verlangen dort HTTPS.
- Der eingebaute PHP-Server bearbeitet eine Anfrage nach der anderen. Für eine Person reicht das.
- `laragear/webauthn` (Passkeys) wird von seinem Autor nicht mehr gepflegt. Das ist im Original genauso.

## Lizenzen

- 2FAuth: GNU AGPL-3.0, © Bubka (`LICENSE-2FAuth.txt`), <https://github.com/Bubka/2FAuth>. Diese Fassung steht unter derselben Lizenz.
- 2FAuth-Components (im Frontend enthalten): AGPL-3.0 (`LICENSE-2FAuth-Components.txt`), Original <https://github.com/Bubka/2FAuth-Components>
- PHP: PHP License v3.01 (`php\license.txt`)
- Visual-C++-Laufzeit (`php\vcruntime140*.dll`, `php\msvcp140.dll`): Microsoft, weitergegeben als Teil des Programms

## Quelltext dieser Fassung

- <https://github.com/MatzeRunner8/2FAuth-portable> (Zweig `jb-de`, Ordner `portable/` für Startprogramm und Build)
- <https://github.com/MatzeRunner8/2FAuth-Components> (Zweig `jb-de`)

Inoffizielle Fassung von justbox. Sie gehört nicht zum 2FAuth-Projekt. Fehler dieser Fassung bitte unter <https://github.com/MatzeRunner8/2FAuth-portable/issues> melden, nicht beim Original.
