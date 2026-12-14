# RCynQ architecture

**English** · [Deutsch](../De/Architecture.md) · [Español](../Es/Architecture.md) · [Français](../Fr/Architecture.md) · [Português](../Pt/Architecture.md) · [Русский](../Ru/Architecture.md)

## Nodes

One program serves three roles; the role is chosen in the configuration.

| Role | What it is | What it does |
|---|---|---|
| **Workstation** | The computer you work on | Keeps working copies, pulls branches, sends and receives patches |
| **Origin** | The computer with the private repositories | Offers its repositories, receives and sends patches |
| **Relay** | A computer both ends can reach | Forwards SSH connections. Has no repository, sees no content |

A chain is `Workstation → Relay(s) → Origin`. With no Relay the two ends connect directly.

**Workstation profiles.** A Workstation can serve several jobs, each with its own Origin, Relays, routes, repositories, keys and history. A profile is a node configuration with a data folder of its own. Only the active profile runs: a switch stops the service of one profile and starts it with the configuration of the other. The role belongs to the program: with two or more profiles it stays Workstation. The command line works with the active profile, `--profile <name or id>` chooses another, and an explicit `--config` or `RCYNQ_CONFIG` turns the profiles off.

## Rule: the repository on the Origin is only read

- RCynQ never pushes and never creates a commit, a remote, a setting or a ref of its own in a Git repository on an Origin, and does not refresh its index (Git runs with `GIT_OPTIONAL_LOCKS=0`).
- The working tree and the checked out branch on the Origin change only by what the user sent: the files of a patch, or, when the Origin accepts commits, the user's own commits, to which the branch is fast-forwarded. The reflog of the branch keeps that move, so plain Git undoes it.
- Saving, applying or removing a patch file on the Origin is the user's own action on that node: it changes only files of the working tree. The patch is built in a private index and object directory, so nothing is written under `.git`, and what was staged there by hand stays staged.
- Everything the Origin stores (the list of repositories, the sync base, history, backups, commits waiting to be applied) lives in `syncbridge.json` and in the data folder of the node.
- Git housekeeping (creating the repository in an empty folder, the `rcynq` remote, `refs/remotes/rcynq/*`, fast-forward on Pull) happens only in the working copy on the Workstation.

End-to-end tests compare every file under `.git` before and after registering, switching, serving and inspecting a repository, and before and after a delivery of commits that is refused or has to wait.

## Channels

Both channels use the same connection and the same authorization.

**Git channel (Origin → Workstation).** The Workstation names a repository and the commits it already has. The Origin answers with an incremental Git bundle. The Workstation fetches it into `refs/remotes/rcynq/*` and fast-forwards. Nothing is ever pushed. Then the Origin lists all its branches, and `refs/remotes/rcynq/*` is brought in line with that list: a bundle carries only branches with new commits, so a branch created at a commit the Workstation has, a branch moved back and a deleted branch arrive this way. A Pull makes the current branch follow `rcynq/<branch>`, so Git compares it with the Origin and not with a remote this computer cannot reach.

**Switching branches (Workstation).** The Branches tab lists `refs/heads/*` and `refs/remotes/rcynq/*` by name: pulled (both exist), not pulled (only `rcynq/<name>`; a switch creates the local branch there and makes it follow `rcynq/<name>`) and local only. A switch runs `git switch` in the Workstation working copy under the working tree lock, and the sync base follows the new branch. Uncommitted changes go along only when the user asks (a plain `git switch`, which refuses rather than overwrite), or are saved first: their patch against `HEAD` is written to the file the user picked, taken out by applying it in reverse, and put back when Git then refuses the switch. After a switch with saved changes the UI offers to apply that same patch on the new branch; Git applies it whole or not at all, so changes that do not fit stay in the file. A detached `HEAD` whose commits no branch, remote-tracking branch or tag holds is never left. After every Fetch the Workstation records the branch the Origin has checked out as `refs/remotes/rcynq/HEAD`, like `origin/HEAD`; the tab warns when the current branch differs from it, because a patch lands in the branch checked out on the Origin. The Origin is neither asked nor touched. The switch answers as soon as Git is done; the sync base follows the new commit in the background.

**Patch channel (both directions).** A patch is the difference between the working tree and the *sync base* — what the other node is known to have. The sync base is built automatically from the Git commit both nodes share, plus the files already exchanged. Delivery: a signed manifest, then each file by its SHA-256, then a commit that applies everything or nothing. A conflict is resolved by keeping the local file, taking the incoming one (with a backup), a three-way Git merge, or in an external merge tool the user picks in the settings (VS Code, Visual Studio, JetBrains IDEs, KDiff3, Meld, WinMerge, Beyond Compare, P4Merge, TortoiseGitMerge or any other one described by its command line). With a merge tool, Git merges the changes in different places on its own, the files whose edits collide open in the tool one by one, and nothing is written until every file is merged; a merge made against a local file that changed meanwhile is refused. When the shared commit changes (a Pull, a commit on the Origin, a switch of the branch), only the files the two commits differ in and the files exchanged are written into the sync base again; a changed `.gitattributes` exports it whole.

**Diff and a part of the changes.** The diff of a changed file compares it with its copy in the sync base, so it needs only those two files: no Git, no network, no walk of the working tree. RCynQ computes it itself (the algorithm of Myers, line by line, `\r\n` and `\n` alike) and shows it in its own window or in the merge tool of the settings, which gets a read-only copy of the sync base file. To send a part of the changes, the user picks them; the node keeps the resulting version (the sync base file with only the chosen changes, each line with its own line ending) in its database together with the hashes of the sync base file and the working file it was made on. A patch then carries that version instead of the working file, and after the delivery it becomes the sync base, so the rest of the changes stays pending. The working tree is never touched. A choice made on a sync base file that has changed since is dropped and reported, because sending it would take back on the other node what it got meanwhile.

**Watching the working tree (Workstation and Origin).** The service watches the working tree through the notifications of the operating system and looks at it again about a second after the last change; a long run of changes (a build) is looked at no later than ten seconds after it began. Changes of ignored files and of the inner files of Git do not count; a commit, a checkout or a fetch does, through `HEAD` and the refs. When a look is done the clients are told, and they read its result without asking for another look, so the list of changed files follows the edits with no need to press **Refresh**. With a Git sync base a look asks Git once which files differ from the commit and reads only those files on both sides, not the whole trees. Watching only reads, so the repository on an Origin stays as it is. A tree that cannot be watched (on Linux: the limit of inotify watches) is logged, and its changes are seen when the state is asked for.

**Reverting a file.** Only a Workstation reverts, and only when the user confirms it: the service restores the file from the Git index (`git checkout -- <path>`), so the staged changes stay, and deletes a file only when Git itself lists it as untracked; an ignored file or a path Git does not know is refused. The working tree lock is held meanwhile, and a choice of the changes of the file is forgotten with them.

**Patch files (Workstation and Origin).** The **Save patch** button on the Synchronization tab, or `rcynq patch save <file>`, writes the changed files to an ordinary `.patch` file that `git apply` understands: the checked files in selection mode, otherwise all of them. The patch is built against the commit the tab compares with. With **Keep the changes in the working branch** switched off, or with `--discard`, the changes are taken out by applying that same file in reverse, and only after it is written: edits made later in other places stay, and on a Workstation the files also leave the index. **Apply patch** on the Branches tab, or `rcynq patch apply <file>`, brings a patch into the working tree: the user chooses its files in a flat list or a tree (`rcynq patch files <file>` lists them, `--path` picks them), nothing is staged or committed, and the result shows up as ordinary local changes. A patch either fits whole or changes nothing, and the reason is worded for the user. Git refuses paths out of the working tree and into `.git`. In the application the bytes travel through the API, so no path of the client reaches the service, and every use leaves a note with the SHA-256 of the file in the log of the service; the `rcynq` command does the same work in its own process on the files of the node. A patch file does not reach the other node on its own: it is sent like any other change.

**Delivery of commits (Workstation → Origin).** Commits prepared on the Workstation (cherry-picks, merges) reach the Origin as they are: the same hashes, authors and order. The Workstation sends a block of its unsent commits that starts with the oldest one, as a Git bundle with a signed envelope; the patch session carries it. The Origin takes it only when the user switched **Accept commits from the Workstation** on, only for the branch it has checked out and only when its `HEAD` is the commit the block is built on; otherwise it refuses at once. The objects are unpacked into a quarantine in the data folder of the node and checked against the signed list (the first-parent chain, every path a commit touches); only then are the packs moved into `.git` and the branch fast-forwarded. When the fast-forward fails, the packs are taken out again. While the working tree of the Origin has changes, the commits wait: the user applies or declines them there, and patches of files are refused meanwhile. After the Origin applied them, a Fetch makes the Workstation even with it. While a branch is right on top of the commit of the Origin, its commits are not changes to send: the patch channel offers only what is not committed, still against the version the Origin has. A Workstation rolls back unsent commits (Soft, Mixed, Hard) only while its working tree has no changes.

## How a node accepts connections

| Mode | Path | Peer is verified by |
|---|---|---|
| SSH server | `ssh -L` to the loopback port of the node, through the Relays as jump hosts | Pinned SSH host key; a neighbour added without a fingerprint is trusted on the first connection |
| Own TLS port (default `18444`) | Straight to the port, or through an SSH forward that ends on the last Relay | Pinned certificate fingerprint |

A Relay always uses its SSH server. Keys in `authorized_keys` may only open port forwards and cannot run commands: on an endpoint to its local RCynQ port, on a Relay to the next nodes on the way. Only a node a link leads to gets a line. Removing a node from the list forgets it together with its keys (its patches are no longer accepted) and takes its line out of `authorized_keys`, with administrator rights when the file needs them; on a Relay the other nodes also lose the way to it. To connect it again, its file is imported again or it joins with an invitation.

The local API of a node listens on loopback only (default `18443`) and requires a token stored in the data folder.

## Routes to a node

A node may be reachable at several addresses: for example through a tunnel over UDP and through a second tunnel over TCP. Each such address is a *route* of the link. The keys and fingerprints of the node are the same for all routes; only the address differs.

- **Storage.** Routes are kept in the link. The address of the node in the link is always the address of the route in use, so patches, the Git channel, the ping and the diagnostics take the chosen route without knowing about routes.
- **Check.** Every 15 seconds, and at once after a failed ping, the node checks every route. A neighbour is checked with a TCP connection. A node behind Relays is checked through an SSH forward that ends at the address of the route: the banner of an SSH server or a TLS handshake counts as an answer.
- **Choice.** The answering route with the lowest priority wins; among equals the fastest one, when it is clearly faster than the route in use. When a better route answers again the node returns to it. While none answers the node stays where it is.
- **Choice by hand.** A pinned route is used whether it answers or not, until the choice is handed back to the node.

A link with one address has no routes: it is neither checked nor changed, and the node works as before.

The way through several Relays is set by the endpoint: it lists them in order and passes them over SSH itself. A Relay stays passive; it only lets the keys of the endpoints forward to the nodes of the opposite role and to the SSH servers of the neighbouring Relays, at every address it knows them by.

## Invitations

A node invites a neighbour with a single-use ticket: a random secret, of which the node keeps only the SHA-256, a role and an expiry. The invitation carries the card of the node, the cards of the Relays on the way, the ticket, the link token for the counterpart, and the ticket of the Relay when the node holds one.

- **Through the SSH server.** The ticket comes with a one-time Ed25519 key. Its line in `authorized_keys` is `restrict,expiry-time=…,command="rcynq enroll --config …"`: it runs nothing but the enrollment and the server refuses it after the expiry. The joining node logs in with it, through the Relays as jump hosts, and sends its card as the command; `rcynq enroll` hands it to the service on loopback. The line is removed once the ticket is used, revoked or expired.
- **Through the own TLS port.** The enrollment is posted to `/peer/enroll` of that port; the certificate fingerprint of the invitation is pinned.

The inviting node checks the ticket, uses it up in one step, imports the card and allows the key. A Relay answers an endpoint with a ticket for the opposite one, which the endpoint passes on in its own invitation. The host key or certificate of every node is pinned from the invitation before anything is sent. Joining by itself goes through at most one Relay; on a longer way the node has to be known to each Relay already, from a file or from an invitation of that Relay.

## Security of the exchange

| Protection | Mechanism |
|---|---|
| Who may send | Shared link token and a known peer identifier in every request |
| Integrity and origin | ECDSA P-256 signature over the manifest, including the repository name |
| Replay | Patch identifier and age are checked; a patch is accepted once, and its record outlives any cleanup while the patch is young enough to be accepted |
| Path traversal | Paths in a patch are canonical and must stay inside the working tree; symbolic links are checked the way the file system follows them, and nothing is written through a link or into `.git` |
| Wrong repository | A patch for a repository the receiver does not work with is refused |
| Exposure of the Origin | A neighbour learns repository names only, never paths; a bundle is served only for a registered name |
| Commits | Off until the user allows them on the Origin; branch, base, every commit and the hash of the bundle are signed; objects stay in a quarantine until checked; only a fast-forward of the checked out branch |
| Joining | Single-use, expiring ticket (hash stored); one-time SSH key restricted to the enrollment command with `expiry-time`; host key and certificate pinned from the invitation |

## Repositories

- The Origin keeps a catalog: name → folder. A name is 1–64 characters of `A–Z a–z 0–9 . _ -`.
- The Workstation keeps name → local folder, and may add only names the Origin offers.
- Each node works with one repository at a time. Switching needs no restart: it waits for the running send, receive or Pull and then changes the working tree for everything at once.
- Every ping carries the name of the repository the node works with, in both directions. A node that learns the other one switched tells the user and does not follow by itself.
- The node keeps a sync base per repository. Patch history is shown for the current repository.

## Storage

```
<program folder>/
  config/
    ui-settings.json         settings of the application: language, window, active profile
    profiles/<id>/
      profile.json           name, colour and creation time of the profile
      syncbridge.json        node settings, links, repositories
  data/
    profiles/<id>/           data of a further profile, laid out as below
    rcynq.db                 SQLite: peers, links, patches, history, encrypted secrets (signing key)
    keys/                    SSH key, TLS certificate, API token, known_hosts
    patches/  backups/       patch content and files replaced by a patch
    snapshots/               sync base (one folder per additional repository)
    tmp/  merges/            temporary files: commits in quarantine, merges in progress
    logs/
```

A configuration file written by an earlier version is converted at start; the original is kept as `syncbridge.json.bak`.

The first profile, "Main", keeps the data folder the node used before; further profiles get `data/profiles/<id>`. Outside a portable installation the configuration is in the application data folder of the user (`%APPDATA%\RCynQ` on Windows) and the data in the local one (`%LOCALAPPDATA%\RCynQ`). On the first start of this version the configuration of an earlier version moves into the profile "Main" with its data where they are. Its relative paths are rewritten to name the same files, and a copy of it stays next to an earlier backup: `syncbridge.json.bak`, or `syncbridge.json.1.bak` when that name is taken. Lines of `authorized_keys` written by invitations of the earlier version name the old file and reach the active profile. Two RCynQ processes starting at once take turns through the file `profiles.lock` in the configuration folder. Folders deleted on disk are handled at start: without any profile a new "Main" is made and its first setup opens; when the active profile is gone, the first remaining one opens.

## Projects

| Project | Purpose |
|---|---|
| `RCynQ.Core` | Contracts, configuration, API records |
| `RCynQ.Localization` | Texts, one JSON file per language |
| `RCynQ.Core.Data`, `…Migrations`, `…Migrations.SQLite` | SQLite storage and schema migrations |
| `RCynQ.Git` | Git commands, manifests, patch building |
| `RCynQ.MergeTools` | External merge tools: the catalog of known ones, finding them on the machine, starting them |
| `RCynQ.Ssh` | SSH commands, port forwards, key and host key handling |
| `RCynQ.Transports.*` | Links to neighbours and their state |
| `RCynQ.Sync` | Patches, sync base, Git channel, repositories, diagnostics |
| `RCynQ.Service` | Local HTTP API and SignalR events |
| `RCynQ.UI` | Desktop application (Avalonia); starts the service |
| `RCynQ.Cli` | `rcynq` command line |
| `RCynQ.Dbs.SQLite.DbMigrator` | Console database migrator |
| `RCynQ.Pages` | Static project page for GitHub Pages (no build step) |

Tests live in `Tests/<Project>.Tests`; `RCynQ.Conventions.Tests` checks the code rules of `AGENTS.md`. How to
build, test and package: [Development](Development.md).
