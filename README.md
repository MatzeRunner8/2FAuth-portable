# 2FAuth portable for Windows (unofficial fork)

> **This is an unofficial fork by justbox – not affiliated with the 2FAuth project.**
> Original project, documentation and support: [Bubka/2FAuth](https://github.com/Bubka/2FAuth) · [docs.2fauth.app](https://docs.2fauth.app/)
> Deutsch: [README.de.md](README.de.md)

This branch (`jb-de`) turns 2FAuth 9.1.0 into a **portable Windows app** for one person on one PC, with privacy-safe defaults and fixed German texts. The upstream README follows further below.

![2FAuth portable: account list in dark mode (example data)](portable/docs/screenshot-accounts-en-dark.png)

**Download:** [Releases](https://github.com/MatzeRunner8/2FAuth-portable/releases) · **Website:** [matzerunner8.github.io/2fauth](https://matzerunner8.github.io/2fauth/) – unzip, start `2FAuth.exe`, register your account in the browser (`http://localhost:8079`). No installation, no admin rights; all data stays in the folder `Daten` next to the program.

### What is different from upstream

**No phoning home** (there was no tracking upstream, but some outgoing connections)
- GitHub release check: off by default
- "Get official icons": off by default (it sends the service name of every new account to jsDelivr or 2fa.directory/GitHub)
- QR live scan: the ZXing WebAssembly decoder is served by 2FAuth itself instead of `fastly.jsdelivr.net`; the Content Security Policy allows no third-party host

**Security**
- Dependencies updated within their version ranges: `composer audit`, `npm audit` and `pnpm audit` report 0 known vulnerabilities (upstream lock file: 25 advisories, e.g. Laravel, Symfony, Guzzle, Carbon)
- PHP's built-in server listens on 127.0.0.1 only; a router script rejects foreign `Host` headers (DNS rebinding), blocks cross-site GET requests to routes with side effects and serves uploaded icons sandboxed with `nosniff`
- Portable mode: after the first (admin) account, registration is closed and database encryption of the secrets is switched on
- "Open in browser" for non-2FA QR codes opens only http/https URLs in a new tab without opener
- Hardened `php.ini` (no error display, no function arguments in traces)

**German**
- German UI and time zone Europe/Berlin preset; 110 wrong German strings fixed (e.g. "Registrieren" was "Anmelden"); missing `zh-TW` language label added

**Portable packaging** (`portable/`)
- `2FAuth.exe`: small tray launcher (.NET Framework 4.8) that prepares the data folder, runs migrations, starts `php -S` and stops it on exit (job object)
- `router.php`, `php.ini`, `build-portable.ps1` (builds the folder and the ZIP from `HEAD`), `LIESMICH.md`
- `TWOFAUTH_DATA_DIR` keeps `.env` and `storage` outside the app folder

### Building

Needs PHP 8.4 NTS x64, Composer, Node.js, Visual Studio (Roslyn `csc`) and [MatzeRunner8/2FAuth-Components](https://github.com/MatzeRunner8/2FAuth-Components) (branch `jb-de`) checked out next to this repository:

```powershell
npm ci; npm run build                       # frontend -> public/build (committed)
.\portable\build-portable.ps1 -PhpDir <php> -Composer <composer.phar> -Out <target>
```

### License

2FAuth is licensed under the GNU AGPL-3.0 © Bubka ([LICENSE](LICENSE)); the changes in this fork are released under the same license. The frontend components ([2FAuth-Components](https://github.com/MatzeRunner8/2FAuth-Components)) are AGPL-3.0 as well. (Upstream's `composer.json` says MIT, but the LICENSE file is the AGPL.) The release ZIP contains PHP (PHP License v3.01) and the Microsoft Visual C++ runtime DLLs.

---

# 2FAuth

![Docker build status](https://img.shields.io/github/actions/workflow/status/bubka/2fauth/ci-docker-test.yml?branch=master&style=flat-square)
![https://codecov.io/gh/Bubka/2FAuth](https://img.shields.io/codecov/c/github/Bubka/2FAuth?style=flat-square)
![https://github.com/Bubka/2FAuth/blob/master/LICENSE](https://img.shields.io/github/license/Bubka/2FAuth.svg?style=flat-square)

A web app to manage your Two-Factor Authentication (2FA) accounts and generate their security codes

![screens](https://user-images.githubusercontent.com/858858/100485897-18c21400-3102-11eb-9c72-ea0b1b46ef2e.png)

[**2FAuth Demo**](https://demo.2fauth.app/)  
Credentials (login - password) : `demo@2fauth.app` - `demo`

## Purpose

2FAuth is a web based self-hosted alternative to One Time Passcode (OTP) generators like Google Authenticator, designed for both mobile and desktop.

It aims to ease you perform your 2FA authentication steps whatever the device you handle, with a clean and suitable interface.

I created it because :

* Most of the UIs for this kind of apps show tokens for all accounts in the same time with stressful countdowns (in my opinion)
* I wanted my 2FA accounts to be stored in a standalone database I can easily backup and restore (did you already encountered a smartphone loss with all your 2FA accounts in Google Auth? I did...)
* I hate taking out my smartphone to get an OTP when I use a desktop computer
* I love coding and I love self-hosted solutions

## Main features

* Manage your 2FA accounts and organize them using Groups
* Scan and decode any QR code to add account in no time
* Add custom account without QR code thanks to an advanced form
* Edit accounts, even the imported ones
* Generate TOTP and HOTP security codes and Steam Guard codes

2FAuth is currently fully localized in English and French. See [Contributing](#contributing) if you want to help on adding more languages.

## Security

2FAuth provides several security mechanisms to protect your 2FA data as best as possible.

### Multi-user app

You have to create a user account and authenticate yourself to use the app. Since version 4.0, you have the ability to allow multiple user accounts for different people. You can allow public registration, limit registration by email domain name, or turn registration off alltogether. You can also limit registration to SSO only. 

### Modern authentication

You can sign in 2FAuth using a security key like a Yubikey or a Titan key and disable the traditional login form.

### Data encryption

Sensitive data stored in the database can be encrypted to protect them against db compromise. Encryption is provided as an option which is disabled by default. It is strongly recommended to backup the APP_KEY value of your .env file (or the whole file) when encryption is On.

### Auto logout

2FAuth automatically log you out after an inactivity period to prevent long life session. The auto logout can be deactivated or triggered when a security code is copied.

### RFC compliance

2FAuth generates OTP according to RFC 4226 (HOTP Algorithm) and RFC 6238 (TOTP Algorithm) thanks to [Spomky-Labs/OTPHP](https://github.com/Spomky-Labs/otphp) php library.

## Requirements

* [![Requires PHP8](https://img.shields.io/badge/php-^8.4-red.svg?style=flat-square)](https://secure.php.net/downloads.php)
* See [Laravel server requirements](https://laravel.com/docs/installation#server-requirements)
* Any database [supported by Laravel](https://laravel.com/docs/database)

## Installation guides

* [Self-hosted server](https://docs.2fauth.app/getting-started/installation/self-hosted-server/)

* [Docker (cli)](https://docs.2fauth.app/getting-started/installation/docker/docker-cli/)

* [Docker (compose)](https://docs.2fauth.app/getting-started/installation/docker/docker-compose/)

* [Heroku](https://docs.2fauth.app/getting-started/installation/heroku/)

## Upgrading

* [Upgrade guide](https://docs.2fauth.app/getting-started/upgrade/)

## Migration

2FAuth supports importing from the following formats: 2FAuth (JSON), Google Auth (QR code), Aegis Auth (JSON, plain text), 2FAS Auth (JSON)

* [Import guide](https://docs.2fauth.app/getting-started/usage/import/)

## Contributing

You can contribute to 2FAuth in many ways:

* By [reporting bugs](https://github.com/Bubka/2FAuth/issues/new?template=bug_report.md), or even better, by submitting a fix with a pull request on the *dev* branch.
* By [suggesting enhancement or new feature](https://github.com/Bubka/2FAuth/issues/new?template=feature_request.md). Please have a look to the [2FAuth development project](https://github.com/users/Bubka/projects/1), maybe your idea is already there.
* By correcting or completing translations in a language you speak, using the [Crowdin platform](https://crowdin.com/project/2fauth). Ask for your language if this one is lacking.

## License

[AGPL-3.0](https://www.gnu.org/licenses/agpl-3.0.html)
