# RCynQ setup guide

**English** · [Deutsch](../De/SetupGuide.md) · [Español](../Es/SetupGuide.md) · [Français](../Fr/SetupGuide.md) · [Português](../Pt/SetupGuide.md) · [Русский](../Ru/SetupGuide.md)

Three computers take part:

| Node | Computer |
|---|---|
| **Workstation** | where you edit the project |
| **Origin** | where the private repositories are |
| **Relay** | one that both of the others can reach |

Do the steps in order. Where a step has variants, pick the one that fits the computer.

## 1. Check who reaches whom

| From | To | Port |
|---|---|---|
| Workstation | Relay | 22 |
| Origin | Relay | 22 |
| Relay | Origin | 22 (variant A in step 3) or 18444 (variant B) |
| Relay | Workstation | 22 (variant A) or 18444 (variant B) |

How the computers reach each other (local network, any VPN, public address) is up to you; RCynQ only needs the addresses to answer. Write down the address of each computer as its neighbour sees it.

**No Relay.** If the Workstation and the Origin reach each other directly, skip step 4 and every mention of the Relay.

## 2. Install

On every computer, one of:

| System | Package | Where the settings and data go |
|---|---|---|
| Windows | `RCynQ-<version>-setup.exe`, **Install for me only** (the default): into `%LOCALAPPDATA%\Programs\RCynQ`, no administrator rights | `config` and `data` inside the installation |
| Windows | `RCynQ-<version>-setup.exe`, **Install for all users**: into `Program Files`, Windows asks for administrator rights | `%APPDATA%\RCynQ` and `%LOCALAPPDATA%\RCynQ` of each user |
| Windows | `RCynQ-<version>-win-x64.zip`: unpack into a folder you can write to, for example `C:\RCynQ`, not into `Program Files` | `config` and `data` next to the program |
| Debian, Ubuntu | `RCynQ-<version>-linux-x64.deb`: `sudo apt install ./RCynQ-<version>-linux-x64.deb`; Git and the SSH client come with it | `~/.config/RCynQ` and `~/.local/share/RCynQ` of each user |
| Linux, macOS | `RCynQ-<version>-<platform>.tar.gz`: unpack into a folder you can write to, for example `~/rcynq` | `config` and `data` next to the program |

Then start RCynQ: from the Start menu or `RCynQ.exe` (Windows), from the application menu or `rcynq-ui` (`.deb`),
`./RCynQ.sh` (archives for Linux and macOS). The `README.txt` of the package says the same for its system.

On the Workstation and the Origin, install Git and check it: `git --version`.

Use a clean package for every computer. Do not copy a folder in which RCynQ has already run: its `config` and `data` folders are the identity of that node.

**New versions.** A few seconds after the start and then once a day RCynQ reads the list of releases on its website. When a newer version is out, a banner in the window offers **Open the website** (the downloads of the project) or **Do not remind me about this version**; a later version is offered again. The cross on the right closes the banner until the next start. Nothing is downloaded or installed by itself, and nothing about you or your nodes is sent. **Settings → Updates** shows what the last check found, checks on demand and turns the checks off.

## 3. Choose how the node accepts connections

The Relay always uses variant A. For the Workstation and the Origin choose per computer.

### Variant A — SSH server

The quickest way: **Role and nodes → Export configuration → Install the SSH server** (or `rcynq ssh install-server`) and confirm the administrator prompt. RCynQ installs, starts and opens the server itself; if that is impossible, it shows the commands to run by hand. The commands below do the same by hand.

**Windows** (PowerShell as administrator):

```powershell
Add-WindowsCapability -Online -Name OpenSSH.Server~~~~0.0.1.0
Set-Service -Name sshd -StartupType Automatic
Start-Service sshd
```

If the first command fails with `0x800f0954`, install `OpenSSH-Win64-*.msi` from the [Win32-OpenSSH releases](https://github.com/PowerShell/Win32-OpenSSH/releases) with `msiexec /i <file> ADDLOCAL=Server`, start the service as above and open the port:

```powershell
New-NetFirewallRule -Name sshd -DisplayName 'OpenSSH Server (sshd)' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 22
```

**Linux:**

```bash
sudo apt install openssh-server      # or: sudo dnf install openssh-server
sudo systemctl enable --now ssh      # the service is named sshd on Fedora and RHEL
```

**macOS:** System Settings → General → Sharing → Remote Login.

Check: `ssh -V` prints a version, and the service runs (`Get-Service sshd` / `systemctl status ssh`).

### Variant B — own TLS port, no SSH server

For a computer where an SSH server cannot be installed. Open inbound TCP port `18444`.

The quickest way: **Role and nodes → Export configuration → Open port 18444 in the firewall** (or `rcynq endpoint open-port`) and confirm the administrator prompt. By hand:

**Windows** (PowerShell as administrator):

```powershell
New-NetFirewallRule -Name rcynq -DisplayName 'RCynQ' -Enabled True -Direction Inbound -Protocol TCP -Action Allow -LocalPort 18444
```

**Linux:** `sudo ufw allow 18444/tcp` or `sudo firewall-cmd --permanent --add-port=18444/tcp && sudo firewall-cmd --reload`.

The SSH *client* is still needed on this computer when a Relay is used: `ssh -V`.

## The quickest way: invitations

Do steps 1–3 and set the role of each computer in the setup window. Then two lines of text set up the whole chain.

After the first setup the **Connect a node** wizard opens by itself; later it is under **Role and nodes → Connect a node**. It checks that the computer accepts neighbours, offers to install the SSH server when it does not, and draws the chain while it works.

1. On the Relay: in the wizard **Next**, then **Create the invitation** for the **Origin**, and copy it.
2. On the Origin: **Through a Relay → Next → I have an invitation**, paste it, **Join**. The wizard then offers **Invite a node**: create the invitation for the Workstation and copy it.
3. On the Workstation: **Through a Relay → Next → I have an invitation**, paste it, **Join**.

Without a Relay choose **Directly**: the Origin invites, the Workstation joins with its invitation. Each stage of joining is shown with its outcome; then go on with step 9.

When the Relay has to allow a node with administrator rights, confirm the prompt on the Relay: joining waits for it for up to three minutes and then goes on by itself.

An invitation is a secret: whoever has it may join once until it expires (1 hour, 24 hours or 7 days). Pass it privately. It carries the link token, so nothing has to be copied by hand. Command line: `rcynq invite --role Workstation`, `rcynq join <invitation>`, `rcynq invitation list`, `rcynq invitation revoke <id>`.

Steps 4–8 below are the same setup with files, for when an invitation cannot be used.

## 4. Set up the Relay

1. Start RCynQ. In the setup window set the node identifier (for example `relay-1`), role **Relay**, and save.
2. **Role and nodes → Export configuration.** Every address of the computer goes into the file; type a host name in as well if the Relay is reached under a name or behind NAT. Export `relay.rcynq.json`. Both endpoints import this one file, and each uses the address that answers it.

## 5. Set up the Origin

1. Start RCynQ. In the setup window set:
   - node identifier, for example `origin-1`;
   - role **Origin**;
   - the folder of the Git repository (the one that contains `.git`);
   - **How neighbours connect to this node** — *Through the SSH server of this computer* (variant A) or *Without an SSH server: own port with TLS* (variant B).
2. Copy the generated **shared link token**. The Workstation needs the same one.
3. Save.
4. **Role and nodes → Export configuration.** The key is created by itself if the computer has none. Export `origin.rcynq.json`.

The repository is named after its folder. That name is what the Workstation will see.

## 6. Set up the Workstation

1. Start RCynQ. In the setup window set:
   - node identifier, for example `workstation-1`;
   - role **Workstation**;
   - a folder for the working copy. An empty folder is fine: the first Pull fills it;
   - the **shared link token** copied from the Origin;
   - **How neighbours connect to this node** — variant A or B as in step 3.
2. Save.
3. **Role and nodes → Export configuration.** Export `workstation.rcynq.json`.

## 7. Exchange the node files

On each computer: **Role and nodes → Import configuration**, in any order. After each import RCynQ runs the check and says whether the link works.

| On | Import |
|---|---|
| Workstation | `relay.rcynq.json` and `origin.rcynq.json` |
| Origin | `relay.rcynq.json` and `workstation.rcynq.json` |
| Relay | `workstation.rcynq.json` and `origin.rcynq.json` |

Without a Relay: the Workstation imports `origin.rcynq.json`, the Origin imports `workstation.rcynq.json`.

The files hold no private keys. Pass them over a channel you trust.

## 8. Allow the connections

After each import RCynQ offers to allow the neighbour's key.

- **Variant A:** confirm. On Windows also confirm the administrator prompt. The key may only forward ports along the chain and cannot run commands.
- **Variant B:** nothing to do; there is no SSH server to configure.

If you declined, press **Role and nodes → Allow node connections**.

## 9. Check and pull

1. On the Workstation and the Origin: **Diagnostics → Run check**. Fix what is red; each failed check says how.
2. On the Workstation: **Branches → Pull from Origin**. The folder now holds the project.
3. Edit a file, open **Synchronization**, press **Send changes**. The file appears on the Origin.

From now on: **Pull** to get new commits, **Send changes** to deliver your edits. Changes made on the Origin are sent the same way from there.

**Looking before sending.** A double click on a changed file shows its changes against the version the other node has: the Origin on a Workstation, the Workstation on an Origin. To send only some of the changes of a file, choose them: in the window **Changes in …** check the changes that go, or use **Choose changes** in the menu of the file. Such a file is marked **selected only** and only the chosen changes go; the rest stays and goes with a later patch. **Choose all changes** in the same menu undoes the choice. With check marks on, the check mark of a file follows its changes: the window of a file left out opens with no change checked, checking one puts the file back in, and unchecking every change leaves it out. A double click only opens the window and leaves the check mark as it was. While RCynQ works on a file (its window of changes, a merge tool, a revert), its row shows a turning ring, and the actions that change the file wait until the work ends. A choice made on a version the other node no longer has (after a Pull or a received patch) is reset, and RCynQ says so. **Settings → Viewing changes** shows the changes in the merge tool instead: there the version of the other node is on the left, and the changes that must not go are undone in the right pane before the tool is saved and closed. Saving a patch file and `rcynq patch send` follow the same choice.

**Reverting a file.** On a Workstation whose working tree is a Git repository, **Revert all changes** at the bottom of the menu of a file takes back its changes in the working tree after a warning: the file is restored from the Git index, so the changes staged for commit stay, and a new file Git does not track is deleted. This cannot be undone. An Origin does not offer it: its repository changes only by patches.

**Switching branches.** On a Workstation, **Branches → Switch to** lists every local branch and every branch fetched from the Origin; typing a part of a name narrows the list, and Enter takes the first match. The filter button next to the search narrows it by state: **Presence** (pulled, that is on this computer, or not pulled) and **Location** (on the Origin or only local); a check mark takes effect at once, a section with nothing checked does not narrow the list, **Reset** clears the filter. The colour and the note next to a name tell its state: green, pulled (here and on the Origin, with `↑`/`↓` when the two differ); blue, on the Origin and not pulled yet (choosing it creates the local branch, which follows the Origin); grey, only on this computer. Only this computer changes: the Origin stays on its branch, and a warning under the current branch says when the Origin has another branch checked out, because the changes you send land there. When the working tree has changes, RCynQ asks: **Take the changes along** (Git refuses when they collide with the other branch, and nothing changes) or **Save to a patch and switch** (the changes go to a `.patch` file you choose first; right after the switch RCynQ offers to bring them back from that file, and if they do not fit the files of the new branch, Git refuses, nothing changes and the file stays for **Apply patch**, whole or in part). Nothing is thrown away: commits the Origin does not have stay on their branch, and a detached HEAD whose commits are in no branch is not left. Command line: `rcynq git branches`, `rcynq git switch <branch> [--carry | --save-patch <file> [--force]]`.

## 10. More repositories

1. On the Origin: **Branches → Add a repository**, pick the folder of another Git repository.
2. On either node pick the repository in the list at the top of the window. The node switches without a restart.
3. On the Workstation, a repository that is not on the computer yet asks for a folder, then pulls itself.
4. The other node shows a notice: **Switch too** or **Stay**. Changes are exchanged only while both nodes work with the same repository.

Command line: `rcynq repo list`, `rcynq repo add <name> <path>`, `rcynq repo use <name>`, `rcynq repo remove <name>`.

Removing a repository from the list never deletes its folder or files.

## 11. Spare routes and several Relays

When a node of that role is in the chain already, an import changes nothing silently: it asks what the file is.

| What is imported | Choices |
|---|---|
| The same node at another address | **Another route to the same node** — the address is added to the routes of the node. **Replacement** — the new address takes the place of the one in use |
| Another Relay | **One more node** — the Relay joins the chain before the endpoint. **Replacement** — it takes the place of the chosen Relay |
| Another endpoint | **Replacement** only: a chain ends at one node |

A replaced node is forgotten together with its keys. After a replacement press **Allow node connections**, so its key loses its access.

**A spare route.** Example: two computers are joined by an AmneziaWG tunnel over UDP, and a tunnel over TCP runs next to it.

1. On the neighbour export the configuration once more, picking the address of the second tunnel.
2. Import the file and choose **Another route to the same node**.
3. Under the node in **Chain nodes** its routes appear with their state and latency.

**Automatic choice** is on by default: the most preferred route that answers is used, and among equals the fastest. When a route stops answering the traffic moves to the next one; when the better one answers again the node returns to it. The arrows change the priority (lower is preferred). The mark next to a route pins it by hand until you return to the automatic choice.

If the way leads through a Relay, import the second address there too: a Relay forwards only to addresses it knows.

**A chain of two Relays** (`Workstation → Relay 1 → Relay 2 → Origin`).

1. On the Workstation and the Origin import both Relays; for the second one choose **One more node**. The order is the order of import, counted from this node.
2. On each Relay import the neighbouring Relay and both endpoints.
3. On every node press **Allow node connections**.

Command line: `rcynq import <file> --as route|replace|hop [--link <link>]`. Without `--as` such an import changes nothing and lists the choices.

In `syncbridge.json` the spare addresses of a link are listed in `Routes` (`Host`, optional `Name`, `SshPort`, `SshUser`, `Priority`); the priority of the address of the link itself is `RoutePriority`.

## 12. Commits prepared on the Workstation

When a branch is prepared on the Workstation (cherry-picks, merges for a release), its commits can reach the Origin as they are: the same hashes, authors and order, in the local branch of the Origin and ready for you to push from there. RCynQ itself never pushes.

1. On the Origin: **Settings → Commits from the Workstation → Accept commits from the Workstation**. It is off by default; while it is off, the Origin refuses commits.
2. On the Workstation the branch must exist on the Origin and be built right on its last commit: do a **Pull** first.
3. **Synchronization → Commits to send** lists the commits the Origin does not have, newest first. Check the newest one to send; every older one is checked with it.
4. Press **Send commits**. The Origin fast-forwards the same branch, and the list empties.

If the working tree of the Origin has changes, the commits wait there: deal with the changes (stash or discard them) and press **Apply** on the Origin, or **Decline**. Until then the Origin refuses patches of files. Commits built on another commit, or for another branch than the one checked out on the Origin, are refused at once.

**Roll back commits** undoes the newest unsent commits as `git reset` does: Soft keeps their changes staged, Mixed keeps them in the working tree, Hard discards them. It works only while the working tree has no changes.

Command line: `rcynq commits list`, `rcynq commits send [--up-to <hash>]`, `rcynq commits reset --to <hash> --mode Soft|Mixed|Hard`, on the Origin `rcynq commits apply <id>` and `rcynq commits decline <id>`. In `syncbridge.json` the switch is `AcceptCommits`.

## 13. Patch files

Changes do not have to be sent right away. An ordinary `.patch` file keeps them for later, on the Workstation and on the Origin.

1. **Synchronization → Save patch** writes all changed files to a patch file, or only the checked ones in selection mode. `git apply` understands that file too.
2. With **Keep the changes in the working branch** switched off, the saved changes leave the working tree once the file is written.
3. **Branches → Apply patch** brings a patch back: choose its files in a flat list or a tree and press **Apply**. Nothing is staged or committed: the result shows up as ordinary local changes.

A patch either fits whole or changes nothing, and RCynQ says why. A patch file does not reach the other node on its own: apply it, then send the changes as usual.

Command line: `rcynq patch save <file> [--path <file>]... [--discard] [--force]`, `rcynq patch files <file>`, `rcynq patch apply <file> [--path <file>]...`.

## 14. Conflicts and a merge tool

When an incoming patch meets local changes in the same files, RCynQ shows them file by file and asks what to do: **Keep local changes**, **Apply incoming over local** (the replaced files are backed up), **Use Git** (a three-way merge), or resolve the conflict in a merge tool.

1. **Settings → Merge tool** picks the tool: RCynQ finds the known ones on the computer, and **Other tool…** describes any other one by its program and arguments.
2. In the conflict window choose to resolve in the tool. Changes in different places are merged on their own; the files whose edits collide open one by one. Merge the file, save it and close the tool.

Nothing is written until every file is merged.

Command line: `rcynq patch list`, `rcynq patch resolve <id> --policy KeepLocal|ApplyIncomingOverLocal|UseGit`; a merge tool is used only from the application.

## 15. Closing the window, changing the role, starting over

**Closing the window.** On Windows and macOS closing the window only hides it: the node keeps working, and the RCynQ icon in the notification area (the menu bar on macOS) brings the window back. **Exit** in the menu of the icon ends RCynQ together with its service. Starting RCynQ again while it runs shows the same window. **Settings → Window** turns this off. On Linux it is off until you turn it on: the icon shows only on a desktop that shows tray icons (on GNOME, with the AppIndicator extension).

**Changing the role.** **Role and nodes → Node role** changes the role and the path of the node; the service restarts with them. With two or more Workstation profiles the role cannot change: delete the extra profiles first.

**Starting over.** **Settings → Danger zone → Delete node data…** deletes the configuration, keys, database, patches, history and logs of the node and its lines in `authorized_keys`, once you type the identifier of the node. The repositories, the settings of the application, the SSH server and the firewall rule stay. Then the first setup opens, where any role can be chosen. The neighbours still know the old node: remove its link there and connect again.

Command line, with RCynQ closed: `rcynq node reset`. It shows what goes and what stays and asks for the identifier of the node; `--confirm <node-id>` gives it in advance, for scripts.

## 16. Several jobs: Workstation profiles

A Workstation can work for several jobs, each with its own Origin. The cards at the top of **Overview** are the profiles; the active one is outlined in its colour.

- **New profile:** the **+** card. Give it a name and a colour. RCynQ switches to it and opens its first setup: the role stays Workstation, and the offered node identifier ends with the identifier of the profile, so the Origins tell the profiles apart. Then connect it as in sections 3–6 or with an invitation. Until the setup is done, the button at the top left returns to the previous profile.
- **Switching:** click a card. RCynQ waits for a sending, receiving or Pull to end, stops the service of the active profile and starts the other one. Only the active profile runs; a sleeping profile loses nothing, since the Workstation asks its Origin itself.
- **Editing:** right-click a card → **Edit**: name and colour.
- **Deleting:** right-click a card → **Delete**, then type the name of the profile. Its links, list of repositories, keys, database and its lines in `authorized_keys` go, except lines another profile still needs; the working copies stay. The active profile and the only one cannot be deleted. The Origin and the Relays of the profile still know its key: remove it there too.
- **Role:** with two or more profiles the role cannot change.
- **Command line:** `rcynq` works with the active profile; `--profile <name or id>` chooses another, for example `rcynq status --profile Work`. `rcynq node reset --profile <name>` deletes an inactive profile with its node. `--profile` cannot be combined with `--config` or `RCYNQ_CONFIG`.
- **Invitations** reach a profile only while it is active.

## Updating from an earlier version

Earlier versions called the roles Source, Mediator and Dest. They are now Workstation, Relay and Origin.

1. Update **all** nodes together: old and new versions do not understand each other.
2. Start each node. Its configuration is converted by itself; the previous file is kept as `syncbridge.json.bak`. It moves into the profile "Main"; its data stay where they are. Relative paths in it are rewritten to name the same files; if `syncbridge.json.bak` is already there, the copy is `syncbridge.json.1.bak`.
3. On nodes with an SSH server press **Role and nodes → Allow node connections** once. It rewrites the old key lines, which allowed more than is needed now.

## If something does not work

| Symptom | Check |
|---|---|
| A link is offline | Run **Diagnostics** on that node. From the neighbour: `Test-NetConnection <address> -Port 22` (Windows) or `nc -vz <address> 22`. For variant B use port `18444`. |
| "The link token is missing or invalid" | The shared link token differs between the Workstation and the Origin. Copy it again on the **Role and nodes** tab. |
| The key of a node is missing | Export its file again with **Include the node's public SSH key** ticked, and import it. |
| "works with repository … and the patch is for …" | The nodes work with different repositories. Switch one of them. |
| Pull refuses because of local changes | The listed files were edited and not sent. Send them first, or undo the edits. |
| The address of a node changed | Export its file with the new address, import it at the neighbours, press **Allow node connections**. |

Logs are on the **Logs** tab and in `data/logs`.
