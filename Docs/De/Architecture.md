# Architektur von RCynQ

[English](../En/Architecture.md) · **Deutsch** · [Español](../Es/Architecture.md) · [Français](../Fr/Architecture.md) · [Português](../Pt/Architecture.md) · [Русский](../Ru/Architecture.md)

## Knoten

Ein Programm erfüllt drei Rollen; die Rolle wird in der Konfiguration gewählt.

| Rolle | Was sie ist | Was sie tut |
|---|---|---|
| **Workstation** | Der Rechner, auf dem Sie arbeiten | Hält Arbeitskopien, holt Branches, sendet und empfängt Patches |
| **Origin** | Der Rechner mit den privaten Repositories | Bietet seine Repositories an, empfängt und sendet Patches |
| **Relay** | Ein Rechner, den beide Enden erreichen | Leitet SSH-Verbindungen weiter. Hat kein Repository, sieht keinen Inhalt |

Eine Kette ist `Workstation → Relay(s) → Origin`. Ohne Relay verbinden sich die beiden Enden direkt.

**Workstation-Profile.** Eine Workstation kann für mehrere Aufträge arbeiten, jeder mit eigenem Origin, eigenen Relays, Routen, Repositorys, Schlüsseln und eigenem Verlauf. Ein Profil ist eine Knotenkonfiguration mit eigenem Datenordner. Es läuft nur das aktive Profil: Ein Wechsel beendet den Dienst des einen Profils und startet ihn mit der Konfiguration des anderen. Die Rolle gehört dem Programm: Bei zwei oder mehr Profilen bleibt sie Workstation. Die Befehlszeile arbeitet mit dem aktiven Profil, `--profile <Name oder ID>` wählt ein anderes, und ein ausdrückliches `--config` oder `RCYNQ_CONFIG` schaltet die Profile ab.

## Regel: das Repository auf Origin wird nur gelesen

- RCynQ pusht nie und legt in einem Git-Repository auf Origin keinen eigenen Commit, kein Remote, keine Einstellung und keine Referenz an; den Index aktualisiert es nicht (Git läuft mit `GIT_OPTIONAL_LOCKS=0`).
- Der Arbeitsbaum und der ausgecheckte Branch auf Origin ändern sich nur durch das, was der Benutzer gesendet hat: die Dateien eines Patches oder, wenn Origin Commits annimmt, die eigenen Commits des Benutzers, auf die der Branch vorgespult wird. Das Reflog des Branches behält dieses Vorspulen, sodass einfaches Git es rückgängig macht.
- Das Speichern, Anwenden oder Entfernen einer Patch-Datei auf dem Origin ist eine eigene Handlung des Nutzers auf diesem Knoten: Sie ändert nur Dateien des Arbeitsverzeichnisses. Der Patch entsteht in einem privaten Index und Objektverzeichnis, unter `.git` wird also nichts geschrieben, und was dort von Hand vorgemerkt wurde, bleibt vorgemerkt.
- Alles, was Origin speichert (die Liste der Repositories, die Synchronisationsbasis, den Verlauf, Sicherungen, Commits, die auf das Anwenden warten), liegt in `syncbridge.json` und im Datenordner des Knotens.
- Git-Verwaltung (das Repository in einem leeren Ordner anlegen, das Remote `rcynq`, `refs/remotes/rcynq/*`, Fast-Forward bei Pull) findet nur in der Arbeitskopie auf der Workstation statt.

End-to-End-Tests vergleichen jede Datei unter `.git` vor und nach dem Registrieren, Wechseln, Bereitstellen und Untersuchen eines Repositorys sowie vor und nach einer Lieferung von Commits, die abgelehnt wird oder warten muss.

## Kanäle

Beide Kanäle verwenden dieselbe Verbindung und dieselbe Berechtigung.

**Git-Kanal (Origin → Workstation).** Die Workstation nennt ein Repository und die Commits, die sie bereits hat. Origin antwortet mit einem inkrementellen Git-Bundle. Die Workstation holt es nach `refs/remotes/rcynq/*` und macht einen Fast-Forward. Es wird nie etwas gepusht. Danach listet Origin alle seine Branches auf, und `refs/remotes/rcynq/*` wird an diese Liste angeglichen: Ein Bundle trägt nur Branches mit neuen Commits, daher kommen ein Branch, der an einem Commit angelegt wurde, den die Workstation schon hat, ein zurückgesetzter und ein gelöschter Branch auf diesem Weg an. Ein Pull lässt den aktuellen Branch `rcynq/<Branch>` folgen, damit Git ihn mit Origin vergleicht und nicht mit einem Remote, das dieser Computer nicht erreicht.

**Branches wechseln (Workstation).** Die Registerkarte „Branches“ listet `refs/heads/*` und `refs/remotes/rcynq/*` nach Namen: von Origin geholt (beide vorhanden), noch nicht geholt (nur `rcynq/<Name>`; ein Wechsel legt dort den lokalen Branch an und lässt ihn `rcynq/<Name>` folgen) und nur lokal. Ein Wechsel führt `git switch` in der Arbeitskopie der Workstation unter der Sperre des Arbeitsverzeichnisses aus, und die Sync-Basis folgt dem neuen Branch. Nicht committete Änderungen werden nur auf Wunsch des Benutzers mitgenommen (ein einfaches `git switch`, das lieber ablehnt als überschreibt) oder zuerst gespeichert: ihr Patch gegen `HEAD` wird in die vom Benutzer gewählte Datei geschrieben, durch umgekehrtes Anwenden entfernt und wieder eingespielt, wenn Git den Wechsel danach ablehnt. Nach einem Wechsel mit gespeicherten Änderungen bietet die Oberfläche an, genau diesen Patch auf dem neuen Branch anzuwenden; Git wendet ihn ganz oder gar nicht an, Änderungen, die nicht passen, bleiben also in der Datei. Ein abgekoppeltes `HEAD`, dessen Commits kein Branch, kein Remote-Tracking-Branch und kein Tag hält, wird nie verlassen. Nach jedem Fetch hält die Workstation den auf Origin ausgecheckten Branch als `refs/remotes/rcynq/HEAD` fest, wie `origin/HEAD`; die Registerkarte warnt, wenn der aktuelle Branch davon abweicht, denn ein Patch landet in dem auf Origin ausgecheckten Branch. Origin wird weder gefragt noch berührt. Der Wechsel antwortet, sobald Git fertig ist; die Synchronisationsbasis folgt dem neuen Commit im Hintergrund.

**Patch-Kanal (beide Richtungen).** Ein Patch ist der Unterschied zwischen dem Arbeitsverzeichnis und der *Synchronisationsbasis* — dem, was der andere Knoten bekanntlich hat. Die Synchronisationsbasis wird automatisch aus dem Git-Commit gebildet, den beide Knoten teilen, plus den bereits ausgetauschten Dateien. Zustellung: ein signiertes Manifest, dann jede Datei nach ihrem SHA-256, dann ein Commit, der alles oder nichts anwendet. Ein Konflikt wird gelöst, indem man die lokale Datei behält, die eingehende übernimmt (mit Sicherung), einen Drei-Wege-Merge mit Git ausführt oder ein externes Merge-Tool verwendet, das in den Einstellungen gewählt wird (VS Code, Visual Studio, JetBrains-IDEs, KDiff3, Meld, WinMerge, Beyond Compare, P4Merge, TortoiseGitMerge oder ein beliebiges anderes, beschrieben durch seine Befehlszeile). Mit einem Merge-Tool führt Git Änderungen an verschiedenen Stellen selbst zusammen, die Dateien mit kollidierenden Bearbeitungen öffnen sich nacheinander im Tool, und geschrieben wird erst, wenn alle Dateien zusammengeführt sind; eine Zusammenführung gegen eine lokale Datei, die sich inzwischen geändert hat, wird abgelehnt. Ändert sich der gemeinsame Commit (ein Pull, ein Commit auf dem Origin, ein Wechsel des Branches), werden nur die Dateien, in denen sich die beiden Commits unterscheiden, und die ausgetauschten Dateien neu in die Synchronisationsbasis geschrieben; eine geänderte `.gitattributes` exportiert sie vollständig.

**Diff und ein Teil der Änderungen.** Der Diff einer geänderten Datei vergleicht sie mit ihrer Kopie in der Synchronisationsbasis und braucht nur diese zwei Dateien: kein Git, kein Netz, kein Durchlauf des Arbeitsverzeichnisses. RCynQ berechnet ihn selbst (Myers-Algorithmus, zeilenweise, `\r\n` und `\n` gleich) und zeigt ihn im eigenen Fenster oder im Merge-Tool der Einstellungen, das eine schreibgeschützte Kopie der Basisdatei erhält. Um einen Teil der Änderungen zu senden, wählt der Benutzer sie; der Knoten speichert die entstehende Fassung (die Basisdatei mit nur den gewählten Änderungen, jede Zeile mit ihrem eigenen Zeilenende) in seiner Datenbank zusammen mit den Hashes der Basisdatei und der Arbeitsdatei, auf denen sie beruht. Ein Patch trägt dann diese Fassung statt der Arbeitsdatei, und nach der Zustellung wird sie zur Synchronisationsbasis, sodass der Rest der Änderungen ausstehend bleibt. Das Arbeitsverzeichnis wird nie verändert. Eine Auswahl auf einer Basisdatei, die sich seitdem geändert hat, wird verworfen und gemeldet, denn ihr Senden würde beim anderen Knoten zurücknehmen, was er inzwischen erhalten hat.

**Beobachtung des Arbeitsverzeichnisses (Workstation und Origin).** Der Dienst beobachtet das Arbeitsverzeichnis über die Benachrichtigungen des Betriebssystems und sieht es etwa eine Sekunde nach der letzten Änderung erneut an; eine lange Folge von Änderungen (ein Build) wird spätestens zehn Sekunden nach ihrem Beginn angesehen. Änderungen ignorierter Dateien und der inneren Dateien von Git zählen nicht; ein Commit, ein Checkout oder ein Fetch zählt, über `HEAD` und die Refs. Ist ein Durchgang fertig, werden die Clients benachrichtigt und lesen sein Ergebnis, ohne einen weiteren Durchgang anzufordern, sodass die Liste der geänderten Dateien den Bearbeitungen folgt, ohne dass **Aktualisieren** gedrückt werden muss. Mit einer Git-Sync-Basis fragt ein Durchgang Git einmal, welche Dateien sich vom Commit unterscheiden, und liest nur diese Dateien auf beiden Seiten, nicht die ganzen Bäume. Die Beobachtung liest nur, das Repository auf einer Origin bleibt also, wie es ist. Ein Verzeichnis, das sich nicht beobachten lässt (unter Linux: die Grenze der inotify-Watches), wird protokolliert, und seine Änderungen werden gesehen, wenn der Zustand abgefragt wird.

**Eine Datei verwerfen.** Nur eine Workstation verwirft, und nur wenn der Benutzer es bestätigt: der Dienst stellt die Datei aus dem Git-Index wieder her (`git checkout -- <path>`), die vorgemerkten Änderungen bleiben also, und löscht eine Datei nur, wenn Git selbst sie als nicht verfolgt führt; eine ignorierte Datei oder ein Pfad, den Git nicht kennt, wird abgelehnt. Dabei wird die Sperre des Arbeitsverzeichnisses gehalten, und eine Auswahl der Änderungen der Datei wird mit ihnen vergessen.

**Patch-Dateien (Workstation und Origin).** Die Schaltfläche **Patch speichern** auf dem Tab „Synchronisation“ oder `rcynq patch save <file>` schreibt die geänderten Dateien in eine gewöhnliche `.patch`-Datei, die `git apply` versteht: im Auswahlmodus die angehakten Dateien, sonst alle. Der Patch entsteht gegen den Commit, mit dem der Tab vergleicht. Ist **Änderungen im Arbeitszweig behalten** ausgeschaltet oder `--discard` gesetzt, werden die Änderungen entfernt, indem dieselbe Datei rückwärts angewendet wird, und zwar erst, nachdem sie geschrieben ist: Spätere Bearbeitungen an anderen Stellen bleiben, und auf einer Workstation verlassen die Dateien auch den Index. **Patch anwenden** auf dem Tab „Branches“ oder `rcynq patch apply <file>` bringt einen Patch ins Arbeitsverzeichnis: Der Nutzer wählt die Dateien in einer flachen Liste oder einem Baum (`rcynq patch files <file>` listet sie, `--path` wählt sie), nichts wird vorgemerkt oder committet, und das Ergebnis erscheint als gewöhnliche lokale Änderung. Ein Patch passt entweder ganz oder ändert nichts, und der Grund wird für den Nutzer formuliert. Git lehnt Pfade aus dem Arbeitsverzeichnis heraus und nach `.git` ab. In der Anwendung laufen die Bytes über die API, sodass kein Pfad des Clients den Dienst erreicht, und jede Verwendung hinterlässt einen Eintrag mit dem SHA-256 der Datei im Protokoll des Dienstes; der Befehl `rcynq` erledigt dieselbe Arbeit in seinem eigenen Prozess an den Dateien des Knotens. Eine Patch-Datei erreicht den anderen Knoten nicht von selbst: Sie wird wie jede andere Änderung gesendet.

**Lieferung von Commits (Workstation → Origin).** Auf der Workstation vorbereitete Commits (Cherry-Picks, Merges) kommen unverändert auf Origin an: dieselben Hashes, Autoren und dieselbe Reihenfolge. Die Workstation sendet einen Block ihrer nicht gesendeten Commits, der mit dem ältesten beginnt, als Git-Bundle mit einem signierten Umschlag; die Patch-Sitzung trägt ihn. Origin nimmt ihn nur an, wenn der Benutzer **Commits von der Workstation annehmen** eingeschaltet hat, nur für den ausgecheckten Branch und nur, wenn dessen `HEAD` der Commit ist, auf dem der Block aufbaut; sonst lehnt es sofort ab. Die Objekte werden in eine Quarantäne im Datenordner des Knotens entpackt und mit der signierten Liste verglichen (die Kette der ersten Eltern, jeder Pfad, den ein Commit berührt); erst dann werden die Packs nach `.git` verschoben und der Branch vorgespult. Scheitert das Vorspulen, werden die Packs wieder herausgenommen. Solange der Arbeitsbaum von Origin Änderungen hat, warten die Commits: Der Benutzer wendet sie dort an oder lehnt sie ab, und Patches mit Dateien werden so lange abgelehnt. Nach dem Anwenden bringt ein Fetch die Workstation auf den Stand von Origin. Solange ein Branch direkt auf dem Commit von Origin aufbaut, sind seine Commits keine zu sendenden Änderungen: Der Patch-Kanal bietet nur an, was nicht committet ist, weiterhin gegen den Stand, den Origin hat. Eine Workstation nimmt nicht gesendete Commits (Soft, Mixed, Hard) nur zurück, wenn ihr Arbeitsbaum keine Änderungen hat.

## Wie ein Knoten Verbindungen annimmt

| Modus | Weg | Die Gegenstelle wird geprüft durch |
|---|---|---|
| SSH-Server | `ssh -L` zum Loopback-Port des Knotens, über die Relays als Sprungrechner | Festgelegten SSH-Hostschlüssel; einem ohne Fingerabdruck hinzugefügten Nachbarn wird bei der ersten Verbindung vertraut |
| Eigener TLS-Port (Standard `18444`) | Direkt zum Port oder über eine SSH-Weiterleitung, die auf dem letzten Relay endet | Festgelegten Fingerabdruck des Zertifikats |

Ein Relay verwendet immer seinen SSH-Server. Schlüssel in `authorized_keys` dürfen nur Ports weiterleiten und keine Befehle ausführen: auf einem Endpunkt zum lokalen RCynQ-Port, auf einem Relay zu den nächsten Knoten auf dem Weg. Nur ein Knoten, zu dem eine Verbindung führt, erhält eine Zeile. Wird ein Knoten aus der Liste entfernt, wird er mit seinen Schlüsseln vergessen (seine Patches werden nicht mehr angenommen) und seine Zeile aus `authorized_keys` genommen, mit Administratorrechten, wenn die Datei sie verlangt; auf einem Relay verlieren auch die anderen Knoten den Weg zu ihm. Um ihn wieder zu verbinden, wird seine Datei erneut importiert oder er tritt mit einer Einladung bei.

Die lokale API eines Knotens lauscht nur auf Loopback (Standard `18443`) und verlangt ein Token, das im Datenordner liegt.

## Routen zu einem Knoten

Ein Knoten kann unter mehreren Adressen erreichbar sein: zum Beispiel über einen Tunnel über UDP und über einen zweiten Tunnel über TCP. Jede solche Adresse ist eine *Route* der Verbindung. Schlüssel und Fingerabdrücke des Knotens sind für alle Routen gleich; nur die Adresse unterscheidet sich.

- **Speicherung.** Routen werden in der Verbindung gehalten. Die Adresse des Knotens in der Verbindung ist immer die Adresse der verwendeten Route, sodass Patches, der Git-Kanal, der Ping und die Diagnose die gewählte Route nehmen, ohne von Routen zu wissen.
- **Prüfung.** Alle 15 Sekunden und sofort nach einem fehlgeschlagenen Ping prüft der Knoten jede Route. Ein Nachbar wird mit einer TCP-Verbindung geprüft. Ein Knoten hinter Relays wird über eine SSH-Weiterleitung geprüft, die an der Adresse der Route endet: das Banner eines SSH-Servers oder ein TLS-Handshake zählt als Antwort.
- **Auswahl.** Die antwortende Route mit der niedrigsten Priorität gewinnt; unter gleichen die schnellste, wenn sie deutlich schneller als die verwendete ist. Antwortet eine bessere Route wieder, kehrt der Knoten zu ihr zurück. Solange keine antwortet, bleibt der Knoten, wo er ist.
- **Auswahl von Hand.** Eine festgelegte Route wird verwendet, ob sie antwortet oder nicht, bis die Auswahl dem Knoten zurückgegeben wird.

Eine Verbindung mit einer Adresse hat keine Routen: sie wird weder geprüft noch geändert, und der Knoten arbeitet wie bisher.

Der Weg über mehrere Relays wird vom Endpunkt festgelegt: er listet sie in Reihenfolge auf und übergibt sie selbst an SSH. Ein Relay bleibt passiv; es lässt die Schlüssel der Endpunkte nur zu den Knoten der Gegenrolle und zu den SSH-Servern der benachbarten Relays weiterleiten, unter jeder Adresse, unter der es sie kennt.

## Einladungen

Ein Knoten lädt einen Nachbarn mit einem Einmal-Ticket ein: ein zufälliges Geheimnis, von dem der Knoten nur den SHA-256 behält, eine Rolle und ein Ablaufdatum. Die Einladung enthält die Karte des Knotens, die Karten der Relays auf dem Weg, das Ticket, das Verbindungstoken für das Gegenstück und das Ticket des Relays, wenn der Knoten eines hat.

- **Über den SSH-Server.** Zum Ticket gehört ein Einmal-Ed25519-Schlüssel. Seine Zeile in `authorized_keys` lautet `restrict,expiry-time=…,command="rcynq enroll --config …"`: er führt nur den Beitritt aus, und der Server lehnt ihn nach dem Ablauf ab. Der beitretende Knoten meldet sich damit an, über die Relays als Sprunghosts, und sendet seine Karte als Befehl; `rcynq enroll` übergibt sie dem Dienst auf Loopback. Die Zeile wird entfernt, sobald das Ticket benutzt, widerrufen oder abgelaufen ist.
- **Über den eigenen TLS-Port.** Der Beitritt geht an `/peer/enroll` dieses Ports; der Zertifikat-Fingerabdruck der Einladung wird festgelegt.

Der einladende Knoten prüft das Ticket, verbraucht es in einem Schritt, importiert die Karte und lässt den Schlüssel zu. Ein Relay antwortet einem Endpunkt mit einem Ticket für das Gegenüber, das der Endpunkt in seiner eigenen Einladung weitergibt. Hostschlüssel oder Zertifikat jedes Knotens werden aus der Einladung festgelegt, bevor etwas gesendet wird. Automatisch geht der Beitritt über höchstens ein Relay; auf einem längeren Weg muss der Knoten jedem Relay schon bekannt sein, aus einer Datei oder einer Einladung dieses Relays.

## Sicherheit des Austauschs

| Schutz | Mechanismus |
|---|---|
| Wer senden darf | Gemeinsames Verbindungstoken und eine bekannte Kennung der Gegenstelle in jeder Anfrage |
| Integrität und Herkunft | ECDSA-P-256-Signatur über das Manifest, einschließlich des Repository-Namens |
| Wiederholung | Patch-Kennung und Alter werden geprüft; ein Patch wird einmal angenommen, und sein Eintrag übersteht jede Bereinigung, solange der Patch jung genug ist, um angenommen zu werden |
| Pfadausbruch | Pfade in einem Patch sind kanonisch und müssen im Arbeitsverzeichnis bleiben; symbolische Links werden so geprüft, wie das Dateisystem ihnen folgt, und durch einen Link oder in `.git` wird nichts geschrieben |
| Falsches Repository | Ein Patch für ein Repository, mit dem der Empfänger nicht arbeitet, wird abgelehnt |
| Offenlegung von Origin | Ein Nachbar erfährt nur Repository-Namen, nie Pfade; ein Bundle wird nur für einen registrierten Namen bereitgestellt |
| Commits | Aus, bis der Benutzer sie auf Origin erlaubt; Branch, Basis, jeder Commit und der Hash des Bundles sind signiert; Objekte bleiben bis zur Prüfung in der Quarantäne; nur ein Vorspulen des ausgecheckten Branches |
| Beitritt | Einmal-Ticket mit Ablauf (gespeichert wird der Hash); Einmal-SSH-Schlüssel nur für den Beitrittsbefehl, mit `expiry-time`; Hostschlüssel und Zertifikat aus der Einladung festgelegt |

## Repositories

- Origin hält einen Katalog: Name → Ordner. Ein Name besteht aus 1–64 Zeichen aus `A–Z a–z 0–9 . _ -`.
- Die Workstation hält Name → lokaler Ordner und darf nur Namen hinzufügen, die Origin anbietet.
- Jeder Knoten arbeitet jeweils mit einem Repository. Ein Wechsel braucht keinen Neustart: er wartet auf das laufende Senden, Empfangen oder Pull und ändert dann das Arbeitsverzeichnis für alles auf einmal.
- Jeder Ping trägt in beide Richtungen den Namen des Repositorys, mit dem der Knoten arbeitet. Ein Knoten, der erfährt, dass der andere gewechselt hat, sagt es dem Benutzer und folgt nicht von selbst.
- Der Knoten hält eine Synchronisationsbasis je Repository. Der Patch-Verlauf wird für das aktuelle Repository angezeigt.

## Speicherung

```
<Programmordner>/
  config/
    ui-settings.json         Einstellungen der Anwendung: Sprache, Fenster, aktives Profil
    profiles/<id>/
      profile.json           Name, Farbe und Erstellungszeit des Profils
      syncbridge.json        Einstellungen des Knotens, Verbindungen, Repositorys
  data/
    profiles/<id>/           Daten eines weiteren Profils, aufgebaut wie unten
    rcynq.db                 SQLite: Gegenstellen, Verbindungen, Patches, Verlauf, verschlüsselte Geheimnisse (Signaturschlüssel)
    keys/                    SSH-Schlüssel, TLS-Zertifikat, API-Token, known_hosts
    patches/  backups/       Inhalt der Patches und durch einen Patch ersetzte Dateien
    snapshots/               Synchronisationsbasis (ein Ordner je weiterem Repository)
    tmp/  merges/            temporäre Dateien: Commits in Quarantäne, laufende Merges
    logs/
```

Eine von einer früheren Version geschriebene Konfigurationsdatei wird beim Start umgewandelt; das Original bleibt als `syncbridge.json.bak` erhalten.

Das erste Profil, „Haupt“, behält den Datenordner, den der Knoten bisher nutzte; weitere Profile erhalten `data/profiles/<id>`. Außerhalb einer portablen Installation liegt die Konfiguration im Anwendungsdatenordner des Benutzers (`%APPDATA%\RCynQ` unter Windows) und die Daten im lokalen (`%LOCALAPPDATA%\RCynQ`). Beim ersten Start dieser Version wandert die Konfiguration einer früheren Version in das Profil „Haupt“, ihre Daten bleiben, wo sie sind. Ihre relativen Pfade werden so umgeschrieben, dass sie dieselben Dateien benennen, und eine Kopie bleibt neben einer früheren Sicherung erhalten: `syncbridge.json.bak` oder `syncbridge.json.1.bak`, wenn dieser Name vergeben ist. Zeilen in `authorized_keys`, die Einladungen der früheren Version geschrieben haben, nennen die alte Datei und erreichen das aktive Profil. Zwei gleichzeitig startende RCynQ-Prozesse wechseln sich über die Datei `profiles.lock` im Konfigurationsordner ab. Auf dem Datenträger gelöschte Ordner werden beim Start behandelt: Ohne Profil wird ein neues „Haupt“ angelegt und seine Ersteinrichtung geöffnet; fehlt das aktive Profil, öffnet sich das erste verbliebene.

## Projekte

| Projekt | Zweck |
|---|---|
| `RCynQ.Core` | Verträge, Konfiguration, API-Datensätze |
| `RCynQ.Localization` | Texte, eine JSON-Datei je Sprache |
| `RCynQ.Core.Data`, `…Migrations`, `…Migrations.SQLite` | SQLite-Speicher und Schemamigrationen |
| `RCynQ.Git` | Git-Befehle, Manifeste, Erstellung von Patches |
| `RCynQ.MergeTools` | Externe Merge-Tools: der Katalog der bekannten, ihre Suche auf dem Rechner, ihr Start |
| `RCynQ.Ssh` | SSH-Befehle, Portweiterleitungen, Umgang mit Schlüsseln und Hostschlüsseln |
| `RCynQ.Transports.*` | Verbindungen zu Nachbarn und ihr Zustand |
| `RCynQ.Sync` | Patches, Synchronisationsbasis, Git-Kanal, Repositories, Diagnose |
| `RCynQ.Service` | Lokale HTTP-API und SignalR-Ereignisse |
| `RCynQ.UI` | Desktop-Anwendung (Avalonia); startet den Dienst |
| `RCynQ.Cli` | Befehlszeile `rcynq` |
| `RCynQ.Dbs.SQLite.DbMigrator` | Konsolen-Migrator der Datenbank |
| `RCynQ.Pages` | Statische Projektseite für GitHub Pages (ohne Build-Schritt) |

Die Tests liegen in `Tests/<Projekt>.Tests`; `RCynQ.Conventions.Tests` prüft die Code-Regeln aus `AGENTS.md`. Wie man
baut, testet und verpackt: [Entwicklung](Development.md).
